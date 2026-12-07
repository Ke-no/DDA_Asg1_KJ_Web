using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// A touchscreen hand for XRI. The existing pedestal gesture still owns placement.
public sealed class BookTouchInteractor : XRBaseInteractor
{
    [SerializeField] private BookInteractionManager book;

    private Camera arCamera;
    private BookPartSocket held;
    private TouchControl touch;
    private int touchId;
#if UNITY_EDITOR
    private bool mouseCaptured;
#endif
    private Plane dragPlane;
    private Vector3 dragOffset;

    public void SetCamera(Camera camera) => arCamera = camera;

    private void Update()
    {
        if (arCamera == null || !book.IsAssembling)
            return;

        if (touch != null)
        {
            if (touch.phase.ReadValue() == UnityEngine.InputSystem.TouchPhase.Canceled
                || touch.touchId.ReadValue() != touchId)
                CancelDrag();
            else if (touch.press.isPressed)
                MoveDrag(touch.position.ReadValue());
            else
                ReleaseDrag(touch.position.ReadValue());
            return;
        }

#if UNITY_EDITOR
        Mouse mouse = Mouse.current;
        if (mouseCaptured)
        {
            if (mouse == null || mouse.rightButton.isPressed)
                CancelDrag();
            else if (mouse.leftButton.isPressed)
                MoveDrag(mouse.position.ReadValue());
            else
                ReleaseDrag(mouse.position.ReadValue());
            return;
        }
#endif

        if (Touchscreen.current != null)
        {
            foreach (TouchControl candidate in Touchscreen.current.touches)
            {
                if (!candidate.press.wasPressedThisFrame || !candidate.press.isPressed)
                    continue;
                int id = candidate.touchId.ReadValue();
                if (BeginDrag(candidate.position.ReadValue(), id))
                {
                    touch = candidate;
                    touchId = id;
                }
                return;
            }
        }

#if UNITY_EDITOR
        if (mouse != null && mouse.leftButton.wasPressedThisFrame && !mouse.rightButton.isPressed)
            mouseCaptured = BeginDrag(mouse.position.ReadValue(), -1);
#endif
    }

    public bool BeginDrag(Vector2 screenPosition, int pointerId = -1)
    {
        if (held != null || arCamera == null || !book.IsAssembling
            || (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(pointerId)))
            return false;

        Ray ray = arCamera.ScreenPointToRay(screenPosition);
        held = book.FindGrabbable(ray);
        if (held == null)
            return false;

        Vector3 partPosition = held.Part.transform.position;
        Vector3 up = book.transform.up;
        dragPlane = new Plane(up, held.attachTransform.position);
        if (!dragPlane.Raycast(ray, out float distance))
        {
            held = null;
            return false;
        }
        dragOffset = Vector3.ProjectOnPlane(partPosition - ray.GetPoint(distance), up);
        attachTransform.SetPositionAndRotation(partPosition, held.Part.transform.rotation);
        StartManualInteraction((IXRSelectInteractable)held.Part);
        if (IsSelecting(held.Part))
            return true;
        held = null;
        return false;
    }

    public bool MoveDrag(Vector2 screenPosition)
    {
        if (held == null)
            return false;
        Ray ray = arCamera.ScreenPointToRay(screenPosition);
        if (!dragPlane.Raycast(ray, out float distance))
            return false;
        attachTransform.position = ray.GetPoint(distance) + dragOffset;
        return true;
    }

    public void ReleaseDrag(Vector2 screenPosition)
    {
        bool valid = MoveDrag(screenPosition);
        FinishDrag(valid);
    }

    public void CancelDrag() => FinishDrag(false);

    private void FinishDrag(bool tryDrop)
    {
        touch = null;
#if UNITY_EDITOR
        mouseCaptured = false;
#endif
        BookPartSocket released = held;
        held = null;
        if (released == null)
            return;

        if (IsSelecting(released.Part))
            EndManualInteraction();
        if (tryDrop)
        {
            released.Part.transform.position = attachTransform.position;
            if (released.TryDrop(released.Part))
                return;
        }
        released.ReturnPart();
    }

    protected override void OnDisable()
    {
        CancelDrag();
        base.OnDisable();
    }
}
