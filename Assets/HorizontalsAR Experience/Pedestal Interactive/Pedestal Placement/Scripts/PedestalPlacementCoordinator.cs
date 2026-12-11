//Script for managing the pedestal placement experience, scanning for the hero painting, checking brightness, finding a floor, moving and confirming the pedestal, and transitioning to book and pouch interactions.

using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

public sealed class PedestalPlacementCoordinator : MonoBehaviour
{
    private sealed class TrackedPainting
    {
        public ARTrackedImage Image;
        public Quaternion? Rotation;
        public HorizontalsHeroAnimation Hero;
        public UnityAction Finished;
    }

    public enum ExperienceState
    {
        WaitingForHero, WaitingForBrightness, FindingFloor, RaisingPedestal,
        AwaitingPlacement, MovingPedestal, ConfirmingPlacement, BookInteraction,
        TransitioningToPouch, PouchInteraction
    }

    [Header("Scene References")]
    [SerializeField] private ARTrackedImageManager trackedImageManager;
    [SerializeField] private MeshRenderer dimmerRenderer;
    [SerializeField] private PedestalPlacementSpawner spawner;

    [Header("Placement UI")]
    [SerializeField] private GameObject scanFloorPrompt;
    [SerializeField] private TMP_Text scanPromptText;
    [SerializeField] private GameObject placementPanel;
    [SerializeField] private Button movePedestalButton;
    [SerializeField] private Button confirmPositionButton;
    [SerializeField] private GameObject moveInstructions;
    [SerializeField] private TMP_Text placementStatus;
    [SerializeField] private GameObject placementStatusPanel;

    [Header("Audio")]
    [SerializeField] private AudioSource uiPressAudio;

    [Header("Timing")]
    [SerializeField, Min(0.1f)] private float floorRetryInterval = 0.3f;
    [SerializeField, Min(0.5f)] private float brightnessTimeout = 5f;
    [Header("Activity Events")]
    [SerializeField] private UnityEvent onPlacementConfirmed = new();
    [SerializeField] private UnityEvent onBookInteractionReady = new();
    [SerializeField] private UnityEvent onPouchInteractionReady = new();

    private const string ReferenceImageName = "Horizontals";
    private const string DefaultScanPrompt = "Slowly point your device towards the floor.";
    private const string ScanPaintingPrompt = "Point your device at the Horizontals painting to align the pedestal.";
    private readonly Dictionary<TrackableId, TrackedPainting> trackedPaintings = new();
    private Quaternion? latestPaintingRotation;
    private Quaternion? lockedPaintingRotation;
    private ExperienceState state;
    private PedestalController observedPedestal;
    private float nextHeroScan;
    private float nextFloorScan;
    private bool trackingWasValid;
    private bool completedDescent;
    private bool itemSwapped;
    private bool brightnessFailed;
    private string statusNote;
    private int runVersion;

    // Exposes the current stage of the placement experience.
    public ExperienceState State => state;
    // Reports whether the player can interact with the book.
    public bool CanInteractWithBook => isActiveAndEnabled && state == ExperienceState.BookInteraction;
    // Reports whether the player can interact with the pouch.
    public bool CanInteractWithPouch => isActiveAndEnabled && state == ExperienceState.PouchInteraction;
    // Reports whether the pedestal placement has been confirmed.
    public bool IsPlacementConfirmed => spawner != null && spawner.IsConfirmed;
    // Returns the currently spawned pedestal, if one exists.
    public GameObject SpawnedPedestal => spawner != null && spawner.Pedestal != null
        ? spawner.Pedestal.gameObject : null;
    // Exposes the event raised when placement is confirmed.
    public UnityEvent OnPlacementConfirmed => onPlacementConfirmed;
    // Exposes the event raised when book interaction becomes available.
    public UnityEvent OnBookInteractionReady => onBookInteractionReady;
    // Exposes the event raised when pouch interaction becomes available.
    public UnityEvent OnPouchInteractionReady => onPouchInteractionReady;
    // Provides the audio source used for UI button presses.
    public AudioSource UiPressAudio => uiPressAudio;

    // Finds the closest tracked hero that can be aimed at by the given ray.
    public HorizontalsHeroAnimation FindAimedHero(Ray ray, float distance, out bool hasPainting)
    {
        hasPainting = false;
        HorizontalsHeroAnimation nearest = null;
        foreach (TrackedPainting painting in trackedPaintings.Values)
        {
            if (painting.Image == null || painting.Image.trackingState != TrackingState.Tracking
                || painting.Hero == null || !painting.Hero.CanAim)
                continue;

            hasPainting = true;
            if (painting.Hero.TryAim(ray, distance, out RaycastHit hit))
            {
                nearest = painting.Hero;
                distance = hit.distance;
            }
        }
        return nearest;
    }

    // Resets the experience state and starts listening for tracked paintings.
    private void OnEnable()
    {
        statusNote = null;
        brightnessFailed = false;
        latestPaintingRotation = null;
        lockedPaintingRotation = null;
        trackingWasValid = spawner != null && spawner.CanTrackFloor;
        SetState(ExperienceState.WaitingForHero);
        if (trackedImageManager != null)
        {
            trackedImageManager.trackablesChanged.AddListener(OnTrackedImagesChanged);
            ScanExistingTrackables();
        }
        nextHeroScan = Time.unscaledTime + 0.25f;
    }

    // Stops active routines, removes listeners, and releases the current placement.
    private void OnDisable()
    {
        ++runVersion;
        StopAllCoroutines();
        if (trackedImageManager != null)
            trackedImageManager.trackablesChanged.RemoveListener(OnTrackedImagesChanged);
        ClearHeroListeners();
        StopObservingPedestal();
        if (spawner != null)
            spawner.ReleasePlacement();
    }

    // Updates tracking state and advances hero scanning or floor placement.
    private void Update()
    {
        if (spawner == null)
            return;

        bool trackingValid = spawner.CanTrackFloor;
        if (trackingWasValid != trackingValid)
        {
            trackingWasValid = trackingValid;
            RefreshUi();
        }

        if (state == ExperienceState.WaitingForHero && Time.unscaledTime >= nextHeroScan)
        {
            nextHeroScan = Time.unscaledTime + 0.25f;
            ScanExistingTrackables();
        }
        else if (state == ExperienceState.FindingFloor && Time.unscaledTime >= nextFloorScan)
        {
            nextFloorScan = Time.unscaledTime + floorRetryInterval;
            if (!lockedPaintingRotation.HasValue)
            {
                ScanExistingTrackables();
                lockedPaintingRotation = latestPaintingRotation;
                if (!lockedPaintingRotation.HasValue)
                    return;

                ClearHeroListeners();
                RefreshUi();
            }

            if (spawner.TrySpawnPreview(lockedPaintingRotation.Value))
            {
                observedPedestal = spawner.Pedestal;
                observedPedestal.onPedestalRaised.AddListener(OnPedestalRaised);
                observedPedestal.onPedestalLowered.AddListener(OnPedestalLowered);
                observedPedestal.onItemSwapped.AddListener(OnItemSwapped);
                SetState(ExperienceState.RaisingPedestal);
                observedPedestal.RaisePedestal();
            }
        }
    }

    // Binds any tracked paintings that were already present when this component enabled.
    private void ScanExistingTrackables()
    {
        if (trackedImageManager == null)
            return;

        foreach (ARTrackedImage image in trackedImageManager.trackables)
            BindHero(image);
    }

    // Handles tracked paintings being added, updated, or removed.
    private void OnTrackedImagesChanged(ARTrackablesChangedEventArgs<ARTrackedImage> changes)
    {
        if (state != ExperienceState.WaitingForHero)
            return;

        foreach (var removed in changes.removed)
            RemoveHeroListener(removed.Key);
        foreach (ARTrackedImage added in changes.added)
            BindHero(added);
        foreach (ARTrackedImage updated in changes.updated)
            BindHero(updated);
    }

    // Registers the hero animation and caches the painting's usable rotation.
    private void BindHero(ARTrackedImage image)
    {
        if (image == null || image.referenceImage.name != ReferenceImageName)
            return;

        if (!trackedPaintings.TryGetValue(image.trackableId, out TrackedPainting painting))
        {
            painting = new TrackedPainting { Image = image };
            trackedPaintings.Add(image.trackableId, painting);
        }
        CachePaintingRotation(image, painting);

        if (state != ExperienceState.WaitingForHero || painting.Hero != null)
            return;

        HorizontalsHeroAnimation hero = image.GetComponentInChildren<HorizontalsHeroAnimation>(true);
        if (hero == null || hero.onAnimationFinished == null)
            return;

        painting.Hero = hero;
        painting.Finished = () => OnHeroFinished(image, painting);
        hero.onAnimationFinished.AddListener(painting.Finished);
    }

    // Saves the tracked painting's rotation when its pose is valid.
    private void CachePaintingRotation(ARTrackedImage image, TrackedPainting painting)
    {
        if (image == null || image.trackingState != TrackingState.Tracking)
            return;

        // The tracked image lies in local XZ. Its +Y points out of the printed face.
        Vector3 outward = Vector3.ProjectOnPlane(image.transform.up, Vector3.up);
        if (outward.sqrMagnitude < 0.01f)
            return;

        Quaternion rotation = Quaternion.LookRotation(outward.normalized, Vector3.up);
        painting.Rotation = rotation;
        latestPaintingRotation = rotation;
    }

    // Removes the hero completion listener for a trackable that disappeared.
    private void RemoveHeroListener(TrackableId id)
    {
        if (trackedPaintings.Remove(id, out TrackedPainting painting) && painting.Hero != null)
            painting.Hero.onAnimationFinished?.RemoveListener(painting.Finished);
    }

    // Clears all tracked hero listeners and cached painting data.
    private void ClearHeroListeners()
    {
        foreach (TrackedPainting painting in trackedPaintings.Values)
        {
            if (painting.Hero != null)
                painting.Hero.onAnimationFinished?.RemoveListener(painting.Finished);
        }
        trackedPaintings.Clear();
    }

    // Starts the brightness check after the tracked hero animation finishes.
    private void OnHeroFinished(ARTrackedImage image, TrackedPainting painting)
    {
        if (!isActiveAndEnabled || state != ExperienceState.WaitingForHero)
            return;

        CachePaintingRotation(image, painting);
        lockedPaintingRotation = painting.Rotation;
        // If this hero never had a valid pose, recover from a fresh detection.
        latestPaintingRotation = lockedPaintingRotation;
        SetState(ExperienceState.WaitingForBrightness);
        ClearHeroListeners();
        StartCoroutine(WaitForBrightness());
    }

    // Waits for the background dimmer to clear before starting floor search.
    private IEnumerator WaitForBrightness()
    {
        // The hero calls Restore immediately after invoking this listener.
        yield return null;
        float deadline = Time.unscaledTime + brightnessTimeout;
        while (dimmerRenderer != null && dimmerRenderer.enabled && Time.unscaledTime < deadline)
            yield return null;

        if (dimmerRenderer != null && dimmerRenderer.enabled)
        {
            Debug.LogWarning("[Pedestal placement] Brightness restoration timed out. Retrying the existing dimmer.", this);
            ARBackgroundDimmer dimmer = dimmerRenderer.GetComponent<ARBackgroundDimmer>();
            if (dimmer != null && dimmer.isActiveAndEnabled)
            {
                dimmer.Restore();
                deadline = Time.unscaledTime + brightnessTimeout;
                while (dimmerRenderer != null && dimmerRenderer.enabled && Time.unscaledTime < deadline)
                    yield return null;
            }
        }

        if (dimmerRenderer != null && !dimmerRenderer.enabled)
        {
            BeginFloorSearch();
        }
        else
        {
            Debug.LogWarning("[Pedestal placement] The dimmer did not clear. Placement is paused until the experience is restarted.", this);
            brightnessFailed = true;
            RefreshUi();
        }
    }

    // Begins searching for a suitable floor to place the pedestal on.
    private void BeginFloorSearch()
    {
        ClearHeroListeners();
        nextFloorScan = Time.unscaledTime;
        SetState(ExperienceState.FindingFloor);
        Debug.Log(lockedPaintingRotation.HasValue
            ? "[Pedestal placement] Searching for a tracked floor in front of the camera."
            : $"[Pedestal placement] {ScanPaintingPrompt}", this);
    }

    // Enters pedestal move mode when floor tracking is available.
    public void EnableMoveMode()
    {
        if (!isActiveAndEnabled || state != ExperienceState.AwaitingPlacement
            || spawner == null || !spawner.CanTrackFloor)
            return;

        statusNote = null;
        SetState(ExperienceState.MovingPedestal);
        ExperienceAudio.Play(uiPressAudio);
    }

    // Finishes moving the pedestal and returns to placement confirmation.
    public void FinishMoveMode()
    {
        if (!isActiveAndEnabled || state != ExperienceState.MovingPedestal)
            return;

        SetState(ExperienceState.AwaitingPlacement);
        ExperienceAudio.Play(uiPressAudio);
    }

    // Confirms the current pedestal position and advances to book interaction.
    public async void ConfirmPlacement()
    {
        if (!isActiveAndEnabled || spawner == null || !spawner.CanTrackFloor
            || state != ExperienceState.AwaitingPlacement)
            return;

        int version = runVersion;
        statusNote = null;
        SetState(ExperienceState.ConfirmingPlacement);
        PedestalPlacementSpawner.ConfirmationResult result = await spawner.ConfirmAsync();
        if (this == null || !isActiveAndEnabled || version != runVersion)
            return;

        if (result == PedestalPlacementSpawner.ConfirmationResult.Confirmed)
        {
            SetState(ExperienceState.BookInteraction);
            spawner.Pedestal.PlayPlacementConfirmed();
            onPlacementConfirmed.Invoke();
            if (CanInteractWithBook)
                onBookInteractionReady.Invoke();
            return;
        }

        statusNote = result == PedestalPlacementSpawner.ConfirmationResult.InvalidPosition
            ? "This floor position is no longer tracked. Move the pedestal and try again."
            : "Unable to secure this position. Please try again.";
        SetState(ExperienceState.AwaitingPlacement);
    }

    // Starts the pedestal's transition from the book to the pouch.
    public void CompleteBookInteraction()
    {
        if (!CanInteractWithBook || !IsPlacementConfirmed || observedPedestal == null)
            return;

        completedDescent = false;
        itemSwapped = false;
        SetState(ExperienceState.TransitioningToPouch);
        observedPedestal.TransitionToPouch();
    }

    // Records that the pedestal has reached its lowered position.
    private void OnPedestalLowered()
    {
        if (state == ExperienceState.TransitioningToPouch)
            completedDescent = true;
    }

    // Records that the pedestal's book and pouch items have been swapped.
    private void OnItemSwapped()
    {
        if (state == ExperienceState.TransitioningToPouch && completedDescent)
            itemSwapped = true;
    }

    // Advances the experience when the pedestal finishes raising.
    private void OnPedestalRaised()
    {
        if (state == ExperienceState.RaisingPedestal)
        {
            SetState(ExperienceState.AwaitingPlacement);
        }
        else if (state == ExperienceState.TransitioningToPouch && itemSwapped)
        {
            SetState(ExperienceState.PouchInteraction);
            onPouchInteractionReady.Invoke();
        }
    }

    // Removes event listeners from the pedestal being observed.
    private void StopObservingPedestal()
    {
        if (observedPedestal != null)
        {
            observedPedestal.onPedestalRaised.RemoveListener(OnPedestalRaised);
            observedPedestal.onPedestalLowered.RemoveListener(OnPedestalLowered);
            observedPedestal.onItemSwapped.RemoveListener(OnItemSwapped);
        }
        observedPedestal = null;
    }

    // Changes the experience stage and updates pedestal movement and UI.
    private void SetState(ExperienceState next)
    {
        state = next;
        if (spawner != null)
            spawner.SetMoveMode(next == ExperienceState.MovingPedestal);
        RefreshUi();
    }

    // Updates prompts, buttons, and placement status to match the current state.
    private void RefreshUi()
    {
        bool awaiting = state == ExperienceState.AwaitingPlacement;
        bool moving = state == ExperienceState.MovingPedestal;
        bool confirming = state == ExperienceState.ConfirmingPlacement;
        bool tracking = spawner != null && spawner.CanTrackFloor;
        if (scanFloorPrompt != null)
            scanFloorPrompt.SetActive(state == ExperienceState.FindingFloor || brightnessFailed);
        if (scanPromptText != null)
            scanPromptText.text = brightnessFailed
                ? "Brightness could not be restored. Restart the experience to try again."
                : lockedPaintingRotation.HasValue ? DefaultScanPrompt : ScanPaintingPrompt;
        if (placementPanel != null)
            placementPanel.SetActive(awaiting);
        if (movePedestalButton != null)
            movePedestalButton.interactable = awaiting && tracking;
        if (confirmPositionButton != null)
            confirmPositionButton.interactable = awaiting && tracking;
        if (moveInstructions != null)
            moveInstructions.SetActive(moving);
        if (placementStatus != null)
        {
            string message = confirming ? "Securing pedestal position..."
                : awaiting ? (!tracking ? "Tracking paused. Point your device toward the floor."
                    : statusNote ?? string.Empty)
                : string.Empty;
            placementStatus.text = message;
            GameObject statusPanel = placementStatusPanel != null ? placementStatusPanel : placementStatus.gameObject;
            statusPanel.SetActive(message.Length != 0);
        }
    }

#if UNITY_EDITOR
    [ContextMenu("Test/Request Pedestal Spawn (Skip Hero)")]
    // Starts floor search in the Editor without waiting for the hero animation.
    internal void TestSpawn()
    {
        if (!Application.isPlaying || !isActiveAndEnabled || state != ExperienceState.WaitingForHero)
            return;

        ScanExistingTrackables();
        lockedPaintingRotation = latestPaintingRotation;
        BeginFloorSearch();
    }

    [ContextMenu("Test/Enable Move Mode")]
    // Invokes move mode from the Editor context menu.
    private void TestMove() => EnableMoveMode();

    [ContextMenu("Test/Confirm Placement")]
    // Confirms placement from the Editor context menu.
    private void TestConfirm() => ConfirmPlacement();

    [ContextMenu("Test/Complete Book Interaction (Transition To Pouch)")]
    // Completes book interaction from the Editor context menu.
    private void TestCompleteBook() => CompleteBookInteraction();
#endif
}
