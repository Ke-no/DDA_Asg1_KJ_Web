// Runs the pouch colouring interaction and keeps the UI, targets, and pedestal in sync.

using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.ARFoundation;

[DisallowMultipleComponent]
public sealed class PouchColoringController : MonoBehaviour
{
    [SerializeField] private PaintingColorSampler sampler;
    [SerializeField] private PouchColoringUI ui;
    [SerializeField] private UnityEvent onPouchInteractionCompleted = new UnityEvent();

    [Header("Audio")]
    [SerializeField] private AudioSource colourPickedSound;
    [SerializeField] private AudioSource colourPlacedSound;

    private PedestalPlacementCoordinator coordinator;
    private PouchPedestalLink pouches;
    private PouchColorTarget[] targets;
    private Color? heldColor;
    private bool attached;
    private bool ready;

    // Gives other scripts access to the completed-pouch event.
    public UnityEvent OnPouchInteractionCompleted => onPouchInteractionCompleted;
    // Reports the big pouch target's current colour.
    public Color BigColor => pouches == null ? Color.white : pouches.Big.CurrentColor;
    // Reports the medium pouch target's current colour.
    public Color MediumColor => pouches == null ? Color.white : pouches.Medium.CurrentColor;
    // Reports the small pouch target's current colour.
    public Color SmallColor => pouches == null ? Color.white : pouches.Small.CurrentColor;
    // Shows whether the player has finished colouring the pouch.
    public bool IsComplete { get; private set; }

    // Checks whether the controller is ready to receive aim input.
    public bool CanAim => isActiveAndEnabled && ready && !IsComplete && coordinator != null
        && coordinator.CanInteractWithPouch && pouches != null && pouches.gameObject.activeInHierarchy;

    // Connects the controller to the scene and listens for pedestal state changes.
    public bool Initialize(PouchPedestalLink assembly, PedestalPlacementCoordinator placement,
        ARTrackedImageManager imageManager)
    {
        if (coordinator != null)
            return false;
        if (assembly == null || placement == null
            || sampler == null || ui == null || !ui.IsConfigured || !sampler.Initialize(imageManager))
        {
            Debug.LogError("Pouch colouring UI or its readable painting texture is missing a prefab reference.", this);
            return false;
        }

        pouches = assembly;
        coordinator = placement;
        targets = new[] { pouches.Big, pouches.Medium, pouches.Small };
        ui.SetVisible(false);
        coordinator.OnBookInteractionReady.AddListener(AttachBeforeSwap);
        coordinator.OnPouchInteractionReady.AddListener(BeginColoring);
        return true;
    }

    // Unregisters pedestal listeners when the controller gets destroyed.
    private void OnDestroy()
    {
        if (coordinator == null)
            return;
        coordinator.OnBookInteractionReady.RemoveListener(AttachBeforeSwap);
        coordinator.OnPouchInteractionReady.RemoveListener(BeginColoring);
    }

    // Places the pouch assembly into the pedestal slot before the pedestal swaps items.
    private void AttachBeforeSwap()
    {
        if (!attached && coordinator.CanInteractWithBook && coordinator.IsPlacementConfirmed)
            attached = pouches.AttachToPedestal(coordinator.SpawnedPedestal);
    }

    // Starts the colouring interaction once the pouch is fully raised.
    private void BeginColoring()
    {
        if (ready || IsComplete)
            return;
        if (!attached || !pouches.gameObject.activeInHierarchy)
        {
            Debug.LogError("The pedestal finished rising without the pouch assembly in its slot.", this);
            return;
        }

        Physics.SyncTransforms();
        ready = true;
        ui.SetVisible(true);
        ui.SetInstruction("Aim at a colour in the painting.");
        RefreshSwatches();
    }

    // Updates the aim preview and reticle guidance for sampling or placing colour.
    public void ShowAim(Ray ray, float maxDistance, out Color? colour, out bool validTarget)
    {
        if (heldColor.HasValue)
        {
            colour = heldColor;
            validTarget = FindTarget(ray, maxDistance) != null;
            ui.SetInstruction(validTarget ? "Release to apply colour." : "Aim at a pouch and release.");
            return;
        }

        bool canSample = sampler.TrySample(ray, out Color preview);
        colour = canSample ? preview : null;
        validTarget = false;
        ui.SetInstruction(canSample ? "Press and hold to collect."
            : AllCustomized() ? "Happy with your design?" : "Aim at a colour in the painting.");
    }

    // Starts carrying a sampled colour when the player presses and holds.
    public void BeginTransfer(Ray ray)
    {
        if (!CanAim || heldColor.HasValue || !sampler.TrySample(ray, out Color colour))
            return;

        heldColor = colour;
        ui.SetFeedback(string.Empty);
        ui.SetConfirmEnabled(false);
        ExperienceAudio.Play(colourPickedSound);
    }

    // Finishes carrying a colour when the player releases their pointer.
    public void ReleaseTransfer(Ray ray, float maxDistance)
    {
        if (CanAim && heldColor.HasValue)
            EndTransfer(FindTarget(ray, maxDistance));
    }

    // Cancels a colour transfer if the input is interrupted.
    public void CancelTransfer()
    {
        if (heldColor.HasValue)
            EndTransfer(null);
    }

    // Applies or discards the carried colour and refreshes the UI.
    private void EndTransfer(PouchColorTarget target)
    {
        if (target != null)
        {
            target.ApplyColor(heldColor.Value);
            ExperienceAudio.Play(colourPlacedSound);
        }

        heldColor = null;
        ui.SetInstruction(AllCustomized() ? "Happy with your design?" : "Aim at a colour in the painting.");
        ui.SetFeedback(target != null ? "Colour applied!" : string.Empty);
        RefreshSwatches();
    }

    // Finds the closest pouch target hit by the supplied ray.
    private PouchColorTarget FindTarget(Ray ray, float distance)
    {
        PouchColorTarget closest = null;
        foreach (PouchColorTarget target in targets)
        {
            if (target.Raycast(ray, distance, out RaycastHit hit))
            {
                closest = target;
                distance = hit.distance;
            }
        }
        return closest;
    }

    // Resets every pouch target back to its default colour.
    public void ResetPouches()
    {
        if (!CanAim)
            return;
        foreach (PouchColorTarget target in targets)
            target.ResetColor();
        EndTransfer(null);
        ExperienceAudio.Play(coordinator.UiPressAudio);
    }

    // Confirms the finished design and starts the completion animation.
    public void ConfirmPouches()
    {
        if (!CanAim || heldColor.HasValue || !AllCustomized())
            return;
        IsComplete = true;
        ui.SetConfirmEnabled(false);
        ui.SetVisible(false);
        ExperienceAudio.Play(coordinator.UiPressAudio);
        pouches.BeginCompletion();
        OnPouchInteractionCompleted.Invoke();
    }

    // Checks whether all three pouch targets have been customised.
    private bool AllCustomized() => pouches.Big.IsCustomized && pouches.Medium.IsCustomized && pouches.Small.IsCustomized;

    // Updates the swatches and confirm button after changes.
    private void RefreshSwatches()
    {
        for (int index = 0; index < targets.Length; index++)
            ui.SetSwatch(index, targets[index]);
        ui.SetConfirmEnabled(AllCustomized() && !heldColor.HasValue);
    }
}
