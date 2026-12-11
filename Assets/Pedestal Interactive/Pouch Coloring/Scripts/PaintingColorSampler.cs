// Samples colours from the tracked painting so players can apply them to the pouch.

using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

// Reads colours from the tracked painting so players can apply them to the pouch.
[DisallowMultipleComponent]
public sealed class PaintingColorSampler : MonoBehaviour
{
    [SerializeField] private Texture2D samplingTexture;
    [SerializeField] private string referenceImageName = "Horizontals";
    [SerializeField] private Vector2 fallbackSizeMeters = new(1.4f, 1.4f);

    private ARTrackedImageManager imageManager;

    // Checks that the sampler has a working texture and AR image manager.
    public bool Initialize(ARTrackedImageManager manager)
    {
        imageManager = manager;
        return imageManager != null && samplingTexture != null && samplingTexture.isReadable;
    }

    // Samples the painting colour that matches the supplied ray.
    public bool TrySample(Ray ray, out Color color)
    {
        color = Color.white;
        if (imageManager == null || !imageManager.isActiveAndEnabled)
            return false;

        float closestDistance = float.PositiveInfinity;
        Vector2 closestUv = default;
        // The manager's current collection handles added and removed images.
        foreach (ARTrackedImage image in imageManager.trackables)
        {
            if (image == null || image.trackingState != TrackingState.Tracking
                || image.referenceImage.name != referenceImageName)
                continue;

            Vector2 size = image.size;
            if (size.x <= 0f || size.y <= 0f)
                size = fallbackSizeMeters;
            if (TryGetUV(ray, image.transform, size, out Vector2 uv, out float distance)
                && distance < closestDistance)
            {
                closestDistance = distance;
                closestUv = uv;
            }
        }

        if (float.IsPositiveInfinity(closestDistance))
            return false;

        color = samplingTexture.GetPixelBilinear(closestUv.x, closestUv.y);
        color.a = 1f;
        return true;
    }

    // Converts a ray hit on the painting into a texture UV and distance.
    public static bool TryGetUV(Ray ray, Transform painting, Vector2 size, out Vector2 uv, out float distance)
    {
        uv = default;
        distance = 0f;
        if (painting == null || size.x <= 0f || size.y <= 0f)
            return false;

        var surface = new Plane(painting.up, painting.position);
        if (!surface.Raycast(ray, out distance))
            return false;

        Vector3 localHit = painting.InverseTransformPoint(ray.GetPoint(distance));
        // AR Foundation's simulation quad maps positive local X to U and positive Z to V.
        uv = new Vector2(localHit.x / size.x + .5f, localHit.z / size.y + .5f);
        return uv.x >= 0f && uv.x <= 1f && uv.y >= 0f && uv.y <= 1f;
    }
}
