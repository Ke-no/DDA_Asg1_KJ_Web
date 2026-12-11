//Script for spawning and placing the pedestal in the AR scene. This script handles the placement of the pedestal on a detected floor plane, searching for a valid position and confirming the placement with an AR anchor.

using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

public sealed class PedestalPlacementSpawner : MonoBehaviour
{
    //the possible results of confirming the placement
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

    //spots around the target to check for floor (centre first)
    private static readonly Vector2[] SearchOffsets =
    {
        Vector2.zero,
        new Vector2(-1f, 0f),
        new Vector2(1f, 0f),
        new Vector2(0f, -1f),
        new Vector2(0f, 1f),
        new Vector2(-1f, 1f),
        new Vector2(1f, 1f)
    };

    private const float ConfirmHeightTolerance = 0.06f;
    private readonly List<ARRaycastHit> hits = new List<ARRaycastHit>(16);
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

    //the pedestal preview or the confirmed pedestal
    public PedestalController Pedestal
    {
        get { return pedestal; }
    }

    //the rotation used for the current placement
    public Quaternion PlacementRotation
    {
        get { return placementRotation; }
    }

    //the anchor that keeps the confirmed pedestal in place
    public ARAnchor ConfirmedAnchor
    {
        get { return anchor; }
    }

    //true once the pedestal placement has been confirmed
    public bool IsConfirmed
    {
        get { return confirmed; }
    }

    //true if the editor-only anchor bypass was used
    public bool UsedEditorAnchorBypass { get; private set; }

    //true when the AR parts needed to find a floor are all ready
    public bool CanTrackFloor
    {
        get
        {
            return isActiveAndEnabled && ARSession.state == ARSessionState.SessionTracking
                && arSession != null && arSession.isActiveAndEnabled
                && arCamera != null && arCamera.isActiveAndEnabled
                && planeManager != null && planeManager.isActiveAndEnabled
                && planeManager.subsystem != null && planeManager.subsystem.running
                && raycastManager != null && raycastManager.isActiveAndEnabled;
        }
    }

    //true when the anchor manager is ready to create an anchor
    private bool CanCreateAnchor
    {
        get
        {
            return anchorManager != null && anchorManager.isActiveAndEnabled
                && anchorManager.subsystem != null && anchorManager.subsystem.running;
        }
    }

    //remember the direction the camera is facing (flat, ignoring up and down)
    private void Update()
    {
        if (CanTrackFloor)
        {
            Vector3 horizontal = Vector3.ProjectOnPlane(arCamera.transform.forward, Vector3.up);
            if (horizontal.sqrMagnitude >= 0.01f)
            {
                lastHeading = horizontal.normalized;
            }
        }
    }

    //keep the pedestal facing the painting while the anchor position updates
    private void LateUpdate()
    {
        // Follow anchor position refinements while keeping the display aligned to the painting.
        if (anchor != null && pedestal != null)
        {
            pedestal.transform.rotation = placementRotation;
        }
    }

    //remove the pedestal and anchor when turned off
    private void OnDisable()
    {
        ReleasePlacement();
    }

    //search the floor in front of the camera and spawn a pedestal preview at the best spot
    public bool TrySpawnPreview(Quaternion paintingRotation)
    {
        if (!CanTrackFloor || pedestalPrefab == null || pedestal != null || anchorPending
            || lastHeading.sqrMagnitude < 0.5f)
        {
            return false;
        }

        Vector3 cameraPosition = arCamera.transform.position;
        Vector3 target = cameraPosition + lastHeading * spawnDistance;
        Vector3 right = Vector3.Cross(Vector3.up, lastHeading);
        float bestScore = float.PositiveInfinity;
        Vector3 bestPosition = Vector3.zero;
        ARPlane bestPlane = null;

        foreach (Vector2 offset in SearchOffsets)
        {
            //shoot a ray straight down at this spot
            Vector3 origin = target + (right * offset.x + lastHeading * offset.y) * searchStep;
            hits.Clear();
            if (!raycastManager.Raycast(new Ray(origin, Vector3.down), hits, TrackableType.PlaneWithinPolygon))
            {
                continue;
            }

            foreach (ARRaycastHit hit in hits)
            {
                Vector3 position = hit.pose.position;
                ARPlane plane = planeManager.GetPlane(hit.trackableId);
                if (!IsFloorCandidate(plane, position, false))
                {
                    continue;
                }

                // ARCore and Simulation return unclassified planes. Among those, prefer lower surfaces.
                //lower score is better
                float score = offset.sqrMagnitude * 0.18f + position.y - cameraPosition.y;
                if ((plane.classifications & PlaneClassifications.Floor) != 0)
                {
                    score -= 4f;
                }
                if (score >= bestScore)
                {
                    continue;
                }

                bestScore = score;
                bestPosition = position;
                bestPlane = plane;
            }
        }

        if (bestPlane == null)
        {
            return false;
        }

        placementRotation = paintingRotation;
        pedestal = Instantiate(pedestalPrefab, bestPosition, placementRotation);
        previewPlaneId = bestPlane.trackableId;
        originalFloorY = bestPosition.y;
        return true;
    }

    //turn moving the pedestal preview on or off
    public void SetMoveMode(bool enabled)
    {
        moveMode = enabled;
    }

    //check the preview is still valid, then anchor it in place
    public async Awaitable<ConfirmationResult> ConfirmAsync()
    {
        if (pedestal == null || confirmed || anchorPending)
        {
            return ConfirmationResult.Cancelled;
        }

        SetMoveMode(false);
        if (!IsPreviewStillValid())
        {
            return ConfirmationResult.InvalidPosition;
        }

        PedestalController preview = pedestal;
        Pose pose = new Pose(preview.transform.position, placementRotation);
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
        {
            return ConfirmationResult.AnchorFailed;
        }

        //remember this request, in case the placement is released while waiting
        ARAnchorManager requestManager = anchorManager;
        int version = placementVersion;
        anchorPending = true;
        try
        {
            Result<ARAnchor> result = await requestManager.TryAddAnchorAsync(pose);
            ARAnchor created = null;
            if (result.status.IsSuccess())
            {
                created = result.value;
            }

            //the placement was released or the pedestal removed while waiting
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

            //the floor changed while waiting
            if (!IsPreviewStillValid())
            {
                RemoveOwnedAnchor(requestManager, created);
                return ConfirmationResult.InvalidPosition;
            }

            //attach the pedestal to the anchor
            preview.transform.SetParent(created.transform, true);
            anchor = created;
            confirmed = true;
            return ConfirmationResult.Confirmed;
        }
        catch (Exception exception)
        {
            if (this == null || version != placementVersion)
            {
                return ConfirmationResult.Cancelled;
            }

            Debug.LogWarning($"[Pedestal placement] Anchor request failed: {exception.Message}", this);
            return ConfirmationResult.AnchorFailed;
        }
        finally
        {
            anchorPending = false;
        }
    }

    //remove the pedestal preview and the anchor this script made
    public void ReleasePlacement()
    {
        //any anchor request still waiting will see this and cancel
        placementVersion++;
        SetMoveMode(false);
        if (pedestal != null)
        {
            Destroy(pedestal.gameObject);
        }
        pedestal = null;
        RemoveOwnedAnchor(anchorManager, anchor);
        anchor = null;
        confirmed = false;
        UsedEditorAnchorBypass = false;
    }

    //remove an anchor through AR Foundation, or destroy it if that isn't possible
    private static void RemoveOwnedAnchor(ARAnchorManager manager, ARAnchor ownedAnchor)
    {
        if (ownedAnchor == null)
        {
            return;
        }

        if (manager != null && manager.isActiveAndEnabled && manager.subsystem != null
            && manager.subsystem.running && manager.TryRemoveAnchor(ownedAnchor))
        {
            return;
        }

        // Destroy only the anchor returned by our request, including during provider teardown.
        Destroy(ownedAnchor.gameObject);
    }

    //check the pedestal preview is still on its tracked floor
    private bool IsPreviewStillValid()
    {
        if (!CanTrackFloor || pedestal == null)
        {
            return false;
        }

        ARPlane plane = planeManager.GetPlane(previewPlaneId);
        Vector3 position = pedestal.transform.position;
        return IsFloorCandidate(plane, position, true)
            && Mathf.Abs(plane.transform.InverseTransformPoint(position).y) <= ConfirmHeightTolerance;
    }

    //check a plane is a good floor for the pedestal: tracked, right height, big enough, and the pedestal fits inside it
    private bool IsFloorCandidate(ARPlane plane, Vector3 position, bool constrainHeight)
    {
        //must be a tracked, flat, upward facing plane
        if (plane == null || plane.subsumedBy != null || plane.trackingState != TrackingState.Tracking
            || plane.alignment != PlaneAlignment.HorizontalUp)
        {
            return false;
        }

        //must be a floor, or not classified at all
        PlaneClassifications classification = plane.classifications;
        if (classification != PlaneClassifications.None && (classification & PlaneClassifications.Floor) == 0)
        {
            return false;
        }

        if (constrainHeight)
        {
            //must stay close to the floor height it was first placed on
            if (Mathf.Abs(position.y - originalFloorY) > floorHeightTolerance)
            {
                return false;
            }
        }
        else
        {
            //the camera must be a normal standing height above it
            float cameraHeight = arCamera.transform.position.y - position.y;
            if (cameraHeight < minimumCameraHeight || cameraHeight > maximumCameraHeight)
            {
                return false;
            }
        }

        //the plane must be big enough
        Vector3 scale = plane.transform.lossyScale;
        float smallerScale = Mathf.Min(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
        if (smallerScale < 0.001f || plane.size.x * Mathf.Abs(scale.x) < minimumPlaneDimension
            || plane.size.y * Mathf.Abs(scale.z) < minimumPlaneDimension)
        {
            return false;
        }

        NativeArray<Vector2> boundary = plane.boundary;
        if (!boundary.IsCreated || boundary.Length < 3)
        {
            return false;
        }

        //check the pedestal's circle fits inside the plane's outline
        Vector3 local = plane.transform.InverseTransformPoint(position);
        Vector2 centre = new Vector2(local.x, local.z);
        float radius = footprintRadius / smallerScale;
        bool inside = false;

        //go through each edge of the outline (from the previous point to this point)
        int previous = boundary.Length - 1;
        for (int i = 0; i < boundary.Length; i++)
        {
            Vector2 a = boundary[previous];
            Vector2 b = boundary[i];
            Vector2 edge = b - a;
            float edgeLengthSq = edge.sqrMagnitude;

            //skip edges with no length
            if (edgeLengthSq > 0.00000001f)
            {
                // A clearance circle encloses the entire square footprint at any yaw.
                //the pedestal is too close to this edge
                float t = Mathf.Clamp01(Vector2.Dot(centre - a, edge) / edgeLengthSq);
                if ((centre - (a + t * edge)).sqrMagnitude < radius * radius)
                {
                    return false;
                }

                //count edge crossings to find out if the centre is inside the outline
                if ((a.y > centre.y) != (b.y > centre.y)
                    && centre.x < a.x + (centre.y - a.y) * edge.x / edge.y)
                {
                    inside = !inside;
                }
            }

            previous = i;
        }
        return inside;
    }

    //check if the ray hits a valid floor, and move the pedestal preview there if "move" is true
    public bool AimMove(Ray ray, bool move)
    {
        if (!moveMode || pedestal == null || confirmed || anchorPending || !CanTrackFloor)
        {
            return false;
        }

        hits.Clear();
        if (!raycastManager.Raycast(ray, hits, TrackableType.PlaneWithinPolygon))
        {
            return false;
        }

        foreach (ARRaycastHit hit in hits)
        {
            ARPlane plane = planeManager.GetPlane(hit.trackableId);
            if (!IsFloorCandidate(plane, hit.pose.position, true))
            {
                continue;
            }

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
