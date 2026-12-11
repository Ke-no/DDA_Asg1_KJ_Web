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
    private Color? heldColor; //the colour being carried, or null if none
    private bool attached;
    private bool ready;

    //event that runs when the player confirms their pouch design
    public UnityEvent OnPouchInteractionCompleted
    {
        get { return onPouchInteractionCompleted; }
    }

    //the big pouch's current colour
    public Color BigColor
    {
        get
        {
            if (pouches == null)
            {
                return Color.white;
            }
            return pouches.Big.CurrentColor;
        }
    }

    //the medium pouch's current colour
    public Color MediumColor
    {
        get
        {
            if (pouches == null)
            {
                return Color.white;
            }
            return pouches.Medium.CurrentColor;
        }
    }

    //the small pouch's current colour
    public Color SmallColor
    {
        get
        {
            if (pouches == null)
            {
                return Color.white;
            }
            return pouches.Small.CurrentColor;
        }
    }

    //true once the player has confirmed their pouch design
    public bool IsComplete { get; private set; }

    //true when the player is allowed to aim at the painting and pouches
    public bool CanAim
    {
        get
        {
            return isActiveAndEnabled && ready && !IsComplete && coordinator != null
                && coordinator.CanInteractWithPouch && pouches != null && pouches.gameObject.activeInHierarchy;
        }
    }

    //connect the controller to the scene and listen for pedestal changes
    public bool Initialize(PouchPedestalLink assembly, PedestalPlacementCoordinator placement,
        ARTrackedImageManager imageManager)
    {
        //already set up
        if (coordinator != null)
        {
            return false;
        }

        //stop if anything needed is missing
        if (assembly == null || placement == null
            || sampler == null || ui == null || !ui.IsConfigured || !sampler.Initialize(imageManager))
        {
            Debug.LogError("Pouch colouring UI or its readable painting texture is missing a prefab reference.", this);
            return false;
        }

        pouches = assembly;
        coordinator = placement;
        targets = new PouchColorTarget[] { pouches.Big, pouches.Medium, pouches.Small };
        ui.SetVisible(false);
        coordinator.OnBookInteractionReady.AddListener(AttachBeforeSwap);
        coordinator.OnPouchInteractionReady.AddListener(BeginColoring);
        return true;
    }

    //stop listening to the pedestal when this is destroyed
    private void OnDestroy()
    {
        if (coordinator == null)
        {
            return;
        }
        coordinator.OnBookInteractionReady.RemoveListener(AttachBeforeSwap);
        coordinator.OnPouchInteractionReady.RemoveListener(BeginColoring);
    }

    //put the pouch into the pedestal slot before the pedestal swaps items
    private void AttachBeforeSwap()
    {
        if (!attached && coordinator.CanInteractWithBook && coordinator.IsPlacementConfirmed)
        {
            attached = pouches.AttachToPedestal(coordinator.SpawnedPedestal);
        }
    }

    //start the colouring once the pouch has fully risen
    private void BeginColoring()
    {
        if (ready || IsComplete)
        {
            return;
        }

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

    //update the aim preview and instructions for picking or placing a colour
    public void ShowAim(Ray ray, float maxDistance, out Color? colour, out bool validTarget)
    {
        //the player is carrying a colour, so they need to aim at a pouch
        if (heldColor.HasValue)
        {
            colour = heldColor;
            validTarget = FindTarget(ray, maxDistance) != null;

            if (validTarget)
            {
                ui.SetInstruction("Release to apply colour.");
            }
            else
            {
                ui.SetInstruction("Aim at a pouch and release.");
            }
            return;
        }

        //the player isn't carrying a colour, so check if they are aiming at the painting
        bool canSample = sampler.TrySample(ray, out Color preview);
        if (canSample)
        {
            colour = preview;
        }
        else
        {
            colour = null;
        }
        validTarget = false;

        if (canSample)
        {
            ui.SetInstruction("Press and hold to collect.");
        }
        else if (AllCustomized())
        {
            ui.SetInstruction("Happy with your design?");
        }
        else
        {
            ui.SetInstruction("Aim at a colour in the painting.");
        }
    }

    //start carrying a colour when the player presses and holds on the painting
    public void BeginTransfer(Ray ray)
    {
        if (!CanAim || heldColor.HasValue || !sampler.TrySample(ray, out Color colour))
        {
            return;
        }

        heldColor = colour;
        ui.SetFeedback(string.Empty);
        ui.SetConfirmEnabled(false);
        ExperienceAudio.Play(colourPickedSound);
    }

    //drop the carried colour when the player lets go
    public void ReleaseTransfer(Ray ray, float maxDistance)
    {
        if (CanAim && heldColor.HasValue)
        {
            EndTransfer(FindTarget(ray, maxDistance));
        }
    }

    //cancel carrying a colour if the input is interrupted
    public void CancelTransfer()
    {
        if (heldColor.HasValue)
        {
            EndTransfer(null);
        }
    }

    //apply the carried colour to the target (or throw it away) and update the UI
    private void EndTransfer(PouchColorTarget target)
    {
        if (target != null)
        {
            target.ApplyColor(heldColor.Value);
            ExperienceAudio.Play(colourPlacedSound);
        }

        heldColor = null;

        if (AllCustomized())
        {
            ui.SetInstruction("Happy with your design?");
        }
        else
        {
            ui.SetInstruction("Aim at a colour in the painting.");
        }

        if (target != null)
        {
            ui.SetFeedback("Colour applied!");
        }
        else
        {
            ui.SetFeedback(string.Empty);
        }

        RefreshSwatches();
    }

    //find the closest pouch that the ray hits
    private PouchColorTarget FindTarget(Ray ray, float distance)
    {
        PouchColorTarget closest = null;
        foreach (PouchColorTarget target in targets)
        {
            if (target.Raycast(ray, distance, out RaycastHit hit))
            {
                closest = target;
                //only accept closer hits from now on
                distance = hit.distance;
            }
        }
        return closest;
    }

    //reset every pouch back to white
    public void ResetPouches()
    {
        if (!CanAim)
        {
            return;
        }

        foreach (PouchColorTarget target in targets)
        {
            target.ResetColor();
        }
        EndTransfer(null);
        ExperienceAudio.Play(coordinator.UiPressAudio);
    }

    //confirm the finished design and start the completion animation
    public void ConfirmPouches()
    {
        if (!CanAim || heldColor.HasValue || !AllCustomized())
        {
            return;
        }

        IsComplete = true;
        ui.SetConfirmEnabled(false);
        ui.SetVisible(false);
        ExperienceAudio.Play(coordinator.UiPressAudio);
        pouches.BeginCompletion();
        OnPouchInteractionCompleted.Invoke();
    }

    //true when all three pouches have been coloured
    private bool AllCustomized()
    {
        return pouches.Big.IsCustomized && pouches.Medium.IsCustomized && pouches.Small.IsCustomized;
    }

    //update the swatches and the confirm button
    private void RefreshSwatches()
    {
        for (int index = 0; index < targets.Length; index++)
        {
            ui.SetSwatch(index, targets[index]);
        }
        ui.SetConfirmEnabled(AllCustomized() && !heldColor.HasValue);
    }
}
