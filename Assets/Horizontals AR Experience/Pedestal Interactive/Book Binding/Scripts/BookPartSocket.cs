//Script for dragging and dropping book parts in the book binding scene. This handles the socket interaction for book parts, allowing them to be placed in their correct positions.

using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public sealed class BookPartSocket : XRSocketInteractor
{
    [Header("Book assembly")]
    [SerializeField] private XRGrabInteractable part;
    [SerializeField] private BoxCollider grabCollider;
    [SerializeField] private BoxCollider dropZone;
    [SerializeField] private Transform startPose;
    [SerializeField] private GameObject preview;
    [SerializeField] private AudioSource snapSound;

    private bool acceptingRelease;
    private MaterialPropertyBlock previewProperties;
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    //the book part that belongs in this socket
    public XRGrabInteractable Part
    {
        get { return part; }
    }

    //the collider used to grab the part
    public BoxCollider GrabCollider
    {
        get { return grabCollider; }
    }

    //true when the part is placed in this socket
    public bool IsPlaced
    {
        get { return IsSelecting(part); }
    }

    //only let this socket's own part hover over it, and only while the socket is active
    public override bool CanHover(IXRHoverInteractable interactable)
    {
        return socketActive && ReferenceEquals(interactable, part) && base.CanHover(interactable);
    }

    //only let this socket's own part be placed, while it is being dropped or already placed
    public override bool CanSelect(IXRSelectInteractable interactable)
    {
        return ReferenceEquals(interactable, part) && (acceptingRelease || IsSelecting(part))
            && base.CanSelect(interactable);
    }

    //check whether the part would land inside this socket's drop zone
    public bool CanDropAt(Vector3 partPosition)
    {
        if (!socketActive || IsPlaced)
        {
            return false;
        }

        //work out where the part's attach point would be
        Vector3 attachOffset = part.GetAttachTransform(this).position - part.transform.position;
        Vector3 anchor = partPosition + attachOffset;

        //if the closest point in the drop zone is the anchor itself, the anchor is inside it
        return (dropZone.ClosestPoint(anchor) - anchor).sqrMagnitude <= .000001f;
    }

    //try to place the released part in this socket
    public bool TryDrop(XRGrabInteractable releasedPart)
    {
        if (releasedPart != part || part.isSelected || !CanDropAt(part.transform.position))
        {
            return false;
        }

        //allow the socket to select the part just for this drop
        acceptingRelease = true;
        interactionManager.SelectEnter(this, (IXRSelectInteractable)part);
        acceptingRelease = false;
        if (!IsPlaced)
        {
            return false;
        }

        // The authored part and socket attach points are at their respective origins.
        SetPartPose(attachTransform);
        preview.SetActive(false);
        ExperienceAudio.Play(snapSound);
        return true;
    }

    //set whether this socket is the current one to fill, and update its preview
    public void SetCurrent(bool isCurrent)
    {
        if (IsPlaced)
        {
            return;
        }

        socketActive = isCurrent;
        preview.SetActive(true);

        if (previewProperties == null)
        {
            previewProperties = new MaterialPropertyBlock();
        }

        //the current socket's preview is brighter than the others
        float previewAlpha = 0.10f;
        if (isCurrent)
        {
            previewAlpha = 0.48f;
        }
        previewProperties.SetColor(BaseColor, new Color(0.17f, 0.8f, 0.85f, previewAlpha));

        foreach (Renderer renderer in preview.GetComponentsInChildren<Renderer>())
        {
            renderer.SetPropertyBlock(previewProperties);
        }
    }

    //put the part back at the start and turn the socket off
    public void ResetPart()
    {
        ReleaseSelection();
        socketActive = false;
        SetPartPose(startPose);
        preview.SetActive(true);
    }

    //move the part back to where it started
    public void ReturnPart()
    {
        SetPartPose(startPose);
    }

    //let go of the part if this socket is holding it
    public void ReleaseSelection()
    {
        if (IsPlaced)
        {
            interactionManager.SelectExit(this, (IXRSelectInteractable)part);
        }
    }

    //move the part and its Rigidbody to the given position and rotation
    private void SetPartPose(Transform pose)
    {
        part.transform.SetPositionAndRotation(pose.position, pose.rotation);
        Rigidbody body = part.GetComponent<Rigidbody>();
        body.position = pose.position;
        body.rotation = pose.rotation;
    }
}
