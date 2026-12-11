// Uploads the Horizontals AR experience results for the logged-in user to the Realtime Database

using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class FirebaseUpdater : FirebaseUserDataUploader
{
    private const string ColoursNode = "pouchColours";
    private const string CompletedNode = "experienceCompleted";

    [SerializeField] private PouchColoringController pouchColoring;
    [SerializeField] private bool markNotCompletedOnStart = true;

    // Records that the user has started the experience without overwriting a previous completion.
    private void Start()
    {
        if (markNotCompletedOnStart)
            SetValueIfMissing(CompletedNode, false);
    }

    // Uploads the three pouch colours the user picked.
    public void UploadPouchColours(Color big, Color medium, Color small, Action<bool> onComplete = null)
    {
        var colours = new Dictionary<string, object>
        {
            { "big", ToHex(big) },
            { "medium", ToHex(medium) },
            { "small", ToHex(small) },
        };
        UpdateValues(ColoursNode, colours, onComplete);
    }

    // Reads the current colours from a pouch colouring controller and uploads them.
    public void UploadPouchColours(PouchColoringController controller, Action<bool> onComplete = null)
    {
        if (controller == null)
        {
            Debug.LogWarning("No pouch colouring controller was given, so no colours were uploaded.", this);
            onComplete?.Invoke(false);
            return;
        }
        UploadPouchColours(controller.BigColor, controller.MediumColor, controller.SmallColor, onComplete);
    }

    // Saves whether the user has completed the experience.
    public void SetExperienceCompleted(bool completed)
    {
        SetValue(CompletedNode, completed);
    }

    // Saves the confirmed pouch colours and marks the experience as completed, in a single write.
    public void SaveCompletedExperience()
    {
        var updates = new Dictionary<string, object> { { CompletedNode, true } };

        PouchColoringController controller = FindPouchColoring();
        if (controller != null && controller.IsComplete)
        {
            updates[$"{ColoursNode}/big"] = ToHex(controller.BigColor);
            updates[$"{ColoursNode}/medium"] = ToHex(controller.MediumColor);
            updates[$"{ColoursNode}/small"] = ToHex(controller.SmallColor);
        }
        else
        {
            Debug.LogWarning("No confirmed pouch design was found, so only experienceCompleted was uploaded.", this);
        }

        UpdateValues(string.Empty, updates);
    }

    // Uses the assigned controller, or finds the one created at runtime in this scene.
    private PouchColoringController FindPouchColoring()
    {
        if (pouchColoring != null)
            return pouchColoring;

        foreach (PouchColoringController candidate in FindObjectsByType<PouchColoringController>(FindObjectsSortMode.None))
        {
            if (candidate.gameObject.scene == gameObject.scene)
                return pouchColoring = candidate;
        }
        return null;
    }

    // Converts a colour to a readable hex string such as "#A1B2C3".
    private static string ToHex(Color colour) => "#" + ColorUtility.ToHtmlStringRGB(colour);
}
