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

    public UnityEvent OnPouchInteractionCompleted => onPouchInteractionCompleted;
    public Color BigColor => pouches == null ? Color.white : pouches.Big.CurrentColor;
    public Color MediumColor => pouches == null ? Color.white : pouches.Medium.CurrentColor;
    public Color SmallColor => pouches == null ? Color.white : pouches.Small.CurrentColor;
    public bool IsComplete { get; private set; }

    public bool CanAim => isActiveAndEnabled && ready && !IsComplete && coordinator != null
        && coordinator.CanInteractWithPouch && pouches != null && pouches.gameObject.activeInHierarchy;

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

    private void OnDestroy()
    {
        if (coordinator == null)
            return;
        coordinator.OnBookInteractionReady.RemoveListener(AttachBeforeSwap);
        coordinator.OnPouchInteractionReady.RemoveListener(BeginColoring);
    }

    private void AttachBeforeSwap()
    {
        if (!attached && coordinator.CanInteractWithBook && coordinator.IsPlacementConfirmed)
            attached = pouches.AttachToPedestal(coordinator.SpawnedPedestal);
    }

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

    public void BeginTransfer(Ray ray)
    {
        if (!CanAim || heldColor.HasValue || !sampler.TrySample(ray, out Color colour))
            return;

        heldColor = colour;
        ui.SetFeedback(string.Empty);
        ui.SetConfirmEnabled(false);
        ExperienceAudio.Play(colourPickedSound);
    }

    public void ReleaseTransfer(Ray ray, float maxDistance)
    {
        if (CanAim && heldColor.HasValue)
            EndTransfer(FindTarget(ray, maxDistance));
    }

    public void CancelTransfer()
    {
        if (heldColor.HasValue)
            EndTransfer(null);
    }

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

    public void ResetPouches()
    {
        if (!CanAim)
            return;
        foreach (PouchColorTarget target in targets)
            target.ResetColor();
        EndTransfer(null);
        ExperienceAudio.Play(coordinator.UiPressAudio);
    }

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

    private bool AllCustomized() => pouches.Big.IsCustomized && pouches.Medium.IsCustomized && pouches.Small.IsCustomized;

    private void RefreshSwatches()
    {
        for (int index = 0; index < targets.Length; index++)
            ui.SetSwatch(index, targets[index]);
        ui.SetConfirmEnabled(AllCustomized() && !heldColor.HasValue);
    }
}
