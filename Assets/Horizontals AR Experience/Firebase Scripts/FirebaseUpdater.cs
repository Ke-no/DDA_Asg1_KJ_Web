// Uploads the Horizontals AR experience results for the logged in user.

using UnityEngine;

public class FirebaseUpdater : FirebaseUserDataUploader
{
    //optional, the pouch controller is spawned at runtime so it is found automatically if left empty
    [SerializeField] private PouchColoringController pouchColoring;

    private void Start()
    {
        //player has started the experience, but don't overwrite it if they already completed it before
        SaveValueIfEmpty("experienceCompleted", false);
    }

    //upload the 3 pouch colours the player picked
    public void UploadPouchColours(Color big, Color medium, Color small)
    {
        //create a pouch colours object, colours are saved as hex e.g. "#A1B2C3"
        var colours = new PouchColours();
        colours.big = "#" + ColorUtility.ToHtmlStringRGB(big);
        colours.medium = "#" + ColorUtility.ToHtmlStringRGB(medium);
        colours.small = "#" + ColorUtility.ToHtmlStringRGB(small);

        //convert colours to json
        var json = JsonUtility.ToJson(colours);

        //save json to firebase
        SaveJson("pouchColours", json);
    }

    //save whether the player has completed the experience
    public void SetExperienceCompleted(bool completed)
    {
        if (completed)
        {
            SaveValue("experienceCompleted", true);
        }
        else
        {
            //false is only saved if there is nothing yet, so a completed experience never resets to false
            SaveValueIfEmpty("experienceCompleted", false);
        }
    }

    //called by HorizontalsExperienceEnd when the pouch animation finishes
    public void SaveCompletedExperience()
    {
        //find the pouch controller if it wasn't assigned in the inspector
        if (pouchColoring == null)
        {
            pouchColoring = FindFirstObjectByType<PouchColoringController>();
        }

        //only upload colours if the player confirmed their pouch design
        if (pouchColoring != null && pouchColoring.IsComplete)
        {
            UploadPouchColours(pouchColoring.BigColor, pouchColoring.MediumColor, pouchColoring.SmallColor);
        }
        else
        {
            Debug.Log("No confirmed pouch design found, colours were not uploaded.");
        }

        SetExperienceCompleted(true);
    }
}
