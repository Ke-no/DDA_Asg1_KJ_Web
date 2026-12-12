using System;
using System.Collections;
using System.Collections.Generic;
using Firebase.Auth;
using Firebase.Database;
using Firebase.Extensions;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class TimerManager : MonoBehaviour
{
    public static TimerManager Instance {get; private set;}

    [Header("UI References")]
    public GameObject timerCanvas;
    public TMP_Text totalTimeText;
    public TMP_Text sessionTimeText;

    [Header("Scene Settings")]
    [SerializeField] private string timerSceneName = "StartScreenScene";

    [Header("Sync Settings")]
    [SerializeField]
    private float syncIntervalSeconds = 30f;

    // Variables
    private FirebaseAuth auth;
    private DatabaseReference dbRef;
    private string currentUserId;
    private double totalSeconds;
    private double sessionSeconds;
    private bool isTimerRunning;
    private bool isSaving;
    private float syncTimer;
    private bool totalLoaded; // true once the saved total playtime has been read from Firebase
    private bool isLoadingTotal;
    private int loadRequest; // makes sure only the newest load result is used

    // to ensure only one TimerManager exist and stay between scenes

    private void Awake()
    {
        // The home page menu Canvas is a child of this object. Unhook it so it stays in its own scene
        // instead of being carried to other scenes, so every visit to the home page uses a fresh menu
        if (timerCanvas != null && timerCanvas.transform.parent == transform)
            timerCanvas.transform.SetParent(null, false);

        if (Instance != null && Instance != this)
        {
            // Keep this scene's fresh menu and let the existing TimerManager show the timer on it
            Instance.timerCanvas = timerCanvas;
            Instance.totalTimeText = totalTimeText;
            Instance.sessionTimeText = sessionTimeText;
            Instance.UpdateTimerUI();

            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    // Initializes, Firebase, registers event listeners and starts timer when user is logged in

    private void Start()
    {
        auth = FirebaseAuth.DefaultInstance;
        dbRef = FirebaseDatabase.DefaultInstance.RootReference;

        auth.StateChanged += OnAuthStateChanged;
        SceneManager.sceneLoaded += OnSceneLoaded;

        UpdateTimerVisibility(SceneManager.GetActiveScene().name);

        if (auth.CurrentUser != null)
            StartUserSession(auth.CurrentUser.UserId);
        else
            ResetTimer();
    }

    // Remove event listensers when TimeManager is destroyed
    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;

        if (auth != null)
            auth.StateChanged -= OnAuthStateChanged;
        
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    // Update timer visibility when new scene loaded

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        UpdateTimerVisibility(scene.name);
    }

    // Displays the timer only in certain scene (StartScreenScene and LeaderboardScene)
    private void UpdateTimerVisibility(string sceneName)
    {
        if (timerCanvas != null)
            timerCanvas.SetActive(sceneName == timerSceneName);
    }

    // Detect login/logout changes, Start new timer session when log in, resets timer when log out

    private void OnAuthStateChanged(object sender, EventArgs e)
    {
        if (auth.CurrentUser != null)
        {
            string userId = auth.CurrentUser.UserId;

            if (currentUserId != userId)
                StartUserSession(userId);
        }
        else
        {
            ResetTimer();
        }
    }

    // Initializes player timer session and retrieve previously save total playtime from Firebase
    private void StartUserSession(string userId)
    {
        currentUserId = userId;
        totalSeconds = 0;
        sessionSeconds = 0;
        syncTimer = 0f;
        totalLoaded = false;

        // Start counting straight away, even before the saved total has loaded
        isTimerRunning = true;

        UpdateTimerUI();
        Debug.Log("Timer started successfully.");

        LoadSavedTotal(userId);
    }

    // Read the saved total playtime and add it on top of the time counted so far.
    // If it fails, Update tries again at the next sync.
    private void LoadSavedTotal(string userId)
    {
        isLoadingTotal = true;
        int request = ++loadRequest;

        dbRef.Child("users")
        .Child(userId)
        .Child("playerStatistics")
        .Child("totalPlaytimeSeconds")
        .GetValueAsync()
        .ContinueWithOnMainThread(task =>
        {
            // ignore old results (user changed or a newer load was started)
            if (request != loadRequest || currentUserId != userId)
                return;

            isLoadingTotal = false;

            if (task.IsFaulted || task.IsCanceled)
            {
                Debug.LogWarning("Failed to load playtime, will retry: " + task.Exception);
                return;
            }

            double saved = 0;

            if (task.Result.Exists)
            double.TryParse(task.Result.Value.ToString(), out saved);

            totalSeconds += saved;
            totalLoaded = true;

            UpdateTimerUI();
        });
    }

    // Build the values to save. The total is only saved once it has loaded,
    // so a failed load never overwrites the player's real total with a smaller number
    private Dictionary<string, object> BuildPlaytimeUpdates(double total, double session)
    {
        var updates = new Dictionary<string, object>
        {
            {"lastSessionSeconds", (long)Math.Floor(session)}
        };

        if (totalLoaded)
            updates["totalPlaytimeSeconds"] = (long)Math.Floor(total);

        return updates;
    }

    // Update
    // Track total playtime and current session time, sync to firebase at the set interval
    private void Update()
    {
        if (!isTimerRunning || string.IsNullOrEmpty(currentUserId))
        return;

        double delta = Time.unscaledDeltaTime;
        totalSeconds += delta;
        sessionSeconds += delta;

        UpdateTimerUI();

        syncTimer += Time.unscaledDeltaTime;

        if (syncTimer >= syncIntervalSeconds)
        {
            syncTimer = 0f;

            // retry loading the saved total if the first try failed
            if (!totalLoaded && !isLoadingTotal)
                LoadSavedTotal(currentUserId);

            SavePlaytimeToFirebase(
                currentUserId,
                totalSeconds,
                sessionSeconds
            );
        }
    }

    // Save play time and current session time to Firebase

    private void SavePlaytimeToFirebase(
        string userId,
        double total,
        double session)
    {
        if (string.IsNullOrEmpty(userId) || dbRef == null)
        return;

        var updates = BuildPlaytimeUpdates(total, session);

        dbRef.Child("users")
            .Child(userId)
            .Child("playerStatistics")
            .UpdateChildrenAsync(updates)
            .ContinueWithOnMainThread(task =>
            {
                if (task.IsFaulted || task.IsCanceled)
                Debug.LogWarning("Playtime sync failed: " + task.Exception);
            });
    }

    // Saves the current playtime before navigating to leaderboard

    public IEnumerator SaveCurrentPlaytimeCoroutine()
    {
        if (!isTimerRunning || string.IsNullOrEmpty(currentUserId))
        yield break;

        string userId = currentUserId;

        var updates = BuildPlaytimeUpdates(totalSeconds, sessionSeconds);

        var saveTask = dbRef.Child("users")
            .Child(userId)
            .Child("playerStatistics")
            .UpdateChildrenAsync(updates);

        yield return new WaitUntil(() => saveTask.IsCompleted);

        if(saveTask.IsFaulted || saveTask.IsCanceled)
            Debug.LogWarning("Leaderboard save failed: " + saveTask.Exception);
        else
            Debug.Log("Playtime saved before leaderboard.");
    }

    // Save playtime before logging out and stop timer and resets its variable after saving
    public IEnumerator StopAndSaveCoroutine()
    {
        if (isSaving)
            yield break;

        isSaving = true;
        isTimerRunning = false;

        string userToSave = currentUserId ?? auth?.CurrentUser?.UserId;

        if (!string.IsNullOrEmpty(userToSave) && dbRef != null)
        {
            var updates = BuildPlaytimeUpdates(totalSeconds, sessionSeconds);

            var saveTask = dbRef.Child("users")
                .Child(userToSave)
                .Child("playerStatistics")
                .UpdateChildrenAsync(updates);

            yield return new WaitUntil(() => saveTask.IsCompleted);

            if (saveTask.IsFaulted || saveTask.IsCanceled)
                Debug.LogWarning("Final save failed: " + saveTask.Exception);
            else
                Debug.Log("Final playtime saved.");
        }

        ResetTimer();
        isSaving = false;
        
    }

    // Saves playtime when application is paused
    private void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus && isTimerRunning)
        {
            SavePlaytimeToFirebase(
                currentUserId,
                totalSeconds,
                sessionSeconds
            );
        }
    }

    // Attempt to save latest play time when app closes
    private void OnApplicationQuit()
    {
        if (isTimerRunning)
        {
            SavePlaytimeToFirebase(
                currentUserId,
                totalSeconds,
                sessionSeconds
            );
        }
    }

    // Reset timer when user logs out

    private void ResetTimer()
    {
        isTimerRunning = false;
        currentUserId = null;
        totalSeconds = 0;
        sessionSeconds = 0;
        syncTimer = 0f;
        totalLoaded = false;
        isLoadingTotal = false;
        loadRequest++; // ignore any load still in progress

        UpdateTimerUI();
    }

    // Update total play time and current session time displayed in UI

    private void UpdateTimerUI()
    {
        if (totalTimeText != null)
            totalTimeText.text = "Total: " + FormatTime(totalSeconds);
        
        if (sessionTimeText != null)
            sessionTimeText.text = "Session: " + FormatTime(sessionSeconds);
    }

    // Convert seconds into Hour, Minute, Seconds format for display
    private string FormatTime(double seconds)
    {
        TimeSpan time = TimeSpan.FromSeconds(Math.Max(0, seconds));

        return string.Format(
            "{0:D2}:{1:D2}:{2:D2}",
            (int)time.TotalHours,
            time.Minutes,
            time.Seconds
        );
    }
}