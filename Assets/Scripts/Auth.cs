using System.Threading.Tasks;
using Firebase.Auth;
using Firebase.Database;
using Firebase.Extensions;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class Auth : MonoBehaviour
{
    public TMP_InputField emailInput;
    public TMP_InputField passwordInput;
    public TMP_InputField nameInput;

    public void GoToSignupScene()
    {
        SceneManager.LoadScene("SignupScene");
    }

    public void Signup()
    {
        if (emailInput == null || passwordInput == null || nameInput == null)
        {
            Debug.LogError("Assign Email, Password and Name Input in Inspector before calling Signup");
            return;
        }

        FirebaseAuth.DefaultInstance.CreateUserWithEmailAndPasswordAsync(emailInput.text, passwordInput.text)
        .ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted)
            {
                Debug.LogError(task.Exception);
            }
            else if (task.IsCanceled) {
                Debug.LogError("Sign up cancelled");
            } else {
                var user = task.Result.User;

                FirebaseDatabase.DefaultInstance
                    .GetReference("users")
                    .Child(user.UserId)
                    .Child("name")
                    .SetValueAsync(nameInput.text)
                    .ContinueWithOnMainThread(dbTask =>
                    {
                        if (dbTask.IsFaulted)
                        {
                            Debug.LogError(dbTask.Exception);
                        }
                        else if (dbTask.IsCanceled) {
                            Debug.LogError("Saving name cancelled");
                        } else {
                            Debug.Log($"Sign up successful: {nameInput.text}");
                            SceneManager.LoadScene("LoadingScreenScene");
                        }
                    });
            }
        });
    }

    public void GoToLoginScene()
    {
        SceneManager.LoadScene("LoginScene");
    }

    public void Login()
    {
        if (emailInput == null || passwordInput == null)
        {
            Debug.LogError("Assign Email and Password Input in the Inspector before calling Login");
            return;
        }

        FirebaseAuth.DefaultInstance
            .SignInWithEmailAndPasswordAsync(emailInput.text, passwordInput.text).ContinueWithOnMainThread(task =>
            {
                if (task.IsFaulted)
                {
                    Debug.LogError(task.Exception);
                }
                else if (task.IsCanceled) {
                    Debug.LogError("Login cancelled");
                } else {
                    var user = task.Result.User;
                    Debug.Log($"Login Successful");
                    SceneManager.LoadScene("LoadingScreenScene");
                }
            });
    }
}