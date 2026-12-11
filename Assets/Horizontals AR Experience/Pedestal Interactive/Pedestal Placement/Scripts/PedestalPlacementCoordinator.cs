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
    //information saved about each tracked painting
    private sealed class TrackedPainting
    {
        public ARTrackedImage Image;
        public Quaternion? Rotation;
        public HorizontalsHeroAnimation Hero;
        public UnityAction Finished;
    }

    //the stages of the experience, in order
    public enum ExperienceState
    {
        WaitingForHero,
        WaitingForBrightness,
        FindingFloor,
        RaisingPedestal,
        AwaitingPlacement,
        MovingPedestal,
        ConfirmingPlacement,
        BookInteraction,
        TransitioningToPouch,
        PouchInteraction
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
    [SerializeField] private UnityEvent onPlacementConfirmed = new UnityEvent();
    [SerializeField] private UnityEvent onBookInteractionReady = new UnityEvent();
    [SerializeField] private UnityEvent onPouchInteractionReady = new UnityEvent();

    private const string ReferenceImageName = "Horizontals";
    private const string DefaultScanPrompt = "Slowly point your device towards the floor.";
    private const string ScanPaintingPrompt = "Point your device at the Horizontals painting to align the pedestal.";
    private readonly Dictionary<TrackableId, TrackedPainting> trackedPaintings = new Dictionary<TrackableId, TrackedPainting>();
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

    //the current stage of the experience
    public ExperienceState State
    {
        get { return state; }
    }

    //true when the player can use the book
    public bool CanInteractWithBook
    {
        get { return isActiveAndEnabled && state == ExperienceState.BookInteraction; }
    }

    //true when the player can use the pouch
    public bool CanInteractWithPouch
    {
        get { return isActiveAndEnabled && state == ExperienceState.PouchInteraction; }
    }

    //true once the pedestal position has been confirmed
    public bool IsPlacementConfirmed
    {
        get { return spawner != null && spawner.IsConfirmed; }
    }

    //the spawned pedestal, or null if there isn't one
    public GameObject SpawnedPedestal
    {
        get
        {
            if (spawner != null && spawner.Pedestal != null)
            {
                return spawner.Pedestal.gameObject;
            }
            return null;
        }
    }

    //event that runs when the placement is confirmed
    public UnityEvent OnPlacementConfirmed
    {
        get { return onPlacementConfirmed; }
    }

    //event that runs when the book can be used
    public UnityEvent OnBookInteractionReady
    {
        get { return onBookInteractionReady; }
    }

    //event that runs when the pouch can be used
    public UnityEvent OnPouchInteractionReady
    {
        get { return onPouchInteractionReady; }
    }

    //the sound for UI button presses
    public AudioSource UiPressAudio
    {
        get { return uiPressAudio; }
    }

    //find the closest tracked hero that the ray is aiming at
    public HorizontalsHeroAnimation FindAimedHero(Ray ray, float distance, out bool hasPainting)
    {
        hasPainting = false;
        HorizontalsHeroAnimation nearest = null;
        foreach (TrackedPainting painting in trackedPaintings.Values)
        {
            //skip paintings that aren't being tracked or can't be aimed at
            if (painting.Image == null || painting.Image.trackingState != TrackingState.Tracking
                || painting.Hero == null || !painting.Hero.CanAim)
            {
                continue;
            }

            hasPainting = true;
            if (painting.Hero.TryAim(ray, distance, out RaycastHit hit))
            {
                nearest = painting.Hero;
                //only accept closer hits from now on
                distance = hit.distance;
            }
        }
        return nearest;
    }

    //reset the experience and start looking for the painting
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

    //stop everything, remove listeners and release the pedestal
    private void OnDisable()
    {
        //any placement still waiting to finish will see this and stop
        runVersion++;
        StopAllCoroutines();
        if (trackedImageManager != null)
        {
            trackedImageManager.trackablesChanged.RemoveListener(OnTrackedImagesChanged);
        }
        ClearHeroListeners();
        StopObservingPedestal();
        if (spawner != null)
        {
            spawner.ReleasePlacement();
        }
    }

    //check tracking, scan for the painting, or try to place the pedestal on the floor
    private void Update()
    {
        if (spawner == null)
        {
            return;
        }

        //refresh the UI when floor tracking is gained or lost
        bool trackingValid = spawner.CanTrackFloor;
        if (trackingWasValid != trackingValid)
        {
            trackingWasValid = trackingValid;
            RefreshUi();
        }

        if (state == ExperienceState.WaitingForHero && Time.unscaledTime >= nextHeroScan)
        {
            //look for the painting every 0.25 seconds
            nextHeroScan = Time.unscaledTime + 0.25f;
            ScanExistingTrackables();
        }
        else if (state == ExperienceState.FindingFloor && Time.unscaledTime >= nextFloorScan)
        {
            nextFloorScan = Time.unscaledTime + floorRetryInterval;

            //we need the painting's rotation before placing the pedestal
            if (!lockedPaintingRotation.HasValue)
            {
                ScanExistingTrackables();
                lockedPaintingRotation = latestPaintingRotation;
                if (!lockedPaintingRotation.HasValue)
                {
                    return;
                }

                ClearHeroListeners();
                RefreshUi();
            }

            //try to spawn the pedestal and raise it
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

    //connect any paintings that were already being tracked
    private void ScanExistingTrackables()
    {
        if (trackedImageManager == null)
        {
            return;
        }

        foreach (ARTrackedImage image in trackedImageManager.trackables)
        {
            BindHero(image);
        }
    }

    //handle tracked paintings being added, updated or removed
    private void OnTrackedImagesChanged(ARTrackablesChangedEventArgs<ARTrackedImage> changes)
    {
        if (state != ExperienceState.WaitingForHero)
        {
            return;
        }

        foreach (KeyValuePair<TrackableId, ARTrackedImage> removed in changes.removed)
        {
            RemoveHeroListener(removed.Key);
        }
        foreach (ARTrackedImage added in changes.added)
        {
            BindHero(added);
        }
        foreach (ARTrackedImage updated in changes.updated)
        {
            BindHero(updated);
        }
    }

    //save the painting and listen for its hero animation finishing
    private void BindHero(ARTrackedImage image)
    {
        //only the Horizontals painting counts
        if (image == null || image.referenceImage.name != ReferenceImageName)
        {
            return;
        }

        //add the painting if we haven't seen it before
        if (!trackedPaintings.TryGetValue(image.trackableId, out TrackedPainting painting))
        {
            painting = new TrackedPainting();
            painting.Image = image;
            trackedPaintings.Add(image.trackableId, painting);
        }
        CachePaintingRotation(image, painting);

        if (state != ExperienceState.WaitingForHero || painting.Hero != null)
        {
            return;
        }

        HorizontalsHeroAnimation hero = image.GetComponentInChildren<HorizontalsHeroAnimation>(true);
        if (hero == null || hero.onAnimationFinished == null)
        {
            return;
        }

        painting.Hero = hero;
        painting.Finished = () => OnHeroFinished(image, painting);
        hero.onAnimationFinished.AddListener(painting.Finished);
    }

    //save which way the painting is facing, if its position is valid
    private void CachePaintingRotation(ARTrackedImage image, TrackedPainting painting)
    {
        if (image == null || image.trackingState != TrackingState.Tracking)
        {
            return;
        }

        // The tracked image lies in local XZ. Its +Y points out of the printed face.
        Vector3 outward = Vector3.ProjectOnPlane(image.transform.up, Vector3.up);
        if (outward.sqrMagnitude < 0.01f)
        {
            return;
        }

        Quaternion rotation = Quaternion.LookRotation(outward.normalized, Vector3.up);
        painting.Rotation = rotation;
        latestPaintingRotation = rotation;
    }

    //stop listening to a painting that is no longer tracked
    private void RemoveHeroListener(TrackableId id)
    {
        if (trackedPaintings.Remove(id, out TrackedPainting painting) && painting.Hero != null)
        {
            if (painting.Hero.onAnimationFinished != null)
            {
                painting.Hero.onAnimationFinished.RemoveListener(painting.Finished);
            }
        }
    }

    //stop listening to every painting and forget them
    private void ClearHeroListeners()
    {
        foreach (TrackedPainting painting in trackedPaintings.Values)
        {
            if (painting.Hero != null && painting.Hero.onAnimationFinished != null)
            {
                painting.Hero.onAnimationFinished.RemoveListener(painting.Finished);
            }
        }
        trackedPaintings.Clear();
    }

    //the hero animation finished, so wait for the brightness to come back
    private void OnHeroFinished(ARTrackedImage image, TrackedPainting painting)
    {
        if (!isActiveAndEnabled || state != ExperienceState.WaitingForHero)
        {
            return;
        }

        CachePaintingRotation(image, painting);
        lockedPaintingRotation = painting.Rotation;
        // If this hero never had a valid pose, recover from a fresh detection.
        latestPaintingRotation = lockedPaintingRotation;
        SetState(ExperienceState.WaitingForBrightness);
        ClearHeroListeners();
        StartCoroutine(WaitForBrightness());
    }

    //wait for the background dimmer to turn off before looking for the floor
    private IEnumerator WaitForBrightness()
    {
        // The hero calls Restore immediately after invoking this listener.
        yield return null;
        float deadline = Time.unscaledTime + brightnessTimeout;
        while (dimmerRenderer != null && dimmerRenderer.enabled && Time.unscaledTime < deadline)
        {
            yield return null;
        }

        //timed out, so ask the dimmer to restore once more and wait again
        if (dimmerRenderer != null && dimmerRenderer.enabled)
        {
            Debug.LogWarning("[Pedestal placement] Brightness restoration timed out. Retrying the existing dimmer.", this);
            ARBackgroundDimmer dimmer = dimmerRenderer.GetComponent<ARBackgroundDimmer>();
            if (dimmer != null && dimmer.isActiveAndEnabled)
            {
                dimmer.Restore();
                deadline = Time.unscaledTime + brightnessTimeout;
                while (dimmerRenderer != null && dimmerRenderer.enabled && Time.unscaledTime < deadline)
                {
                    yield return null;
                }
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

    //start looking for a floor to place the pedestal on
    private void BeginFloorSearch()
    {
        ClearHeroListeners();
        nextFloorScan = Time.unscaledTime;
        SetState(ExperienceState.FindingFloor);

        if (lockedPaintingRotation.HasValue)
        {
            Debug.Log("[Pedestal placement] Searching for a tracked floor in front of the camera.", this);
        }
        else
        {
            Debug.Log($"[Pedestal placement] {ScanPaintingPrompt}", this);
        }
    }

    //let the player move the pedestal, if the floor is being tracked
    public void EnableMoveMode()
    {
        if (!isActiveAndEnabled || state != ExperienceState.AwaitingPlacement
            || spawner == null || !spawner.CanTrackFloor)
        {
            return;
        }

        statusNote = null;
        SetState(ExperienceState.MovingPedestal);
        ExperienceAudio.Play(uiPressAudio);
    }

    //stop moving the pedestal and go back to the confirm screen
    public void FinishMoveMode()
    {
        if (!isActiveAndEnabled || state != ExperienceState.MovingPedestal)
        {
            return;
        }

        SetState(ExperienceState.AwaitingPlacement);
        ExperienceAudio.Play(uiPressAudio);
    }

    //confirm the pedestal position and move on to the book
    public async void ConfirmPlacement()
    {
        if (!isActiveAndEnabled || spawner == null || !spawner.CanTrackFloor
            || state != ExperienceState.AwaitingPlacement)
        {
            return;
        }

        //remember which run this is, in case the experience restarts while waiting
        int version = runVersion;
        statusNote = null;
        SetState(ExperienceState.ConfirmingPlacement);
        PedestalPlacementSpawner.ConfirmationResult result = await spawner.ConfirmAsync();
        if (this == null || !isActiveAndEnabled || version != runVersion)
        {
            return;
        }

        if (result == PedestalPlacementSpawner.ConfirmationResult.Confirmed)
        {
            SetState(ExperienceState.BookInteraction);
            spawner.Pedestal.PlayPlacementConfirmed();
            onPlacementConfirmed.Invoke();
            if (CanInteractWithBook)
            {
                onBookInteractionReady.Invoke();
            }
            return;
        }

        //confirming failed, so tell the player why
        if (result == PedestalPlacementSpawner.ConfirmationResult.InvalidPosition)
        {
            statusNote = "This floor position is no longer tracked. Move the pedestal and try again.";
        }
        else
        {
            statusNote = "Unable to secure this position. Please try again.";
        }
        SetState(ExperienceState.AwaitingPlacement);
    }

    //start swapping the book on the pedestal for the pouch
    public void CompleteBookInteraction()
    {
        if (!CanInteractWithBook || !IsPlacementConfirmed || observedPedestal == null)
        {
            return;
        }

        completedDescent = false;
        itemSwapped = false;
        SetState(ExperienceState.TransitioningToPouch);
        observedPedestal.TransitionToPouch();
    }

    //remember that the pedestal has gone down
    private void OnPedestalLowered()
    {
        if (state == ExperienceState.TransitioningToPouch)
        {
            completedDescent = true;
        }
    }

    //remember that the book and pouch have been swapped
    private void OnItemSwapped()
    {
        if (state == ExperienceState.TransitioningToPouch && completedDescent)
        {
            itemSwapped = true;
        }
    }

    //move on when the pedestal finishes rising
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

    //stop listening to the pedestal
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

    //change the stage and update the pedestal and UI
    private void SetState(ExperienceState next)
    {
        state = next;
        if (spawner != null)
        {
            spawner.SetMoveMode(next == ExperienceState.MovingPedestal);
        }
        RefreshUi();
    }

    //update the prompts, buttons and status text for the current stage
    private void RefreshUi()
    {
        bool awaiting = state == ExperienceState.AwaitingPlacement;
        bool moving = state == ExperienceState.MovingPedestal;
        bool confirming = state == ExperienceState.ConfirmingPlacement;
        bool tracking = spawner != null && spawner.CanTrackFloor;

        if (scanFloorPrompt != null)
        {
            scanFloorPrompt.SetActive(state == ExperienceState.FindingFloor || brightnessFailed);
        }

        if (scanPromptText != null)
        {
            if (brightnessFailed)
            {
                scanPromptText.text = "Brightness could not be restored. Restart the experience to try again.";
            }
            else if (lockedPaintingRotation.HasValue)
            {
                scanPromptText.text = DefaultScanPrompt;
            }
            else
            {
                scanPromptText.text = ScanPaintingPrompt;
            }
        }

        if (placementPanel != null)
        {
            placementPanel.SetActive(awaiting);
        }
        if (movePedestalButton != null)
        {
            movePedestalButton.interactable = awaiting && tracking;
        }
        if (confirmPositionButton != null)
        {
            confirmPositionButton.interactable = awaiting && tracking;
        }
        if (moveInstructions != null)
        {
            moveInstructions.SetActive(moving);
        }

        if (placementStatus != null)
        {
            //choose the status message
            string message = string.Empty;
            if (confirming)
            {
                message = "Securing pedestal position...";
            }
            else if (awaiting)
            {
                if (!tracking)
                {
                    message = "Tracking paused. Point your device toward the floor.";
                }
                else if (statusNote != null)
                {
                    message = statusNote;
                }
            }
            placementStatus.text = message;

            //show the status panel only when there is a message
            GameObject statusPanel = placementStatus.gameObject;
            if (placementStatusPanel != null)
            {
                statusPanel = placementStatusPanel;
            }
            statusPanel.SetActive(message.Length != 0);
        }
    }

#if UNITY_EDITOR
    [ContextMenu("Test/Request Pedestal Spawn (Skip Hero)")]
    //editor test: start looking for the floor without waiting for the hero animation
    internal void TestSpawn()
    {
        if (!Application.isPlaying || !isActiveAndEnabled || state != ExperienceState.WaitingForHero)
        {
            return;
        }

        ScanExistingTrackables();
        lockedPaintingRotation = latestPaintingRotation;
        BeginFloorSearch();
    }

    [ContextMenu("Test/Enable Move Mode")]
    //editor test: turn on move mode
    private void TestMove()
    {
        EnableMoveMode();
    }

    [ContextMenu("Test/Confirm Placement")]
    //editor test: confirm the placement
    private void TestConfirm()
    {
        ConfirmPlacement();
    }

    [ContextMenu("Test/Complete Book Interaction (Transition To Pouch)")]
    //editor test: finish the book and move to the pouch
    private void TestCompleteBook()
    {
        CompleteBookInteraction();
    }
#endif
}
