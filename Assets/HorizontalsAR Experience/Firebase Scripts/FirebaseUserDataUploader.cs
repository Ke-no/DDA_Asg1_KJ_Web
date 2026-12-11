// Script that links the AR experience to the Firebase Realtime Database.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Firebase;
using Firebase.Auth;
using Firebase.Database;
using Firebase.Extensions;
using UnityEngine;

public class FirebaseUserDataUploader : MonoBehaviour
{
    private const string UsersNode = "users";

    [SerializeField] private string rootNode = "horizontalsExperience";
    [SerializeField] private bool logUploads = true;

    // Shared by every uploader so Firebase's dependency check only runs once.
    private static Task<DependencyStatus> dependencyCheck;

    // Gives other scripts the node this component writes into.
    public string RootNode => rootNode;

    // Returns the logged-in user's ID, or null when Firebase isn't ready or nobody is logged in.
    public static string CurrentUserId
    {
        get
        {
            if (dependencyCheck == null || !dependencyCheck.IsCompleted || dependencyCheck.IsFaulted
                || dependencyCheck.IsCanceled || dependencyCheck.Result != DependencyStatus.Available)
                return null;
            return FirebaseAuth.DefaultInstance.CurrentUser?.UserId;
        }
    }

    // Writes one value to users/{userId}/{rootNode}/{path}, replacing what was there.
    public void SetValue(string path, object value, Action<bool> onComplete = null)
    {
        Upload(path, reference => reference.SetValueAsync(value), onComplete);
    }

    // Writes several children under users/{userId}/{rootNode}/{path} without removing the other children.
    // Keys can contain slashes (e.g. "pouchColours/big") to update nested values in one write.
    public void UpdateValues(string path, IDictionary<string, object> values, Action<bool> onComplete = null)
    {
        Upload(path, reference => reference.UpdateChildrenAsync(values), onComplete);
    }

    // Writes a value only if nothing is stored there yet, so existing data is never overwritten.
    public void SetValueIfMissing(string path, object value, Action<bool> onComplete = null)
    {
        Upload(path, reference => reference.RunTransaction(data =>
        {
            if (data.Value == null)
                data.Value = value;
            return TransactionResult.Success(data);
        }), onComplete);
    }

    // Waits for Firebase, checks that a user is logged in, then runs the write on the user's node.
    private void Upload(string path, Func<DatabaseReference, Task> write, Action<bool> onComplete)
    {
        string fullPath = string.IsNullOrWhiteSpace(path) ? rootNode : $"{rootNode}/{path}";

        EnsureFirebaseReady().ContinueWithOnMainThread(ready =>
        {
            if (!ready.Result)
            {
                Debug.LogError($"Firebase is not available, so '{fullPath}' was not uploaded.");
                onComplete?.Invoke(false);
                return;
            }

            string userId = FirebaseAuth.DefaultInstance.CurrentUser?.UserId;
            if (string.IsNullOrEmpty(userId))
            {
                Debug.LogWarning($"No user is logged in, so '{fullPath}' was not uploaded.");
                onComplete?.Invoke(false);
                return;
            }

            write(GetUserReference(userId, path)).ContinueWithOnMainThread(task =>
            {
                bool succeeded = !task.IsFaulted && !task.IsCanceled;
                if (!succeeded)
                    Debug.LogError($"Firebase upload to users/{userId}/{fullPath} failed: {task.Exception}");
                else if (logUploads)
                    Debug.Log($"Firebase upload to users/{userId}/{fullPath} succeeded.");
                onComplete?.Invoke(succeeded);
            });
        });
    }

    // Builds the reference users/{userId}/{rootNode}/{path}.
    private DatabaseReference GetUserReference(string userId, string path)
    {
        DatabaseReference reference = FirebaseDatabase.DefaultInstance.GetReference(UsersNode).Child(userId);
        if (!string.IsNullOrWhiteSpace(rootNode))
            reference = reference.Child(rootNode.Trim('/'));
        if (!string.IsNullOrWhiteSpace(path))
            reference = reference.Child(path.Trim('/'));
        return reference;
    }

    // Runs Firebase's dependency check once and reports whether Firebase can be used.
    private static Task<bool> EnsureFirebaseReady()
    {
        if (dependencyCheck == null || dependencyCheck.IsFaulted || dependencyCheck.IsCanceled)
            dependencyCheck = FirebaseApp.CheckAndFixDependenciesAsync();

        return dependencyCheck.ContinueWith(task =>
            !task.IsFaulted && !task.IsCanceled && task.Result == DependencyStatus.Available);
    }
}
