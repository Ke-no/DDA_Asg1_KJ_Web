//Script for spawning and placing the pedestal in the AR scene. This script handles the placement of the pedestal on a detected floor plane, searching for a valid position and confirming the placement with an AR anchor.

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

public sealed class PedestalPlacementSpawner : MonoBehaviour
{
    public enum ConfirmationResult { Confirmed, InvalidPosition, AnchorFailed, Cancelled }

    [Header("Scene References")]
    [SerializeField] private ARSession arSession;
    [SerializeField] private Camera arCamera;
    [SerializeField] private ARPlaneManager planeManager;
    [SerializeField] private ARRaycastManager raycastManager;
    [SerializeField] private ARAnchorManager anchorManager;
    [SerializeField] private PedestalController pedestalPrefab;

    [Header("Floor Search")]
    [SerializeField, Min(0.2f)] private float spawnDistance = 1.3f;
    [SerializeField, Min(0.05f)] private float searchStep = 0.35f;
    [SerializeField, Min(0.05f)] private float minimumCameraHeight = 0.65f;
    [SerializeField, Min(0.1f)] private float maximumCameraHeight = 2.2f;
    [SerializeField, Min(0.1f)] private float minimumPlaneDimension = 0.8f;
    [SerializeField, Min(0.05f)] private float footprintRadius = 0.28f;
    [SerializeField, Min(0.01f)] private float floorHeightTolerance = 0.2f;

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

    // Exposes the pedestal preview or confirmed instance.
    public PedestalController Pedestal => pedestal;
    // Returns the rotation used for the current placement.
    public Quaternion PlacementRotation => placementRotation;
    // Exposes the anchor that keeps the confirmed placement in place.
    public ARAnchor ConfirmedAnchor => anchor;
    // Reports whether the current pedestal placement has been confirmed.
    public bool IsConfirmed => confirmed;
    // Reports whether the Editor-only anchor bypass was used.
    public bool UsedEditorAnchorBypass { get; private set; }
    // Checks whether the AR tracking components are ready to search for a floor.
    public bool CanTrackFloor => isActiveAndEnabled && ARSession.state == ARSessionState.SessionTracking
        && arSession != null && arSession.isActiveAndEnabled
        && arCamera != null && arCamera.isActiveAndEnabled
        && planeManager != null && planeManager.isActiveAndEnabled
        && planeManager.subsystem != null && planeManager.subsystem.running
        && raycastManager != null && raycastManager.isActiveAndEnabled;

    // Checks whether the anchor manager can create an anchor.
    private bool CanCreateAnchor => anchorManager != null && anchorManager.isActiveAndEnabled
        && anchorManager.subsystem != null && anchorManager.subsystem.running;

    // Keeps the placement heading aligned with the camera's latest horizontal direction.
    private void Update()
    {
        if (CanTrackFloor)
        {
            Vector3 horizontal = Vector3.ProjectOnPlane(arCamera.transform.forward, Vector3.up);
            if (horizontal.sqrMagnitude >= 0.01f)
                lastHeading = horizontal.normalized;
        }
    }

    // Keeps the pedestal aligned with its placement rotation while tracking refines the anchor.
    private void LateUpdate()
    {
        // Follow anchor position refinements while keeping the display aligned to the painting.
        if (anchor != null && pedestal != null)
            pedestal.transform.rotation = placementRotation;
    }

    // Clears the preview and anchor when the spawner is disabled.
    private void OnDisable() => ReleasePlacement();

    // Searches nearby floor planes and creates a pedestal preview at the best position.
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

    // Enables or disables moving the current pedestal preview.
    public void SetMoveMode(bool enabled) => moveMode = enabled;

    // Validates the preview and anchors it when placement is confirmed.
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

    // Removes the current preview and releases any anchor owned by this spawner.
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

    // Removes an anchor through AR Foundation or destroys it during provider teardown.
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

    // Checks whether the pedestal preview is still valid on its tracked floor plane.
    private bool IsPreviewStillValid()
    {
        if (!CanTrackFloor || pedestal == null)
            return false;

        ARPlane plane = planeManager.GetPlane(previewPlaneId);
        Vector3 position = pedestal.transform.position;
        return IsFloorCandidate(plane, position, true)
            && Mathf.Abs(plane.transform.InverseTransformPoint(position).y) <= ConfirmHeightTolerance;
    }

    // Checks a plane's tracking, height, size, and boundary against placement requirements.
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

    // Tests the ray against floor planes and optionally moves the pedestal preview.
    public bool AimMove(Ray ray, bool move)
    {
        if (!moveMode || pedestal == null || confirmed || anchorPending || !CanTrackFloor)
            return false;

        hits.Clear();
        if (!raycastManager.Raycast(ray, hits, TrackableType.PlaneWithinPolygon))
            return false;

        foreach (ARRaycastHit hit in hits)
        {
            ARPlane plane = planeManager.GetPlane(hit.trackableId);
            if (!IsFloorCandidate(plane, hit.pose.position, true))
                continue;

            if (move)
            {
                pedestal.transform.position = hit.pose.position;
                previewPlaneId = hit.trackableId;
            }
            return true;
        }
        return false;
    }
}
