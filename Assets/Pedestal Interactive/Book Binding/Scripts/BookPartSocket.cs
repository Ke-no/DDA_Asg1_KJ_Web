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

    public XRGrabInteractable Part => part;
    public BoxCollider GrabCollider => grabCollider;
    public bool IsPlaced => IsSelecting(part);

    public override bool CanHover(IXRHoverInteractable interactable) =>
        socketActive && ReferenceEquals(interactable, part) && base.CanHover(interactable);

    public override bool CanSelect(IXRSelectInteractable interactable) =>
        ReferenceEquals(interactable, part) && (acceptingRelease || IsSelecting(part))
        && base.CanSelect(interactable);

    public bool CanDropAt(Vector3 partPosition)
    {
        if (!socketActive || IsPlaced)
            return false;

        Vector3 attachOffset = part.GetAttachTransform(this).position - part.transform.position;
        Vector3 anchor = partPosition + attachOffset;
        return (dropZone.ClosestPoint(anchor) - anchor).sqrMagnitude <= .000001f;
    }

    public bool TryDrop(XRGrabInteractable releasedPart)
    {
        if (releasedPart != part || part.isSelected || !CanDropAt(part.transform.position))
            return false;

        acceptingRelease = true;
        interactionManager.SelectEnter(this, (IXRSelectInteractable)part);
        acceptingRelease = false;
        if (!IsPlaced)
            return false;

        // The authored part and socket attach points are at their respective origins.
        SetPartPose(attachTransform);
        preview.SetActive(false);
        ExperienceAudio.Play(snapSound);
        return true;
    }

    public void SetCurrent(bool isCurrent)
    {
        if (IsPlaced)
            return;

        socketActive = isCurrent;
        preview.SetActive(true);
        previewProperties ??= new MaterialPropertyBlock();
        previewProperties.SetColor(BaseColor, new Color(0.17f, 0.8f, 0.85f, isCurrent ? 0.48f : 0.10f));
        foreach (Renderer renderer in preview.GetComponentsInChildren<Renderer>())
            renderer.SetPropertyBlock(previewProperties);
    }

    public void ResetPart()
    {
        ReleaseSelection();
        socketActive = false;
        SetPartPose(startPose);
        preview.SetActive(true);
    }

    public void ReturnPart() => SetPartPose(startPose);

    public void ReleaseSelection()
    {
        if (IsPlaced)
            interactionManager.SelectExit(this, (IXRSelectInteractable)part);
    }

    private void SetPartPose(Transform pose)
    {
        part.transform.SetPositionAndRotation(pose.position, pose.rotation);
        Rigidbody body = part.GetComponent<Rigidbody>();
        body.position = pose.position;
        body.rotation = pose.rotation;
    }
}
