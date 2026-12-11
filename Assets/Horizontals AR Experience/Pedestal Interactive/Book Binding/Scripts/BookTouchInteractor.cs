//Script for dragging and dropping book parts in the book binding scene. This handles the touch interaction for book parts, picking up and moving them around the screen.

using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public sealed class BookTouchInteractor : XRBaseInteractor
{
    [SerializeField] private BookInteractionManager book;

    private BookPartSocket held;
    private Plane dragPlane;
    private Vector3 dragOffset;

    //true when a book part is being held
    public bool HasPart
    {
        get { return held != null; }
    }

    //true when the held part can be dropped where it is now
    public bool CanRelease
    {
        get { return held != null && held.CanDropAt(attachTransform.position); }
    }

    //start dragging a book part that the ray is pointing at
    public bool BeginDrag(Ray ray)
    {
        //already holding something, or the book isn't being assembled
        if (held != null || !book.IsAssembling)
        {
            return false;
        }

        BookPartSocket target = book.FindGrabbable(ray);
        if (target == null)
        {
            return false;
        }

        //the part is dragged along a flat plane that faces up from the book
        Vector3 partPosition = target.Part.transform.position;
        Vector3 up = book.transform.up;
        dragPlane = new Plane(up, target.attachTransform.position);
        if (!TryHitDragPlane(ray, out Vector3 point))
        {
            return false;
        }

        //remember how far the part is from the touch point so it doesn't jump
        dragOffset = Vector3.ProjectOnPlane(partPosition - point, up);
        attachTransform.SetPositionAndRotation(partPosition, target.Part.transform.rotation);
        StartManualInteraction((IXRSelectInteractable)target.Part);
        if (!IsSelecting(target.Part))
        {
            return false;
        }

        held = target;
        return true;
    }

    //move the held part along the drag plane
    public bool MoveDrag(Ray ray)
    {
        if (held == null || !TryHitDragPlane(ray, out Vector3 point))
        {
            return false;
        }

        attachTransform.position = point + dragOffset;
        return true;
    }

    //let go of the part and try to place it where it is
    public void ReleaseDrag(Ray ray)
    {
        FinishDrag(MoveDrag(ray));
    }

    //cancel the drag and send the part back to where it started
    public void CancelDrag()
    {
        FinishDrag(false);
    }

    //find the point where the ray crosses the drag plane
    private bool TryHitDragPlane(Ray ray, out Vector3 point)
    {
        point = Vector3.zero;

        //ray is almost flat against the plane, so it won't hit properly
        if (Mathf.Abs(Vector3.Dot(dragPlane.normal, ray.direction)) < .01f)
        {
            return false;
        }

        //ray misses the plane or the hit is too far away
        if (!dragPlane.Raycast(ray, out float distance) || distance > book.DragRayDistance)
        {
            return false;
        }

        point = ray.GetPoint(distance);
        return true;
    }

    //end the drag, either dropping the part or sending it back
    private void FinishDrag(bool tryDrop)
    {
        BookPartSocket released = held;
        held = null;
        if (released == null)
        {
            return;
        }

        if (IsSelecting(released.Part))
        {
            EndManualInteraction();
        }

        if (tryDrop)
        {
            released.Part.transform.position = attachTransform.position;
            if (released.TryDrop(released.Part))
            {
                return;
            }
        }

        //drop failed or was cancelled, so send the part back
        released.ReturnPart();
    }

    //cancel any drag when this interactor is turned off
    protected override void OnDisable()
    {
        CancelDrag();
        base.OnDisable();
    }
}
