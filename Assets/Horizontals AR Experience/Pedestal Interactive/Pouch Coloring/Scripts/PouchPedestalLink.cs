// Links the pouch colouring experience to the placed pedestal.

using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.ARFoundation;


[DisallowMultipleComponent]
public sealed class PouchPedestalLink : MonoBehaviour
{
    private const string ExperienceScene = "Horizontals_Animation";
    private const string PouchSlot = "PedestalPivot/ItemSpawnPoint/Pouch";

    [Header("Interaction")]
    [SerializeField] private PouchColoringController interactionPrefab;
    [SerializeField] private PouchColorTarget big;
    [SerializeField] private PouchColorTarget medium;
    [SerializeField] private PouchColorTarget small;
    [SerializeField] private PouchAnimationEvents completionAnimation;

    [Header("Pose within the pedestal slot")]
    [SerializeField] private Vector3 localPosition;
    [SerializeField] private Vector3 localEulerAngles;
    [SerializeField, Min(.01f)] private float uniformScale = 1f;

    //the three pouch colour targets
    public PouchColorTarget Big
    {
        get { return big; }
    }

    public PouchColorTarget Medium
    {
        get { return medium; }
    }

    public PouchColorTarget Small
    {
        get { return small; }
    }

    //start the animation that finishes the pouch colouring experience
    public void BeginCompletion()
    {
        if (completionAnimation != null)
        {
            completionAnimation.BeginCompletion();
        }
    }

    //set up the pouch colouring controller when this scene loads
    private void Awake()
    {
        //only the original pouch in the experience scene does the setup
        if (gameObject.scene.name != ExperienceScene || transform.parent != null)
        {
            return;
        }

        // Hide the display instance before the first frame while the UI owns its event subscriptions.
        gameObject.SetActive(false);

        //find the scene objects the pouch colouring needs
        PedestalPlacementCoordinator coordinator = FindInScene<PedestalPlacementCoordinator>();
        ARTrackedImageManager imageManager = FindInScene<ARTrackedImageManager>();
        ExperienceAimInput input = null;
        if (coordinator != null)
        {
            input = coordinator.GetComponent<ExperienceAimInput>();
        }

        //stop if anything needed is missing
        if (interactionPrefab == null || input == null || imageManager == null
            || big == null || medium == null || small == null
            || !big.IsConfigured || !medium.IsConfigured || !small.IsConfigured)
        {
            Debug.LogError("Pouch colouring needs the controller prefab, three body targets, and the scene's shared aim input and AR rig.", this);
            return;
        }

        //there should only be one pouch colouring controller
        if (FindInScene<PouchColoringController>() != null)
        {
            Debug.LogError("More than one root pouch assembly was found. Only one can join the pedestal.", this);
            return;
        }

        //create the controller and make sure it is in this scene
        PouchColoringController interaction = Instantiate(interactionPrefab);
        interaction.name = interactionPrefab.name;
        if (interaction.gameObject.scene != gameObject.scene)
        {
            SceneManager.MoveGameObjectToScene(interaction.gameObject, gameObject.scene);
        }

        //connect it to the aim input, or remove it if it couldn't be set up
        if (interaction.Initialize(this, coordinator, imageManager))
        {
            input.RegisterPouches(interaction);
        }
        else
        {
            Destroy(interaction.gameObject);
        }
    }

    //move this pouch into the pedestal's pouch slot
    public bool AttachToPedestal(GameObject pedestal)
    {
        Transform slot = null;
        if (pedestal != null)
        {
            slot = pedestal.transform.Find(PouchSlot);
        }

        if (slot == null)
        {
            Debug.LogError("Pouch colouring could not find PedestalPivot/ItemSpawnPoint/Pouch on the spawned pedestal.", this);
            return false;
        }

        transform.SetParent(slot, false);
        transform.SetLocalPositionAndRotation(localPosition, Quaternion.Euler(localEulerAngles));
        transform.localScale = Vector3.one * uniformScale;

        // The pedestal controller owns the slot. When it rises, it reveals this child.
        gameObject.SetActive(true);
        return true;
    }

    //find a component, but only in the same scene as this pouch
    private T FindInScene<T>() where T : Component
    {
        foreach (T candidate in FindObjectsByType<T>(FindObjectsSortMode.None))
        {
            if (candidate.gameObject.scene == gameObject.scene)
            {
                return candidate;
            }
        }
        return null;
    }
}
