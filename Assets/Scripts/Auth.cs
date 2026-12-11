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

        FirebaseDatabase.DefaultInstance
            .GetReference("users")
            .Child(auth.CurrentUser.UserId)
            .Child("playerStatistics")
            .Child("experienceVisits")
            .GetValueAsync()
            .ContinueWithOnMainThread(task =>
            {
                if (task.IsCanceled || task.IsFaulted)
                {
                    Debug.LogError(task.Exception);
                    SetHistoryButtonLocked(true);
                    return;
                }

                long visits = 0;
                if (task.Result.Exists && task.Result.Value != null && long.TryParse(task.Result.Value.ToString(), out long parsedVisits))
                {
                    visits = parsedVisits;
                }

                cachedExperienceVisits = (int)visits;
                hasPlayedHorizontalAnimation = visits >= 1;
                SetHistoryButtonLocked(!hasPlayedHorizontalAnimation);
            });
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

                cachedExperienceVisits = (int)updatedVisits;
                hasPlayedHorizontalAnimation = updatedVisits >= 1;
                SetHistoryButtonLocked(!hasPlayedHorizontalAnimation);

                SceneManager.LoadScene("Horizontals_Animation");
            });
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
        if (hasPlayedHorizontalAnimation || cachedExperienceVisits >= 1)
        {
            SceneManager.LoadScene("HistoryScene");
            return;
        }

        if (!CheckFirebase() || auth.CurrentUser == null)
        {
            return;
        }

        FirebaseDatabase.DefaultInstance
            .GetReference("users")
            .Child(auth.CurrentUser.UserId)
            .Child("playerStatistics")
            .Child("experienceVisits")
            .GetValueAsync()
            .ContinueWithOnMainThread(task =>
            {
                if (task.IsCanceled || task.IsFaulted)
                {
                    Debug.LogError(task.Exception);
                    return;
                }

                long visits = 0;
                if (task.Result.Exists && task.Result.Value != null && long.TryParse(task.Result.Value.ToString(), out long parsedVisits))
                {
                    visits = parsedVisits;
                }

                cachedExperienceVisits = (int)visits;
                hasPlayedHorizontalAnimation = visits >= 1;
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
