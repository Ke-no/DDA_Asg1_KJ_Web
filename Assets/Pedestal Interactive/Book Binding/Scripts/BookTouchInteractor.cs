using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public sealed class BookTouchInteractor : XRBaseInteractor
{
    [SerializeField] private BookInteractionManager book;

    private BookPartSocket held;
    private Plane dragPlane;
    private Vector3 dragOffset;

    public bool HasPart => held != null;
    public bool CanRelease => held != null && held.CanDropAt(attachTransform.position);

    public bool BeginDrag(Ray ray)
    {
        if (held != null || !book.IsAssembling)
            return false;

        BookPartSocket target = book.FindGrabbable(ray);
        if (target == null)
            return false;

        Vector3 partPosition = target.Part.transform.position;
        Vector3 up = book.transform.up;
        dragPlane = new Plane(up, target.attachTransform.position);
        if (!TryHitDragPlane(ray, out Vector3 point))
            return false;

        dragOffset = Vector3.ProjectOnPlane(partPosition - point, up);
        attachTransform.SetPositionAndRotation(partPosition, target.Part.transform.rotation);
        StartManualInteraction((IXRSelectInteractable)target.Part);
        if (!IsSelecting(target.Part))
            return false;

        held = target;
        return true;
    }

    public bool MoveDrag(Ray ray)
    {
        if (held == null || !TryHitDragPlane(ray, out Vector3 point))
            return false;

        attachTransform.position = point + dragOffset;
        return true;
    }

    public void ReleaseDrag(Ray ray) => FinishDrag(MoveDrag(ray));
    public void CancelDrag() => FinishDrag(false);

    private bool TryHitDragPlane(Ray ray, out Vector3 point)
    {
        point = default;
        if (Mathf.Abs(Vector3.Dot(dragPlane.normal, ray.direction)) < .01f
            || !dragPlane.Raycast(ray, out float distance) || distance > book.DragRayDistance)
            return false;

        point = ray.GetPoint(distance);
        return true;
    }

    private void FinishDrag(bool tryDrop)
    {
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
