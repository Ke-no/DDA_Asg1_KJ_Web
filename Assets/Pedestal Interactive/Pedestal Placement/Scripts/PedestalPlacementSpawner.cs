using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

public sealed class PedestalPlacementSpawner : MonoBehaviour
{

    /*Whole code to be controlled by PedestalPlacementCoordinator.cs 
    This script is responsible for spawning and managing the pedestal placement process.*/
    
    public enum ConfirmationResult { Confirmed, InvalidPosition, AnchorFailed, Cancelled }

    [Header("Scene References")]
    [SerializeField] private ARSession arSession;
    [SerializeField] private Camera arCamera;
    [SerializeField] private ARPlaneManager planeManager;
    [SerializeField] private ARRaycastManager raycastManager;
    [SerializeField] private ARAnchorManager anchorManager;
    [SerializeField] private PedestalController pedestalPrefab;
    [SerializeField] private GraphicRaycaster placementRaycaster;
    [SerializeField] private EventSystem eventSystem;

    [Header("Floor Search")]
    [SerializeField, Min(0.2f)] private float spawnDistance = 1.3f;
    [SerializeField, Min(0.05f)] private float searchStep = 0.35f;
    [SerializeField, Min(0.05f)] private float minimumCameraHeight = 0.65f;
    [SerializeField, Min(0.1f)] private float maximumCameraHeight = 2.2f;
    [SerializeField, Min(0.1f)] private float minimumPlaneDimension = 0.8f;
    [SerializeField, Min(0.05f)] private float footprintRadius = 0.28f;
    [SerializeField, Min(0.01f)] private float floorHeightTolerance = 0.2f;

    [Header("Dragging")]
    [SerializeField, Min(0f)] private float dragThresholdPixels = 12f;

#if UNITY_EDITOR
    [Header("Editor Only")]
    [SerializeField] private bool bypassAnchorInEditor;
#endif

    private static readonly Vector2[] SearchOffsets =
    {
        Vector2.zero, new(-1f, 0f), new(1f, 0f), new(0f, -1f),
        new(0f, 1f), new(-1f, 1f), new(1f, 1f)
    };

    private const float ConfirmHeightTolerance = 0.06f;
    private readonly List<ARRaycastHit> hits = new(16);
    private readonly List<RaycastResult> uiHits = new(8);
    private PointerEventData pointerEvent;
    private Vector3 lastHeading;
    private PedestalController pedestal;
    private Quaternion placementRotation;
    private ARAnchor anchor;
    private TrackableId previewPlaneId;
    private float originalFloorY;
    private bool confirmed;
    private bool anchorPending;
    private int placementVersion;
    private bool moveMode;
    private int moveEnabledFrame;
    private TouchControl capturedTouch;
    private int capturedTouchId;
    private bool capturedMouse;
    private Vector2 pressPosition;
    private Vector2 lastSamplePosition;
    private bool pastDragThreshold;

    public PedestalController Pedestal => pedestal;
    public Quaternion PlacementRotation => placementRotation;
    public ARAnchor ConfirmedAnchor => anchor;
    public bool IsConfirmed => confirmed;
    public bool UsedEditorAnchorBypass { get; private set; }
    public bool CanTrackFloor => isActiveAndEnabled && ARSession.state == ARSessionState.SessionTracking
        && arSession != null && arSession.isActiveAndEnabled
        && arCamera != null && arCamera.isActiveAndEnabled
        && planeManager != null && planeManager.isActiveAndEnabled
        && planeManager.subsystem != null && planeManager.subsystem.running
        && raycastManager != null && raycastManager.isActiveAndEnabled;

    private bool CanCreateAnchor => anchorManager != null && anchorManager.isActiveAndEnabled
        && anchorManager.subsystem != null && anchorManager.subsystem.running;

    private void Update()
    {
        if (CanTrackFloor)
        {
            Vector3 horizontal = Vector3.ProjectOnPlane(arCamera.transform.forward, Vector3.up);
            if (horizontal.sqrMagnitude >= 0.01f)
                lastHeading = horizontal.normalized;
        }

        if (moveMode && pedestal != null && !confirmed && !anchorPending && CanTrackFloor)
            UpdateDrag();
        else
            CancelGesture();
    }

    private void LateUpdate()
    {
        // Follow anchor position refinements while keeping the display aligned to the painting.
        if (anchor != null && pedestal != null)
            pedestal.transform.rotation = placementRotation;
    }

    private void OnDisable() => ReleasePlacement();

    public bool TrySpawnPreview(Quaternion paintingRotation)
    {
        if (!CanTrackFloor || pedestalPrefab == null || pedestal != null || anchorPending
            || lastHeading.sqrMagnitude < 0.5f)
            return false;

        Vector3 cameraPosition = arCamera.transform.position;
        Vector3 target = cameraPosition + lastHeading * spawnDistance;
        Vector3 right = Vector3.Cross(Vector3.up, lastHeading);
        float bestScore = float.PositiveInfinity;
        Vector3 bestPosition = default;
        ARPlane bestPlane = null;

        foreach (Vector2 offset in SearchOffsets)
        {
            Vector3 origin = target + (right * offset.x + lastHeading * offset.y) * searchStep;
            hits.Clear();
            if (!raycastManager.Raycast(new Ray(origin, Vector3.down), hits, TrackableType.PlaneWithinPolygon))
                continue;

            foreach (ARRaycastHit hit in hits)
            {
                Vector3 position = hit.pose.position;
                ARPlane plane = planeManager.GetPlane(hit.trackableId);
                if (!IsFloorCandidate(plane, position, false))
                    continue;

                // ARCore and Simulation return unclassified planes. Among those, prefer lower surfaces.
                float score = offset.sqrMagnitude * 0.18f + position.y - cameraPosition.y;
                if ((plane.classifications & PlaneClassifications.Floor) != 0)
                    score -= 4f;
                if (score >= bestScore)
                    continue;

                bestScore = score;
                bestPosition = position;
                bestPlane = plane;
            }
        }

        if (bestPlane == null)
            return false;

        placementRotation = paintingRotation;
        pedestal = Instantiate(pedestalPrefab, bestPosition, placementRotation);
        previewPlaneId = bestPlane.trackableId;
        originalFloorY = bestPosition.y;
        return true;
    }

    public void SetMoveMode(bool enabled)
    {
        moveMode = enabled;
        moveEnabledFrame = Time.frameCount;
        CancelGesture();
    }

    public async Awaitable<ConfirmationResult> ConfirmAsync()
    {
        if (pedestal == null || confirmed || anchorPending)
            return ConfirmationResult.Cancelled;

        SetMoveMode(false);
        if (!IsPreviewStillValid())
            return ConfirmationResult.InvalidPosition;

        PedestalController preview = pedestal;
        Pose pose = new(preview.transform.position, placementRotation);
#if UNITY_EDITOR
        if (bypassAnchorInEditor)
        {
            confirmed = true;
            UsedEditorAnchorBypass = true;
            Debug.Log("[Pedestal placement] Confirmed with the Editor-only anchor bypass.", this);
            return ConfirmationResult.Confirmed;
        }
#endif
        if (!CanCreateAnchor)
            return ConfirmationResult.AnchorFailed;

        ARAnchorManager requestManager = anchorManager;
        int version = placementVersion;
        anchorPending = true;
        try
        {
            var result = await requestManager.TryAddAnchorAsync(pose);
            ARAnchor created = result.status.IsSuccess() ? result.value : null;
            if (this == null || !isActiveAndEnabled || version != placementVersion || preview == null)
            {
                RemoveOwnedAnchor(requestManager, created);
                return ConfirmationResult.Cancelled;
            }

            if (created == null)
            {
                Debug.LogWarning($"[Pedestal placement] Anchor creation failed: {result.status}.", this);
                return ConfirmationResult.AnchorFailed;
            }

            if (!IsPreviewStillValid())
            {
                RemoveOwnedAnchor(requestManager, created);
                return ConfirmationResult.InvalidPosition;
            }

            preview.transform.SetParent(created.transform, true);
            anchor = created;
            confirmed = true;
            return ConfirmationResult.Confirmed;
        }
        catch (Exception exception)
        {
            if (this == null || version != placementVersion)
                return ConfirmationResult.Cancelled;

            Debug.LogWarning($"[Pedestal placement] Anchor request failed: {exception.Message}", this);
            return ConfirmationResult.AnchorFailed;
        }
        finally
        {
            anchorPending = false;
        }
    }

    public void ReleasePlacement()
    {
        ++placementVersion;
        SetMoveMode(false);
        if (pedestal != null)
            Destroy(pedestal.gameObject);
        pedestal = null;
        RemoveOwnedAnchor(anchorManager, anchor);
        anchor = null;
        confirmed = false;
        UsedEditorAnchorBypass = false;
    }

    private static void RemoveOwnedAnchor(ARAnchorManager manager, ARAnchor ownedAnchor)
    {
        if (ownedAnchor == null)
            return;

        if (manager != null && manager.isActiveAndEnabled && manager.subsystem != null
            && manager.subsystem.running && manager.TryRemoveAnchor(ownedAnchor))
            return;

        // Destroy only the anchor returned by our request, including during provider teardown.
        Destroy(ownedAnchor.gameObject);
    }

    private bool IsPreviewStillValid()
    {
        if (!CanTrackFloor || pedestal == null)
            return false;

        ARPlane plane = planeManager.GetPlane(previewPlaneId);
        Vector3 position = pedestal.transform.position;
        return IsFloorCandidate(plane, position, true)
            && Mathf.Abs(plane.transform.InverseTransformPoint(position).y) <= ConfirmHeightTolerance;
    }

    private bool IsFloorCandidate(ARPlane plane, Vector3 position, bool constrainHeight)
    {
        if (plane == null || plane.subsumedBy != null || plane.trackingState != TrackingState.Tracking
            || plane.alignment != PlaneAlignment.HorizontalUp)
            return false;

        PlaneClassifications classification = plane.classifications;
        if (classification != PlaneClassifications.None && (classification & PlaneClassifications.Floor) == 0)
            return false;

        if (constrainHeight)
        {
            if (Mathf.Abs(position.y - originalFloorY) > floorHeightTolerance)
                return false;
        }
        else
        {
            float cameraHeight = arCamera.transform.position.y - position.y;
            if (cameraHeight < minimumCameraHeight || cameraHeight > maximumCameraHeight)
                return false;
        }

        Vector3 scale = plane.transform.lossyScale;
        float smallerScale = Mathf.Min(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
        if (smallerScale < 0.001f || plane.size.x * Mathf.Abs(scale.x) < minimumPlaneDimension
            || plane.size.y * Mathf.Abs(scale.z) < minimumPlaneDimension)
            return false;

        var boundary = plane.boundary;
        if (!boundary.IsCreated || boundary.Length < 3)
            return false;

        Vector3 local = plane.transform.InverseTransformPoint(position);
        Vector2 centre = new(local.x, local.z);
        float radius = footprintRadius / smallerScale;
        bool inside = false;
        for (int i = 0, previous = boundary.Length - 1; i < boundary.Length; previous = i++)
        {
            Vector2 a = boundary[previous];
            Vector2 b = boundary[i];
            Vector2 edge = b - a;
            float edgeLengthSq = edge.sqrMagnitude;
            if (edgeLengthSq <= 0.00000001f)
                continue;

            // A clearance circle encloses the entire square footprint at any yaw.
            float t = Mathf.Clamp01(Vector2.Dot(centre - a, edge) / edgeLengthSq);
            if ((centre - (a + t * edge)).sqrMagnitude < radius * radius)
                return false;
            if ((a.y > centre.y) != (b.y > centre.y)
                && centre.x < a.x + (centre.y - a.y) * edge.x / edge.y)
                inside = !inside;
        }
        return inside;
    }

    private void UpdateDrag()
    {
        if (capturedTouch != null)
        {
            if (!capturedTouch.press.isPressed || capturedTouch.touchId.ReadValue() != capturedTouchId)
                CancelGesture();
            else
                MoveToScreenPoint(capturedTouch.position.ReadValue());
            return;
        }

#if UNITY_EDITOR
        Mouse mouse = Mouse.current;
        if (capturedMouse)
        {
            if (mouse == null || !mouse.leftButton.isPressed || mouse.rightButton.isPressed)
                CancelGesture();
            else
                MoveToScreenPoint(mouse.position.ReadValue());
            return;
        }
#endif
        if (Time.frameCount <= moveEnabledFrame)
            return;

        Touchscreen touchscreen = Touchscreen.current;
        if (touchscreen != null)
        {
            TouchControl singleTouch = null;
            foreach (TouchControl touch in touchscreen.touches)
            {
                if (!touch.press.isPressed)
                    continue;
                if (singleTouch != null)
                    return;
                singleTouch = touch;
            }

            if (singleTouch != null)
            {
                Vector2 position = singleTouch.position.ReadValue();
                int id = singleTouch.touchId.ReadValue();
                if (singleTouch.press.wasPressedThisFrame && BeginGesture(position, id))
                {
                    capturedTouch = singleTouch;
                    capturedTouchId = id;
                }
                return;
            }
        }

#if UNITY_EDITOR
        if (mouse != null && mouse.leftButton.wasPressedThisFrame && !mouse.rightButton.isPressed
            && BeginGesture(mouse.position.ReadValue(), -1))
            capturedMouse = true;
#endif
    }

    private bool BeginGesture(Vector2 position, int pointerId)
    {
        if (eventSystem != null && placementRaycaster != null)
        {
            pointerEvent ??= new PointerEventData(eventSystem);
            pointerEvent.Reset();
            pointerEvent.pointerId = pointerId;
            pointerEvent.position = position;
            uiHits.Clear();
            placementRaycaster.Raycast(pointerEvent, uiHits);
            foreach (RaycastResult hit in uiHits)
            {
                Selectable control = hit.gameObject.GetComponentInParent<Selectable>();
                if (control != null && control.isActiveAndEnabled && control.IsInteractable())
                    return false;
            }
        }

        pressPosition = position;
        return true;
    }

    private void CancelGesture()
    {
        capturedTouch = null;
        capturedMouse = false;
        pastDragThreshold = false;
    }

    private void MoveToScreenPoint(Vector2 position)
    {
        if (!pastDragThreshold)
        {
            if ((position - pressPosition).sqrMagnitude < dragThresholdPixels * dragThresholdPixels)
                return;
            pastDragThreshold = true;
        }
        else if ((position - lastSamplePosition).sqrMagnitude < 0.25f)
        {
            return;
        }

        lastSamplePosition = position;
        hits.Clear();
        if (!raycastManager.Raycast(position, hits, TrackableType.PlaneWithinPolygon))
            return;

        foreach (ARRaycastHit hit in hits)
        {
            ARPlane plane = planeManager.GetPlane(hit.trackableId);
            if (!IsFloorCandidate(plane, hit.pose.position, true))
                continue;

            pedestal.transform.position = hit.pose.position;
            previewPlaneId = hit.trackableId;
            return;
        }
    }
}
