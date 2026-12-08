using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

[DisallowMultipleComponent]
public sealed class PouchColoringController : MonoBehaviour
{
    [SerializeField] private PaintingColorSampler sampler;
    [SerializeField] private PouchColoringUI ui;
    [SerializeField] private UnityEvent onPouchInteractionCompleted = new UnityEvent();

    private readonly List<RaycastResult> uiHits = new();
    private PedestalPlacementCoordinator coordinator;
    private PouchPedestalLink pouches;
    private PouchColorTarget[] targets;
    private Camera arCamera;
    private PointerEventData pointerEvent;
    private TouchControl heldTouch;
    private int heldTouchId;
    private Color? heldColor;
    private bool attached;
    private bool ready;
    private bool waitForRelease;
    private bool hasFocus = true;

    public UnityEvent OnPouchInteractionCompleted => onPouchInteractionCompleted;
    public Color BigColor => pouches == null ? Color.white : pouches.Big.CurrentColor;
    public Color MediumColor => pouches == null ? Color.white : pouches.Medium.CurrentColor;
    public Color SmallColor => pouches == null ? Color.white : pouches.Small.CurrentColor;
    public bool IsComplete { get; private set; }

    private bool CanUsePouches => ready && !IsComplete && coordinator != null
        && coordinator.CanInteractWithPouch && pouches != null && pouches.gameObject.activeInHierarchy;

    public bool Initialize(PouchPedestalLink assembly, PedestalPlacementCoordinator placement,
        ARTrackedImageManager imageManager, Camera camera)
    {
        if (coordinator != null)
            return false;
        if (assembly == null || placement == null || camera == null
            || sampler == null || ui == null || !ui.IsConfigured || !sampler.Initialize(imageManager))
        {
            Debug.LogError("Pouch colouring UI or its readable painting texture is missing a prefab reference.", this);
            return false;
        }

        pouches = assembly;
        coordinator = placement;
        arCamera = camera;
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
        if (!attached)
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
        waitForRelease = true;
        ui.SetVisible(true);
        ui.ShowAim("Aim at a colour in the painting.", null, false);
        RefreshSwatches();
    }

    private void LateUpdate()
    {
        if (!CanUsePouches || !hasFocus)
            return;

        ui.AlignReticle(arCamera.pixelRect.center);
        Ray ray = arCamera.ViewportPointToRay(new Vector3(.5f, .5f, 0f));
        if (heldColor.HasValue)
        {
            UpdateHeldColor(ray);
            return;
        }

        bool validColor = sampler.TrySample(ray, out Color preview);
        string instruction = validColor ? "Press and hold to collect."
            : AllCustomized() ? "Happy with your design?" : "Aim at a colour in the painting.";
        ui.ShowAim(instruction, validColor ? preview : null, false);

        if (waitForRelease)
        {
            waitForRelease = IsPointerPressed();
            return;
        }
        if (!validColor)
            return;

        if (Touchscreen.current is { } screen)
        {
            foreach (TouchControl touch in screen.touches)
            {
                if (!touch.press.wasPressedThisFrame || !touch.press.isPressed)
                    continue;
                if (!IsOverButton(touch.position.ReadValue()))
                {
                    heldTouch = touch;
                    heldTouchId = touch.touchId.ReadValue();
                    Collect(preview, ray);
                }
                return;
            }
        }

#if UNITY_EDITOR
        if (Mouse.current is { } mouse && mouse.leftButton.wasPressedThisFrame
            && mouse.leftButton.isPressed && !IsOverButton(mouse.position.ReadValue()))
            Collect(preview, ray);
#endif
    }

    private void Collect(Color color, Ray ray)
    {
        heldColor = color;
        ui.SetFeedback(string.Empty);
        ui.SetConfirmEnabled(false);
        ShowHeldColor(FindTarget(ray));
    }

    private void UpdateHeldColor(Ray ray)
    {
        if (heldTouch != null)
        {
            if (!heldTouch.device.added || heldTouch.touchId.ReadValue() != heldTouchId
                || heldTouch.phase.ReadValue() == TouchPhase.Canceled)
                EndHold(null);
            else if (heldTouch.phase.ReadValue() == TouchPhase.Ended)
                EndHold(FindTarget(ray));
            else if (!heldTouch.press.isPressed)
                EndHold(null);
            else
                ShowHeldColor(FindTarget(ray));
            return;
        }

#if UNITY_EDITOR
        Mouse mouse = Mouse.current;
        if (mouse == null)
            EndHold(null);
        else if (mouse.leftButton.wasReleasedThisFrame)
            EndHold(FindTarget(ray));
        else if (!mouse.leftButton.isPressed)
            EndHold(null);
        else
            ShowHeldColor(FindTarget(ray));
#endif
    }

    private void ShowHeldColor(PouchColorTarget target)
    {
        ui.ShowAim(target != null ? "Release to apply colour." : "Aim at a pouch and release.",
            heldColor, target != null);
    }

    private void EndHold(PouchColorTarget target)
    {
        if (target != null && heldColor.HasValue)
            target.ApplyColor(heldColor.Value);

        heldColor = null;
        heldTouch = null;
        waitForRelease = true;
        ui.ShowAim(AllCustomized() ? "Happy with your design?" : "Aim at a colour in the painting.", null, false);
        ui.SetFeedback(target != null ? "Colour applied!" : string.Empty);
        RefreshSwatches();
    }

    private PouchColorTarget FindTarget(Ray ray)
    {
        PouchColorTarget closest = null;
        float distance = arCamera.farClipPlane;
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

    private bool IsOverButton(Vector2 position)
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null)
            return false;
        pointerEvent ??= new PointerEventData(eventSystem);
        pointerEvent.Reset();
        pointerEvent.position = position;
        uiHits.Clear();
        eventSystem.RaycastAll(pointerEvent, uiHits);
        foreach (RaycastResult hit in uiHits)
            if (hit.module is GraphicRaycaster && hit.gameObject.GetComponentInParent<Selectable>() != null)
                return true;
        return false;
    }

    private static bool IsPointerPressed()
    {
        if (Touchscreen.current is { } screen)
            foreach (TouchControl touch in screen.touches)
                if (touch.press.isPressed)
                    return true;
#if UNITY_EDITOR
        return Mouse.current != null && Mouse.current.leftButton.isPressed;
#else
        return false;
#endif
    }

    private void OnApplicationFocus(bool focused)
    {
        hasFocus = focused;
        if (!focused && heldColor.HasValue)
            EndHold(null);
        waitForRelease = true;
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused && heldColor.HasValue)
            EndHold(null);
        waitForRelease = true;
    }

    public void ResetPouches()
    {
        if (!CanUsePouches)
            return;
        foreach (PouchColorTarget target in targets)
            target.ResetColor();
        EndHold(null);
    }

    public void ConfirmPouches()
    {
        if (!CanUsePouches || heldColor.HasValue || !AllCustomized())
            return;
        IsComplete = true;
        ui.SetConfirmEnabled(false);
        ui.SetVisible(false);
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
