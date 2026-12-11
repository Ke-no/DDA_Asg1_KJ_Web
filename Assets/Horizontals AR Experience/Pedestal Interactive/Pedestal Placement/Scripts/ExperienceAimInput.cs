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

    //what the player is currently aiming at
    private enum Mode { None, Painting, Pedestal, Book, Pouches }

    //what the finger or mouse is doing this frame
    private enum Pointer { Idle, Press, Hold, Release }

    private readonly List<RaycastResult> uiHits = new List<RaycastResult>();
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

    //true when input is locked while the ending showcase plays
    public bool IsShowcaseLocked
    {
        get { return showcaseLocked; }
    }

    //find the scene scripts and create the aiming reticle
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
        {
            SceneManager.MoveGameObjectToScene(reticle.gameObject, gameObject.scene);
        }
        reticle.Hide();
    }

    //save the pouch controller used during the pouch part
    public void RegisterPouches(PouchColoringController controller)
    {
        pouches = controller;
    }

    //turn off aiming and cancel anything in progress for the ending showcase
    public void DisableForShowcase()
    {
        showcaseLocked = true;
        CancelPress();
        mode = Mode.None;
        if (reticle != null)
        {
            reticle.Hide();
        }
    }

    //read input and update what the player is doing and the reticle every frame
    private void LateUpdate()
    {
        //if the mode changed, cancel what the player was doing before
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

        //ray from the middle of the screen
        Ray ray = arCamera.ViewportPointToRay(new Vector3(.5f, .5f, 0f));

        //aiming at the painting to play the hero animation
        if (mode == Mode.Painting)
        {
            HorizontalsHeroAnimation hero = coordinator.FindAimedHero(ray, arCamera.farClipPlane, out bool hasPainting);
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
            {
                reticle.Show(arCamera.pixelRect.center, hero != null, false, false, null);
            }
            return;
        }

        Pointer pointer = ReadPointer();
        bool pressing = pointer == Pointer.Press || pointer == Pointer.Hold;
        bool valid = false;
        Color? colour = null;

        if (mode == Mode.Pedestal)
        {
            //moving the pedestal around
            valid = spawner.AimMove(ray, pressing);
        }
        else if (mode == Mode.Book)
        {
            //dragging book parts into place
            BookTouchInteractor hand = book.TouchInteractor;
            if (pointer == Pointer.Press)
            {
                hand.BeginDrag(ray);
            }
            if (pointer == Pointer.Release)
            {
                hand.ReleaseDrag(ray);
            }

            if (hand.HasPart)
            {
                valid = hand.MoveDrag(ray) && hand.CanRelease;
            }
            else
            {
                valid = book.FindGrabbable(ray) != null;
            }
        }
        else if (mode == Mode.Pouches)
        {
            //picking colours from the painting and dropping them on the pouches
            if (pointer == Pointer.Press)
            {
                pouches.BeginTransfer(ray);
            }
            else if (pointer == Pointer.Release)
            {
                pouches.ReleaseTransfer(ray, arCamera.farClipPlane);
            }
            pouches.ShowAim(ray, arCamera.farClipPlane, out colour, out valid);
        }

        reticle.Show(arCamera.pixelRect.center, valid, pressing, mode == Mode.Pouches, colour);
    }

    //choose the aiming mode from the current stage of the experience
    private Mode GetMode()
    {
        if (showcaseLocked || !focused || paused || !arCamera.isActiveAndEnabled || !coordinator.isActiveAndEnabled)
        {
            return Mode.None;
        }

        ExperienceState current = coordinator.State;
        if (current == ExperienceState.WaitingForHero)
        {
            return Mode.Painting;
        }
        if (current == ExperienceState.MovingPedestal)
        {
            return Mode.Pedestal;
        }
        if (current == ExperienceState.BookInteraction && book.IsAssembling)
        {
            return Mode.Book;
        }
        if (current == ExperienceState.PouchInteraction && pouches != null && pouches.CanAim)
        {
            return Mode.Pouches;
        }
        return Mode.None;
    }

    //read the touch or mouse and turn it into press, hold, release or idle
    private Pointer ReadPointer()
    {
        //a finger is already down
        if (activeTouch != null)
        {
            if (!activeTouch.device.added || activeTouch.touchId.ReadValue() != touchId
                || activeTouch.startTime.ReadValue() != touchStartTime
                || activeTouch.phase.ReadValue() == TouchPhase.Canceled)
            {
                //the touch was lost or swapped for a different one
                CancelPress();
            }
            else if (activeTouch.phase.ReadValue() == TouchPhase.Ended)
            {
                activeTouch = null;
                waitForRelease = true;
                return Pointer.Release;
            }
            else if (activeTouch.press.isPressed)
            {
                return Pointer.Hold;
            }
            else
            {
                CancelPress();
            }

            return Pointer.Idle;
        }

#if UNITY_EDITOR
        //the mouse is already down (editor only)
        if (activeMouse != null)
        {
            if (activeMouse.added && activeMouse.leftButton.isPressed)
            {
                return Pointer.Hold;
            }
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

        //wait until every finger is lifted before allowing a new press
        if (waitForRelease)
        {
            waitForRelease = IsPointerDown();
            return Pointer.Idle;
        }

        //look for a new finger press
        Touchscreen screen = Touchscreen.current;
        if (screen != null)
        {
            foreach (TouchControl touch in screen.touches)
            {
                if (!touch.press.wasPressedThisFrame || !touch.press.isPressed)
                {
                    continue;
                }

                //pressing a UI button doesn't count as aiming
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
        //look for a new mouse click (editor only)
        Mouse mouse = Mouse.current;
        if (mouse != null && mouse.leftButton.wasPressedThisFrame && mouse.leftButton.isPressed)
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

    //check if any finger (or the mouse in the editor) is held down
    private static bool IsPointerDown()
    {
        Touchscreen screen = Touchscreen.current;
        if (screen != null)
        {
            foreach (TouchControl touch in screen.touches)
            {
                if (touch.press.isPressed)
                {
                    return true;
                }
            }
        }
#if UNITY_EDITOR
        return Mouse.current != null && Mouse.current.leftButton.isPressed;
#else
        return false;
#endif
    }

    //check if a screen position is over a UI button
    private bool IsOverButton(Vector2 position)
    {
        EventSystem system = EventSystem.current;
        if (system == null)
        {
            return false;
        }

        if (pointerEvent == null)
        {
            pointerEvent = new PointerEventData(system);
        }
        pointerEvent.Reset();
        pointerEvent.position = position;
        uiHits.Clear();
        system.RaycastAll(pointerEvent, uiHits);

        foreach (RaycastResult hit in uiHits)
        {
            if (hit.module is GraphicRaycaster && hit.gameObject.GetComponentInParent<Selectable>() != null)
            {
                return true;
            }
        }
        return false;
    }

    //forget the current finger or mouse and cancel anything in progress
    private void CancelPress()
    {
        activeTouch = null;
#if UNITY_EDITOR
        activeMouse = null;
#endif
        waitForRelease = true;
        if (mode == Mode.Book && book != null)
        {
            book.TouchInteractor.CancelDrag();
        }
        if (mode == Mode.Pouches && pouches != null)
        {
            pouches.CancelTransfer();
        }
    }

    //cancel when the app loses or gets back focus
    private void OnApplicationFocus(bool value)
    {
        focused = value;
        CancelPress();
    }

    //cancel when the app is paused or resumed
    private void OnApplicationPause(bool value)
    {
        paused = value;
        CancelPress();
    }

    //cancel and hide the reticle when turned off
    private void OnDisable()
    {
        CancelPress();
        mode = Mode.None;
        if (reticle != null)
        {
            reticle.Hide();
        }
    }

    //remove the reticle this script created
    private void OnDestroy()
    {
        if (reticle != null)
        {
            Destroy(reticle.gameObject);
        }
    }
}
