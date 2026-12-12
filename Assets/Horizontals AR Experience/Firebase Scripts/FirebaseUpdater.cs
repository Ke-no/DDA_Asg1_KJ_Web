// Uploads the Horizontals AR experience results for the logged in user.

using UnityEngine;

public class FirebaseUpdater : FirebaseUserDataUploader
{
    //optional, the pouch controller is spawned at runtime so it is found automatically if left empty
    [SerializeField] private PouchColoringController pouchColoring;

    //stops the same play-through uploading its colours twice (on confirm and again when the animation ends)
    private bool coloursUploaded;

    private void Start()
    {
        //player has started the experience, but don't overwrite it if they already completed it before
        SaveValueIfEmpty("experienceCompleted", false);

        //upload the colours as soon as the player confirms, so they are saved even if the player leaves early
        ListenForConfirmedPouch();
    }

    private void OnDestroy()
    {
        if (pouchColoring != null)
        {
            pouchColoring.OnPouchInteractionCompleted.RemoveListener(UploadConfirmedColours);
        }
    }

    //find the pouch controller and listen for the player confirming their design
    private void ListenForConfirmedPouch()
    {
        if (pouchColoring == null)
        {
            pouchColoring = FindFirstObjectByType<PouchColoringController>(FindObjectsInactive.Include);
        }

        if (pouchColoring == null)
        {
            Debug.LogWarning("No pouch colouring controller found, colours will be uploaded when the experience ends instead.");
            return;
        }

        pouchColoring.OnPouchInteractionCompleted.AddListener(UploadConfirmedColours);
    }

    //upload the 3 pouch colours the player picked, replacing whatever was saved from an earlier play-through
    public void UploadPouchColours(Color big, Color medium, Color small)
    {
        //create a pouch colours object, colours are saved as hex e.g. "#A1B2C3"
        var colours = new PouchColours();
        colours.big = "#" + ColorUtility.ToHtmlStringRGB(big);
        colours.medium = "#" + ColorUtility.ToHtmlStringRGB(medium);
        colours.small = "#" + ColorUtility.ToHtmlStringRGB(small);

        //convert colours to json
        var json = JsonUtility.ToJson(colours);

        //save json to users/<userId>/PlayerInfo/pouchColours, this overwrites the previous colours
        SaveJson("pouchColours", json);

        Debug.Log($"Uploading pouch colours: big {colours.big}, medium {colours.medium}, small {colours.small}");
    }

    //upload this play-through's confirmed colours once
    private void UploadConfirmedColours()
    {
        if (coloursUploaded)
        {
            return;
        }

        //only upload colours if the player confirmed their pouch design
        if (pouchColoring == null || !pouchColoring.IsComplete)
        {
            Debug.Log("No confirmed pouch design found, colours were not uploaded.");
            return;
        }

        coloursUploaded = true;
        UploadPouchColours(pouchColoring.BigColor, pouchColoring.MediumColor, pouchColoring.SmallColor);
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

        //uploads the colours here only if they weren't already uploaded when the player confirmed
        UploadConfirmedColours();

        SetExperienceCompleted(true);
    }
}
