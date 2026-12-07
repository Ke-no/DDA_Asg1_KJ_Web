using System.Threading.Tasks;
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

    private void ShowMessage(string message)
    {
        eventInfo.text = $" {message}";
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

    public void GoToHorizontals_Animation()
    {
        SceneManager.LoadScene("Horizontals_Animation");
    }


    public void Signup()
    {
        if (eventInfo == null)
        {
            Debug.LogError("Assign EventInfo in Inspector.");
            return;
        }

        if (!CheckFields(emailInput, passwordInput, nameInput))
        return;

        string email = emailInput.text.Trim();
        string password = passwordInput.text;
        string name = nameInput.text.Trim();

        if (password.Length < 6)
        {
            ShowMessage("Password must be at least 6 characters.");
            return;
        }
        ClearMessage();

        FirebaseAuth.DefaultInstance
        .CreateUserWithEmailAndPasswordAsync(email, password)
        .ContinueWithOnMainThread(task =>
        {
            if (task.IsCanceled || task.IsFaulted)
            {
                ShowMessage("Signup failed. Please try again.");
                Debug.LogError(task.Exception);
                return;
            }

            FirebaseUser user = task.Result.User;

            var userData = new System.Collections.Generic.Dictionary<string, object>
            {
                {"name", name},
                {"email", email}
            };

            FirebaseDatabase.DefaultInstance
            .GetReference("users")
            .Child(user.UserId)
            .SetValueAsync(userData)
            .ContinueWithOnMainThread(dbTask =>
            {
                if (dbTask.IsCanceled || dbTask.IsFaulted)
                {
                    ShowMessage("Failed to save user data.");
                    Debug.LogError(dbTask.Exception);
                    return;
                }

                ShowMessage("Signup Successful");
                SceneManager.LoadScene("LoadingScreenScene");
            });
        });
    }

    public void Login()
    {
        if (eventInfo == null)
        {
            Debug.LogError("Assign EventInfo in Inspector");
            return;
        }

    if (!CheckFields(emailInput, passwordInput))
        return;

    string email = emailInput.text.Trim();
    string password = passwordInput.text;
    ClearMessage();

    FirebaseAuth.DefaultInstance
    .SignInWithEmailAndPasswordAsync(email, password)
    .ContinueWithOnMainThread(task =>
    {
        if (task.IsCanceled || task.IsFaulted)
        {
            ShowMessage("Wrong email or password");
            Debug.LogError(task.Exception);
            return;
        }

        ShowMessage("Login successful");
        SceneManager.LoadScene("LoadingScreenScene");
    });
}

public void ChangePassword()
    {
        if (eventInfo == null)
        {
            Debug.LogError("Assign EventInfo in Inspector.");
            return;
        }

        if (!CheckFields(currentPasswordInput, newPasswordInput))
            return;
        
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

        FirebaseUser user = FirebaseAuth.DefaultInstance.CurrentUser;

        if (user == null || string.IsNullOrEmpty(user.Email))
        {
            ShowMessage("Please login first");
            return;
        }

        ClearMessage();

        Credential credential = EmailAuthProvider.GetCredential(user.Email, currentPassword);

        user.ReauthenticateAsync(credential)
        .ContinueWithOnMainThread(authTask =>
        {
            if (authTask.IsCanceled || authTask.IsFaulted)
            {
                ShowMessage("Current password is incorrect.");
                Debug.LogError(authTask.Exception);
                return;
            }

            user.UpdatePasswordAsync(newPassword).ContinueWithOnMainThread(updateTask =>
            {
                if (updateTask.IsCanceled || updateTask.IsFaulted)
                {
                    ShowMessage("Failed to update password. Please try again");
                    Debug.LogError(updateTask.Exception);
                    return;
                }
                ShowMessage("Password changed successfully");
                Debug.Log("Password updated successfully");

                currentPasswordInput.text = "";
                newPasswordInput.text = "";
            });
        });
    }

}