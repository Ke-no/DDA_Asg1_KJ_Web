using System;
using System.Collections.Generic;
using System.Globalization;
using Firebase;
using Firebase.Database;
using Firebase.Extensions;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class Leaderboard : MonoBehaviour
{
    [Header("TOP 1")]
    public TMP_Text top1Name;
    public TMP_Text top1Playtime;

    [Header("TOP 2")]
    public TMP_Text top2Name;
    public TMP_Text top2Playtime;

    [Header("TOP 3")]
    public TMP_Text top3Name;
    public TMP_Text top3Playtime;

    [Header("Rank 4 to 6")]
    public Transform fourthPlaceholder;
    public Transform fifthPlaceholder;
    public Transform sixthPlaceholder;

    [Header("Optional Loading Message")]
    public TMP_Text loadingText;

    private DatabaseReference databaseReference;
    private bool isLoading = false;
    
    private class PlayerData
    {
        public string playerName;
        public long totalPlaytime;
    }

    // Initializes Firebase when LeaderboardScene starts, load after successfully initialized
    private void Start()
    {
        FirebaseApp.CheckAndFixDependenciesAsync()
            .ContinueWithOnMainThread(task =>
            {
                if (task.IsCanceled || task.IsFaulted || task.Result != DependencyStatus.Available)
                {
                    Debug.LogError("Firebase initialization failed.");
                    SetLoadingText("Unable to connect to Firebase");
                    return;
                }

                databaseReference = FirebaseDatabase.DefaultInstance.RootReference;
                LoadLeaderboard();
            });
    }

    // Retrieves data from Firebase, read player names, play time, and sorts players from most to least

    public void LoadLeaderboard()
    {
        if (isLoading || databaseReference == null)
            return;
        
        isLoading = true;
        SetLoadingText("Loading leaderboard");

        databaseReference
            .Child("users")
            .OrderByChild("totalPlaytimeSeconds")
            .LimitToLast(100)
            .GetValueAsync()
            .ContinueWithOnMainThread(task =>
            {
                isLoading = false;

                if (task.IsCanceled || task.IsFaulted)
                {
                    Debug.LogError(task.Exception);
                    SetLoadingText("Fail to load leaderboard");
                    return;
                }

                List<PlayerData> players = 
                    new List<PlayerData>();
                
                foreach (DataSnapshot user in task.Result.Children)
                {
                    string playerName =
                    user.Child("name").Value != null? 
                    user.Child("name").Value.ToString(): "Guest";

                    object timeValue = user.Child("totalPlaytimeSeconds").Value;

                    long playtime = 0;

                    if (timeValue != null)
                    {
                        double parsedTime;

                        if (double.TryParse(
                            timeValue.ToString(),
                            NumberStyles.Any,
                            CultureInfo.InvariantCulture,
                            out parsedTime))
                        {
                            playtime = (long)parsedTime;
                        }
                    }

                    players.Add(new PlayerData {playerName = playerName, totalPlaytime = playtime});
                }

                players.Sort((a, b) => b.totalPlaytime.CompareTo(a.totalPlaytime));

                DisplayLeaderboard(players);
            });
    }

    // Update positions using retrieved players data
    private void DisplayLeaderboard(List<PlayerData> players)
    {
        // Update
        // For Top 1,2,3
        UpdateTopPlayer(0, players, top1Name, top1Playtime);
        UpdateTopPlayer(1, players, top2Name, top2Playtime);
        UpdateTopPlayer(2, players, top3Name, top3Playtime);

        // For Rest of the Ranks
        UpdatePlaceholder(fourthPlaceholder, players, 3);
        UpdatePlaceholder(fifthPlaceholder, players, 4);
        UpdatePlaceholder(sixthPlaceholder, players, 5);

        SetLoadingText(
            players.Count == 0 ? "No Players found." : ""
        );
    }

    // Display player's name and play time
    private void UpdateTopPlayer(
        int index,
        List<PlayerData> players,
        TMP_Text nameText,
        TMP_Text playtimeText
    )
    {
        if (nameText == null || playtimeText == null)
            return;

        if (index >= players.Count)
        {
            nameText.text = "---";
            playtimeText.text = "--:--:--";
            return;
        }

        nameText.text = players[index].playerName;
        playtimeText.text = FormatTime(players[index].totalPlaytime);
    }

    private void UpdatePlaceholder(
        Transform placeholder,
        List<PlayerData> players,
        int index)
    {
        if (placeholder == null)
            return;
        
        Transform nameObject = placeholder.Find("Name");
        Transform playtimeObject = placeholder.Find("Playtime");

        TMP_Text nameText = nameObject != null?
        nameObject.GetComponent<TMP_Text>(): null;

        TMP_Text playtimeText = playtimeObject != null?
        playtimeObject.GetComponent<TMP_Text>(): null;

        if (nameText == null || playtimeText == null)
        {
            Debug.LogError(
                "Missing Name or Playtime text in" +
                placeholder.name
            );
            return;
        }

        // Display this if there's not enough players
        if (index >= players.Count)
        {
            nameText.text = "---";
            playtimeText.text = "--:--:--";
            return;
        }

        nameText.text = players[index].playerName;
        playtimeText.text = FormatTime(players[index].totalPlaytime);
    }

    // Convert total playtime in Hour, Minute, Seconds Format
    private string FormatTime(long seconds)
    {
        TimeSpan time = TimeSpan.FromSeconds(seconds);

        return string.Format(
            "{0:00}:{1:00}:{2:00}",
            (long)time.TotalHours,
            time.Minutes,
            time.Seconds
        );
    }

    // Update loading text displayed in leaderboard UI
    private void SetLoadingText(string message)
    {
        if(loadingText != null)
            loadingText.text = message;
    }

    public void RefreshLeaderboard()
    {
        LoadLeaderboard();
    }

    public void BackToStartScreen()
    {
        SceneManager.LoadScene("StartScreenScene");
    }
}