//Script for managing user input for aiming the crosshair in the experience, storing the current interaction mode, 
// handling touch and mouse input, and interacting with the book, pedestal, and pouches.

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using ExperienceState = PedestalPlacementCoordinator.ExperienceState;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

[DisallowMultipleComponent]
[RequireComponent(typeof(PedestalPlacementCoordinator), typeof(PedestalPlacementSpawner))]
public sealed class ExperienceAimInput : MonoBehaviour
{
    [SerializeField] private Camera arCamera;
    [SerializeField] private BookInteractionManager book;
    [SerializeField] private AimReticle reticlePrefab;

    private enum Mode { None, Painting, Pedestal, Book, Pouches }
    private enum Pointer { Idle, Press, Hold, Release }

    private readonly List<RaycastResult> uiHits = new();
    private PedestalPlacementCoordinator coordinator;
    private PedestalPlacementSpawner spawner;
    private PouchColoringController pouches;
    private AimReticle reticle;
    private PointerEventData pointerEvent;
    private TouchControl activeTouch;
    private int touchId;
    private double touchStartTime;
#if UNITY_EDITOR
    private Mouse activeMouse;
#endif
    private Mode mode;
    private bool waitForRelease = true;
    private bool focused = true;
    private bool paused;
    private bool showcaseLocked;

    // Reports whether input is locked while the ending showcase plays.
    public bool IsShowcaseLocked => showcaseLocked;

    // Finds the scene dependencies and creates the aiming reticle.
    private void Awake()
    {
        coordinator = GetComponent<PedestalPlacementCoordinator>();
        spawner = GetComponent<PedestalPlacementSpawner>();
        if (arCamera == null || book == null || reticlePrefab == null)
        {
            Debug.LogError("AR aiming needs the scene camera, book and reticle prefab.", this);
            enabled = false;
            return;
        }

        reticle = Instantiate(reticlePrefab);
        reticle.name = reticlePrefab.name;
        if (reticle.gameObject.scene != gameObject.scene)
            SceneManager.MoveGameObjectToScene(reticle.gameObject, gameObject.scene);
        reticle.Hide();
    }

    // Registers the pouch controller used during pouch interactions.
    public void RegisterPouches(PouchColoringController controller) => pouches = controller;

    // Disables aiming and clears any active interaction for the showcase.
    public void DisableForShowcase()
    {
        showcaseLocked = true;
        CancelPress();
        mode = Mode.None;
        if (reticle != null)
            reticle.Hide();
    }

    // Reads input and updates the active interaction and reticle each frame.
    private void LateUpdate()
    {
        Mode next = GetMode();
        if (mode != next)
        {
            CancelPress();
            mode = next;
        }

        if (mode == Mode.None)
        {
            reticle.Hide();
            return;
        }

        Ray ray = arCamera.ViewportPointToRay(new Vector3(.5f, .5f, 0f));
        if (mode == Mode.Painting)
        {
            var hero = coordinator.FindAimedHero(ray, arCamera.farClipPlane, out bool hasPainting);
            if (!hasPainting)
            {
                CancelPress();
                reticle.Hide();
            }
            else if (ReadPointer() == Pointer.Press && hero != null)
            {
                hero.PlayAnimation();
                reticle.Hide();
            }
            else
                reticle.Show(arCamera.pixelRect.center, hero != null, false, false, null);
            return;
        }

        Pointer pointer = ReadPointer();
        bool valid = false;
        Color? colour = null;

        switch (mode)
        {
            case Mode.Pedestal:
                valid = spawner.AimMove(ray, pointer is Pointer.Press or Pointer.Hold);
                break;
            case Mode.Book:
                var hand = book.TouchInteractor;
                if (pointer == Pointer.Press)
                    hand.BeginDrag(ray);
                if (pointer == Pointer.Release)
                    hand.ReleaseDrag(ray);
                valid = hand.HasPart ? hand.MoveDrag(ray) && hand.CanRelease : book.FindGrabbable(ray) != null;
                break;
            case Mode.Pouches:
                if (pointer == Pointer.Press)
                    pouches.BeginTransfer(ray);
                else if (pointer == Pointer.Release)
                    pouches.ReleaseTransfer(ray, arCamera.farClipPlane);
                pouches.ShowAim(ray, arCamera.farClipPlane, out colour, out valid);
                break;
        }

        reticle.Show(arCamera.pixelRect.center, valid, pointer is Pointer.Press or Pointer.Hold,
            mode == Mode.Pouches, colour);
    }

    // Chooses the interaction mode based on the current experience state.
    private Mode GetMode()
    {
        if (showcaseLocked || !focused || paused || !arCamera.isActiveAndEnabled || !coordinator.isActiveAndEnabled)
            return Mode.None;

        return coordinator.State switch
        {
            ExperienceState.WaitingForHero => Mode.Painting,
            ExperienceState.MovingPedestal => Mode.Pedestal,
            ExperienceState.BookInteraction when book.IsAssembling => Mode.Book,
            ExperienceState.PouchInteraction when pouches != null && pouches.CanAim => Mode.Pouches,
            _ => Mode.None
        };
    }

    // Reads touch or mouse input and converts it into pointer actions.
    private Pointer ReadPointer()
    {
        if (activeTouch != null)
        {
            if (!activeTouch.device.added || activeTouch.touchId.ReadValue() != touchId
                || activeTouch.startTime.ReadValue() != touchStartTime
                || activeTouch.phase.ReadValue() == TouchPhase.Canceled)
                CancelPress();
            else if (activeTouch.phase.ReadValue() == TouchPhase.Ended)
            {
                activeTouch = null;
                waitForRelease = true;
                return Pointer.Release;
            }
            else if (activeTouch.press.isPressed)
                return Pointer.Hold;
            else
                CancelPress();

            return Pointer.Idle;
        }

#if UNITY_EDITOR
        if (activeMouse != null)
        {
            if (activeMouse.added && activeMouse.leftButton.isPressed)
                return Pointer.Hold;
            if (activeMouse.added && activeMouse.leftButton.wasReleasedThisFrame)
            {
                activeMouse = null;
                waitForRelease = true;
                return Pointer.Release;
            }

            CancelPress();
            return Pointer.Idle;
        }
#endif

        if (waitForRelease)
        {
            waitForRelease = IsPointerDown();
            return Pointer.Idle;
        }

        if (Touchscreen.current is { } screen)
        {
            foreach (TouchControl touch in screen.touches)
            {
                if (!touch.press.wasPressedThisFrame || !touch.press.isPressed)
                    continue;
                if (IsOverButton(touch.position.ReadValue()))
                {
                    waitForRelease = true;
                    return Pointer.Idle;
                }

                activeTouch = touch;
                touchId = touch.touchId.ReadValue();
                touchStartTime = touch.startTime.ReadValue();
                return Pointer.Press;
            }
        }

#if UNITY_EDITOR
        if (Mouse.current is { } mouse && mouse.leftButton.wasPressedThisFrame && mouse.leftButton.isPressed)
        {
            if (IsOverButton(mouse.position.ReadValue()))
            {
                waitForRelease = true;
                return Pointer.Idle;
            }
            activeMouse = mouse;
            return Pointer.Press;
        }
#endif
        return Pointer.Idle;
    }

    // Checks whether any supported pointer is currently held down.
    private static bool IsPointerDown()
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

    // Checks whether a screen position is over a UI button.
    private bool IsOverButton(Vector2 position)
    {
        EventSystem system = EventSystem.current;
        if (system == null)
            return false;

        pointerEvent ??= new PointerEventData(system);
        pointerEvent.Reset();
        pointerEvent.position = position;
        uiHits.Clear();
        system.RaycastAll(pointerEvent, uiHits);
        foreach (RaycastResult hit in uiHits)
            if (hit.module is GraphicRaycaster && hit.gameObject.GetComponentInParent<Selectable>() != null)
                return true;
        return false;
    }

    // Clears the active pointer and cancels any in-progress interaction.
    private void CancelPress()
    {
        activeTouch = null;
#if UNITY_EDITOR
        activeMouse = null;
#endif
        waitForRelease = true;
        if (mode == Mode.Book && book != null)
            book.TouchInteractor.CancelDrag();
        if (mode == Mode.Pouches && pouches != null)
            pouches.CancelTransfer();
    }

    // Cancels the current interaction when the app loses or regains focus.
    private void OnApplicationFocus(bool value)
    {
        focused = value;
        CancelPress();
    }

    // Cancels the current interaction when the app is paused or resumed.
    private void OnApplicationPause(bool value)
    {
        paused = value;
        CancelPress();
    }

    // Clears the current interaction and hides the reticle when disabled.
    private void OnDisable()
    {
        CancelPress();
        mode = Mode.None;
        if (reticle != null)
            reticle.Hide();
    }

    // Destroys the reticle created by this component.
    private void OnDestroy()
    {
        if (reticle != null)
            Destroy(reticle.gameObject);
    }
}
