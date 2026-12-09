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
    private FirebaseAuth auth;
    private bool firebaseReady = false;

    private void Start()
    {
        InitializeFirebase();
    }

    private void InitializeFirebase()
    {
        FirebaseApp.CheckAndFixDependenciesAsync()
        .ContinueWithOnMainThread(task =>
        {
            if (task.IsCanceled || task.IsFaulted)
            {
                Debug.LogError(task.Exception);
                ShowMessage("Firebase initialization failed");
                return;
            }

            if (task.Result != DependencyStatus.Available)
            {
                Debug.LogError("Firebase unavailable: " + task.Result);
                ShowMessage("Firebase is unavilable");
                return;
            }

            auth = FirebaseAuth.DefaultInstance;
            firebaseReady = true;

            Debug.Log("Firebase initialized successfully");
        });
    }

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

    public void GoToCollectionScene()
    {
        SceneManager.LoadScene("CollectionScene");
    }

    public void GoToHorizontals_Animation()
    {
        SceneManager.LoadScene("Horizontals_Animation");
    }

    public void GoToLeaderboardScene()
    {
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
                {"totalPlaytimeSeconds", 0d},
                {"lastSessionSeconds", 0d}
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

                SceneManager.LoadScene("LoadingScreenScene");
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

                if (currentPasswordInput != null) 
                    currentPasswordInput.text = "";

                if (newPasswordInput != null) 
                    newPasswordInput.text = "";

                if (emailInput != null) 
                    emailInput.text = "";
            });
    }

}
