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

    // Exposes the three pouch colour targets.
    public PouchColorTarget Big => big;
    public PouchColorTarget Medium => medium;
    public PouchColorTarget Small => small;

    // Starts the animation that finishes the pouch colouring experience.
    public void BeginCompletion() => completionAnimation?.BeginCompletion();

    // Wires up the pouch colouring controller when this scene loads.
    private void Awake()
    {
        if (gameObject.scene.name != ExperienceScene || transform.parent != null)
            return;

        // Hide the display instance before the first frame while the UI owns its event subscriptions.
        gameObject.SetActive(false);
        var coordinator = FindInScene<PedestalPlacementCoordinator>();
        var imageManager = FindInScene<ARTrackedImageManager>();
        var input = coordinator != null ? coordinator.GetComponent<ExperienceAimInput>() : null;
        if (interactionPrefab == null || input == null || imageManager == null
            || big == null || medium == null || small == null
            || !big.IsConfigured || !medium.IsConfigured || !small.IsConfigured)
        {
            Debug.LogError("Pouch colouring needs the controller prefab, three body targets, and the scene's shared aim input and AR rig.", this);
            return;
        }

        if (FindInScene<PouchColoringController>() != null)
        {
            Debug.LogError("More than one root pouch assembly was found. Only one can join the pedestal.", this);
            return;
        }

        PouchColoringController interaction = Instantiate(interactionPrefab);
        interaction.name = interactionPrefab.name;
        if (interaction.gameObject.scene != gameObject.scene)
            SceneManager.MoveGameObjectToScene(interaction.gameObject, gameObject.scene);
        if (interaction.Initialize(this, coordinator, imageManager))
            input.RegisterPouches(interaction);
        else
            Destroy(interaction.gameObject);
    }

    // Moves this pouch assembly into the pedestal's pouch slot.
    public bool AttachToPedestal(GameObject pedestal)
    {
        Transform slot = pedestal != null ? pedestal.transform.Find(PouchSlot) : null;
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

    // Finds a component only in the scene that owns this pouch assembly.
    private T FindInScene<T>() where T : Component
    {
        foreach (T candidate in FindObjectsByType<T>(FindObjectsSortMode.None))
            if (candidate.gameObject.scene == gameObject.scene)
                return candidate;
        return null;
    }
}
