using System;
using System.Collections;
using System.Collections.Generic;
using Firebase;
using Firebase.Auth;
using Firebase.Database;
using Firebase.Extensions;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class Auth : MonoBehaviour
{
    [Header("Input Fields")]
    public TMP_InputField emailInput;
    public TMP_InputField passwordInput;
    public TMP_InputField nameInput;
    public TMP_InputField currentPasswordInput;
    public TMP_InputField newPasswordInput;

    [Header("Message")]
    public TMP_Text eventInfo;

    [Header("History Notepad Lock")]
    public Button historyButton;
    public GameObject historyLockIcon;
    private FirebaseAuth auth;
    private bool firebaseReady = false;
    private bool hasPlayedHorizontalAnimation = false;
    private int cachedExperienceVisits = 0;

    // Subscribes to scene loaded event when object is enabled
    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;

        // This canvas is kept between scenes (it is a child of TimeManager), so show it again
        // when the player comes back to the home page after Start Experience hid it
        Canvas canvas = GetComponent<Canvas>();
        if (canvas != null)
        {
            canvas.enabled = true;

            // The home page camera this canvas used was destroyed with the old scene. Without a camera
            // the canvas draws over everything and hides the hummingbird, so link it to the new scene's camera
            if (canvas.renderMode == RenderMode.ScreenSpaceCamera && canvas.worldCamera == null)
                canvas.worldCamera = FindActiveSceneCamera();
        }

        // Re-check the History lock when coming back to the home page, in case the experience was just finished
        if (firebaseReady && auth != null && auth.CurrentUser != null)
            RefreshHistoryButtonState();
    }

    // Finds the camera in the scene that was just loaded (the home page camera isn't tagged MainCamera)
    private static Camera FindActiveSceneCamera()
    {
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            Camera sceneCamera = root.GetComponentInChildren<Camera>();
            if (sceneCamera != null)
                return sceneCamera;
        }
        return null;
    }

    // Unsubscribes to scene loaded event when object is disabled
    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    // Locks History Notepad button and starts firebase initialization
    private void Start()
    {
        SetHistoryButtonLocked(true);
        InitializeFirebase();
    }

    // Refreshes History Notepad button state when new scene is loaded
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (firebaseReady && auth != null && auth.CurrentUser != null)
        {
            RefreshHistoryButtonState();
        }
    }
    private void InitializeFirebase()
    {
        // Check Firebase dependencies and initializes Firebase Authentication
        FirebaseApp.CheckAndFixDependenciesAsync()
        .ContinueWithOnMainThread(task =>
        {
            if (task.IsCanceled || task.IsFaulted)
            {
                Debug.LogError(task.Exception);
                ShowMessage("Firebase initialization failed");
                SetHistoryButtonLocked(true);
                return;
            }

            if (task.Result != DependencyStatus.Available)
            {
                Debug.LogError("Firebase unavailable: " + task.Result);
                ShowMessage("Firebase is unavailable");
                SetHistoryButtonLocked(true);
                return;
            }

            auth = FirebaseAuth.DefaultInstance;
            firebaseReady = true;

            Debug.Log("Firebase initialized successfully");
            RefreshHistoryButtonState();
        });
    }

    // Check if Firebase has finished initializing
    private bool CheckFirebase()
    {
        if (!firebaseReady || auth == null)
        {
            ShowMessage("Please wait, Firebase is loading");
            return false;
        }

        return true;
    }

    // Message Handling
    private void ShowMessage(string message)
    {
        if (eventInfo != null)
            eventInfo.text = message;
    }

    private void ClearMessage()
    {
        ShowMessage("");
    }

    private bool CheckFields(params TMP_InputField[] fields)
    {
        foreach (TMP_InputField field in fields)
        {
            if (field == null || string.IsNullOrWhiteSpace(field.text))
            {
                ShowMessage("Please fill in all fields");
                return false;
            }
        }
        return true;
    }

    // History Notepad Button lock & Experience tracking

    public void RefreshHistoryButtonState()
    {
        if (!CheckFirebase() || auth.CurrentUser == null)
        {
            cachedExperienceVisits = 0;
            hasPlayedHorizontalAnimation = false;
            SetHistoryButtonLocked(true);
            return;
        }

        GetExperienceCompletedReference(auth.CurrentUser.UserId)
            .GetValueAsync()
            .ContinueWithOnMainThread(task =>
            {
                if (task.IsCanceled || task.IsFaulted)
                {
                    Debug.LogError(task.Exception);
                    SetHistoryButtonLocked(true);
                    return;
                }

                hasPlayedHorizontalAnimation = IsTrue(task.Result);
                SetHistoryButtonLocked(!hasPlayedHorizontalAnimation);
            });
    }

    // users/<userId>/PlayerInfo/experienceCompleted, set to true by FirebaseUpdater when the player finishes the AR experience
    private DatabaseReference GetExperienceCompletedReference(string userId)
    {
        return FirebaseDatabase.DefaultInstance
            .GetReference("users")
            .Child(userId)
            .Child("PlayerInfo")
            .Child("experienceCompleted");
    }

    // True only if the saved value exists and is true
    private static bool IsTrue(DataSnapshot snapshot)
    {
        return snapshot.Exists && snapshot.Value != null && bool.TryParse(snapshot.Value.ToString(), out bool value) && value;
    }

    public void SetHistoryButtonLocked(bool isLocked)
    {
        if (historyButton != null)
        {
            historyButton.interactable = !isLocked;
        }

        if (historyLockIcon != null)
        {
            historyLockIcon.SetActive(isLocked);
        }
    }

    public void OnExperienceButtonClicked()
    {
        StartCoroutine(LoadExperienceScene());

        if(!CheckFirebase())
            return;

        FirebaseUser user = auth.CurrentUser;
        if (user == null)
        {
            return;
        }

        DatabaseReference visitsRef = FirebaseDatabase.DefaultInstance
            .GetReference("users")
            .Child(user.UserId)
            .Child("playerStatistics")
            .Child("experienceVisits");
        
        visitsRef.RunTransaction(mutableData =>
        {
            long currentVisits = 0;
            if (mutableData.Value != null && long.TryParse(mutableData.Value.ToString(), out long parsed))
            {
                currentVisits = parsed;
            }

            mutableData.Value = currentVisits + 1;
            return TransactionResult.Success(mutableData);
        }).ContinueWithOnMainThread (task =>
        {
            if (task.IsCanceled || task.IsFaulted)
            {
                Debug.LogError(task.Exception);
                return;
            }

            long updatedVisits = 0;
            if (task.Result.Value != null && long.TryParse(task.Result.Value.ToString(), out long newCount))
            {
                    updatedVisits = newCount;
             }

                // Only counts the visit; View History unlocks when the experience is finished, not started
                cachedExperienceVisits = (int)updatedVisits;
            });
    }

    // Hides the start screen straight away, shows "Loading..." and loads the AR scene in the background
    private IEnumerator LoadExperienceScene()
    {
        Canvas canvas = GetComponent<Canvas>();
        TMP_Text fontSource = GetComponentInChildren<TMP_Text>(true);

        if (canvas != null)
            canvas.enabled = false;

        TMP_Text loadingText = CreateLoadingScreen(fontSource);

        // Fade the menu music out while the AR scene loads
        if (BackgroundMusic.Instance != null)
            BackgroundMusic.Instance.FadeOut();

        // Let one frame draw the loading screen so the tap shows instantly
        yield return null;

        AsyncOperation load = SceneManager.LoadSceneAsync("Horizontals_Animation");

        // Show the start screen again if the scene could not be loaded
        if (load == null)
        {
            Destroy(loadingText.canvas.gameObject);
            if (canvas != null)
                canvas.enabled = true;
            if (BackgroundMusic.Instance != null)
                BackgroundMusic.Instance.FadeIn();
            yield break;
        }

        // Animate the dots until the AR scene takes over
        int dots = 0;
        while (!load.isDone)
        {
            dots = dots % 3 + 1;
            loadingText.text = "Loading" + new string('.', dots);
            yield return new WaitForSeconds(0.4f);
        }
    }

    // Builds a full-screen loading overlay; it belongs to this scene, so it is removed when the AR scene loads
    private TMP_Text CreateLoadingScreen(TMP_Text fontSource)
    {
        GameObject root = new GameObject("LoadingScreen", typeof(Canvas), typeof(CanvasScaler));
        Canvas loadingCanvas = root.GetComponent<Canvas>();
        loadingCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        loadingCanvas.sortingOrder = 100;

        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 2400);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject background = new GameObject("Background", typeof(RectTransform), typeof(Image));
        background.transform.SetParent(root.transform, false);
        StretchToFill(background.GetComponent<RectTransform>());
        background.GetComponent<Image>().color = new Color(0.36f, 0.2f, 0.1f);

        GameObject textObject = new GameObject("LoadingText", typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(root.transform, false);
        StretchToFill(textObject.GetComponent<RectTransform>());

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        if (fontSource != null)
            text.font = fontSource.font;
        text.text = "Loading";
        text.fontSize = 96;
        text.alignment = TextAlignmentOptions.Center;
        text.color = new Color(0.96f, 0.9f, 0.78f);

        return text;
    }

    private static void StretchToFill(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    // Error Handling

    private void ShowFirebaseError(Exception exception)
    {
        Debug.LogError(exception);

        string error = exception != null? exception.ToString().ToLower(): "";

        if (error.Contains("wrong-password") || error.Contains("invalid-credential"))
            ShowMessage("Incorrect email or password");

        else if (error.Contains("invalid-email"))
            ShowMessage("Invalid email address");
        
        else if (error.Contains("user-not-found"))
            ShowMessage("Account does not exist");

        else if (error.Contains("email-already-in-use"))
            ShowMessage("Email is already in use");

        else if (error.Contains("weak-password"))
            ShowMessage("Password is not strong enough");
        
        else if (error.Contains("network-request-failed"))
            ShowMessage("Network error. Check your internet");

        else if (error.Contains("too-many-requests"))
            ShowMessage("Too many attempts. Try again later");
        
        else
            ShowMessage("Authentication failed. Please try again");
    }

    // Navigating Scenes

    public void GoToSignupScene()
    {
        SceneManager.LoadScene("SignupScene");
    }

    public void GoToLoginScene()
    {
        SceneManager.LoadScene("LoginScene");
    }

    public void GoToChangePasswordScene()
    {
        SceneManager.LoadScene("ChangePasswordScene");
    }

    public void GoToStartScreenScene()
    {
        SceneManager.LoadScene("StartScreenScene");
    }

    public void GoToHistoryScene()
    {
        // History only opens once the player has finished the experience at least once
        if (hasPlayedHorizontalAnimation)
        {
            SceneManager.LoadScene("HistoryScene");
            return;
        }

        if (!CheckFirebase() || auth.CurrentUser == null)
        {
            return;
        }

        GetExperienceCompletedReference(auth.CurrentUser.UserId)
            .GetValueAsync()
            .ContinueWithOnMainThread(task =>
            {
                if (task.IsCanceled || task.IsFaulted)
                {
                    Debug.LogError(task.Exception);
                    return;
                }

                hasPlayedHorizontalAnimation = IsTrue(task.Result);
                SetHistoryButtonLocked(!hasPlayedHorizontalAnimation);

                if (hasPlayedHorizontalAnimation)
                {
                    SceneManager.LoadScene("HistoryScene");
                }
            });
    }   

    public void GoToHorizontals_Animation()
    {
        SceneManager.LoadScene("Horizontals_Animation");
    }

    public void GoToLeaderboardScene()
    {
        StartCoroutine(GoToLeaderboardSceneRoutine());
    }

    private IEnumerator GoToLeaderboardSceneRoutine()
    {
        if (TimerManager.Instance != null)
        {
            yield return StartCoroutine(
                TimerManager.Instance.SaveCurrentPlaytimeCoroutine()
            );
        }

        SceneManager.LoadScene("LeaderboardScene");
    }

    // Signup

    public void Signup()
    {
        if (!CheckFirebase())
            return;
        
        if (!CheckFields(emailInput, passwordInput, nameInput))
        return;

        string email = emailInput.text.Trim();
        string password = passwordInput.text;
        string playerName = nameInput.text.Trim();

        if (password.Length < 6)
        {
            ShowMessage("Password must be at least 6 characters");
            return;
        }

        ClearMessage();

        auth.CreateUserWithEmailAndPasswordAsync(email, password)
        .ContinueWithOnMainThread(task =>
        {
            if (task.IsCanceled || task.IsFaulted)
            {
                ShowFirebaseError(task.Exception);
                return;
            }

            FirebaseUser user = task.Result.User;

            var userData = new Dictionary<string, object>
            {
                {"name", playerName},
                {"email", email},

                {"playerStatistics", new Dictionary<string, object>
                    {
                        {"totalPlaytimeSeconds", 0d},
                        {"lastSessionSeconds", 0d},
                        {"experienceVisits", 0},
                        {"loginAmount", 0},
                        {"numberofChangePassword", 0}
                    }
                }
            };

            FirebaseDatabase.DefaultInstance
                .GetReference("users")
                .Child(user.UserId)
                .SetValueAsync(userData)
                .ContinueWithOnMainThread(dbTask =>
                {
                    if (dbTask.IsCanceled || dbTask.IsFaulted)
                    {
                        Debug.LogError(dbTask.Exception);
                        ShowMessage("Failed to save user data");
                        return;
                    }

                    cachedExperienceVisits = 0;
                    hasPlayedHorizontalAnimation = false;
                    SetHistoryButtonLocked(true);

                    ShowMessage("Sign up Successful");
                    SceneManager.LoadScene("LoadingScreenScene");
                });
        });
    }

    // Login

    public void Login()
    {
        if(!CheckFirebase())
            return;
        
        if (!CheckFields(emailInput, passwordInput))
            return;

        string email = emailInput.text.Trim();
        string password = passwordInput.text;

        ClearMessage();

        auth.SignInWithEmailAndPasswordAsync(email, password)
            .ContinueWithOnMainThread(task =>
            {
                if (task.IsCanceled || task.IsFaulted)
                {
                    ShowFirebaseError(task.Exception);
                    return;
                }

                FirebaseUser user = task.Result.User;

                Debug.Log("Log in successful " + user.Email);
                ShowMessage("Log in Successful");
                IncreaseLoginAmount(user);
                RefreshHistoryButtonState();
                SceneManager.LoadScene("LoadingScreenScene");
            });
    }

    private void IncreaseLoginAmount(FirebaseUser user)
    {
        if (user == null)
            return;

        DatabaseReference loginRef = 
        FirebaseDatabase.DefaultInstance
            .GetReference("users")
            .Child(user.UserId)
            .Child("playerStatistics")
            .Child("loginAmount");

        loginRef.RunTransaction(mutableData =>
        {
            long currentAmount = 0;

            if (mutableData.Value != null && long.TryParse(mutableData.Value.ToString(), out long parsed))
            {
                currentAmount = parsed;
            }

            mutableData.Value = currentAmount + 1;

            return TransactionResult.Success(mutableData);
            
        }).ContinueWithOnMainThread(task =>
        {
            if (task.IsCanceled || task.IsFaulted)
            {
                Debug.LogError("Fail to update loginAmount: " + task.Exception);
                    return;
            }

            Debug.Log("Login amount updated Successfully");
        });
        
    }

    private void IncreasePasswordChangeAmount(FirebaseUser user)
    {
        if (user == null)
            return;
        
        DatabaseReference passwordRef =
        FirebaseDatabase.DefaultInstance
            .GetReference("users")
            .Child(user.UserId)
            .Child("playerStatistics")
            .Child("numberofChangePassword");

        passwordRef.RunTransaction(mutableData =>
        {
            long currentAmount = 0;

            if (mutableData.Value != null && long.TryParse(mutableData.Value.ToString(), out long parsed))
            {
                currentAmount = parsed;
            }

            mutableData.Value = currentAmount + 1;
            return TransactionResult.Success(mutableData);
        }).ContinueWithOnMainThread(task =>
        {
            if (task.IsCanceled || task.IsFaulted)
            {
                Debug.LogError("Fail to update password change amount: " + task.Exception);
                    return;
            }

            Debug.Log("Password change amount updated Successfully");
        });
    }

    // Logout

    public void Logout()
    {
        StartCoroutine(LogoutRoutine());
    }

    private IEnumerator LogoutRoutine()
    {
        if (!CheckFirebase())
            yield break;

        if (TimerManager.Instance != null)
        {
            yield return StartCoroutine(
                    TimerManager.Instance.StopAndSaveCoroutine()
            );
        }

        auth.SignOut();
        cachedExperienceVisits = 0;
        hasPlayedHorizontalAnimation = false;
        SetHistoryButtonLocked(true);

        Debug.Log("User Logged out");
        SceneManager.LoadScene("LoginScene");
    }

    // Change Password

    public void ChangePassword()
    {
        if (!CheckFirebase())
            return;

        if (!CheckFields(emailInput, currentPasswordInput, newPasswordInput))
            return;

        string email = emailInput.text.Trim();
        string currentPassword = currentPasswordInput.text;
        string newPassword = newPasswordInput.text;

        if (newPassword.Length < 6)
        {
            ShowMessage("Password must be at least 6 characters");
            return;
        }

        if (currentPassword == newPassword)
        {
            ShowMessage("New password must be different");
            return;
        }

        ClearMessage();

        FirebaseUser user = auth.CurrentUser;

        if (user == null)
        {
            auth.SignInWithEmailAndPasswordAsync(
                email, currentPassword
            ).ContinueWithOnMainThread(loginTask =>
            {
                if (loginTask.IsCanceled || loginTask.IsFaulted)
                {
                ShowFirebaseError(loginTask.Exception);
                return;
                }
                UpdateUserPassword(
                    loginTask.Result.User,
                    newPassword
                );
            });

            return;
        }

        if (!string.Equals(
            user.Email,
            email,
            StringComparison.OrdinalIgnoreCase))
        {
            ShowMessage("Email doesn't match logged in account");
            return;
        }

        Credential credential = EmailAuthProvider.GetCredential(
            email, currentPassword
        );

        user.ReauthenticateAsync(credential)
            .ContinueWithOnMainThread(authTask =>
            {
                if (authTask.IsCanceled || authTask.IsFaulted)
                {
                    Debug.LogError(authTask.Exception);
                    ShowMessage("Current password incorrect");
                    return;
                }

                UpdateUserPassword(user, newPassword);
            });
    }

    // Update player's Firebase Authentication password
    private void UpdateUserPassword(FirebaseUser user, string newPassword)
    {
        if (user == null)
        {
            ShowMessage("Authentication failed");
            return;
        }

        user.UpdatePasswordAsync(newPassword)
            .ContinueWithOnMainThread(updateTask =>
            {
                if (updateTask.IsCanceled || updateTask.IsFaulted)
                {
                    ShowFirebaseError(updateTask.Exception);
                    return;
                }
                
                ShowMessage("Password changed Successfully");
                IncreasePasswordChangeAmount(user);

                if (currentPasswordInput != null) 
                    currentPasswordInput.text = "";

                if (newPasswordInput != null) 
                    newPasswordInput.text = "";

                if (emailInput != null) 
                    emailInput.text = "";
            });
    }

}
