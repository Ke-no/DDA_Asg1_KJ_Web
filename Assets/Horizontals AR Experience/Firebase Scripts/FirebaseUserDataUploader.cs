// Base script that links the AR experience to the Firebase Realtime Database.

using UnityEngine;
using Firebase.Auth;
using Firebase.Database;
using Firebase.Extensions;

public class FirebaseUserDataUploader : MonoBehaviour
{
    //name of the group under the user where the data is saved, next to "playerStatistics"
    //users/<userId>/PlayerInfo/...
    //a constant so an old value saved in the scene can't send the data somewhere else
    private const string RootNode = "PlayerInfo";

    //get the database spot for the logged in user
    public DatabaseReference GetUserReference()
    {
        var user = FirebaseAuth.DefaultInstance.CurrentUser;

        //nobody is logged in, so there is no user ID to save under
        if (user == null)
        {
            Debug.Log("No user is logged in, data was not saved.");
            return null;
        }

        return FirebaseDatabase.DefaultInstance
        .GetReference("users")
        .Child(user.UserId)
        .Child(RootNode);
    }

    //save a single value, e.g. a bool, number or string
    public void SaveValue(string key, object value)
    {
        var userReference = GetUserReference();
        if (userReference == null)
        {
            return;
        }

        userReference.Child(key)
        .SetValueAsync(value)
        .ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted)
            {
                Debug.LogError(task.Exception);
            }
            else if (task.IsCanceled)
            {
                Debug.Log($"Saving {key} canceled.");
            }
            else
            {
                Debug.Log($"{key} saved to Firebase at {userReference.Child(key)}");
            }
        });
    }

    //save a whole object that was converted to json with JsonUtility.ToJson
    public void SaveJson(string key, string json)
    {
        var userReference = GetUserReference();
        if (userReference == null)
        {
            return;
        }

        userReference.Child(key)
        .SetRawJsonValueAsync(json)
        .ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted)
            {
                Debug.LogError(task.Exception);
            }
            else if (task.IsCanceled)
            {
                Debug.Log($"Saving {key} canceled.");
            }
            else
            {
                Debug.Log($"{key} saved to Firebase at {userReference.Child(key)}");
            }
        });
    }

    //save a value only if nothing is saved there yet, so old data is not overwritten
    public void SaveValueIfEmpty(string key, object value)
    {
        var userReference = GetUserReference();
        if (userReference == null)
        {
            return;
        }

        //read what is saved first
        userReference.Child(key)
        .GetValueAsync()
        .ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted)
            {
                Debug.LogError(task.Exception);
                return;
            }
            else if (task.IsCanceled)
            {
                Debug.Log($"Reading {key} canceled.");
                return;
            }

            //only save if there is no data yet
            if (!task.Result.Exists)
            {
                SaveValue(key, value);
            }
        });
    }
}
