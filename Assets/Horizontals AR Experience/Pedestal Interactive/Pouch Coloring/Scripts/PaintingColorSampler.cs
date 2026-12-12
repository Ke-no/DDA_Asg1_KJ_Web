// Samples colours from the tracked painting so players can apply them to the pouch.

using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

[DisallowMultipleComponent]
public sealed class PaintingColorSampler : MonoBehaviour
{
    [SerializeField] private Texture2D samplingTexture;
    [SerializeField] private string referenceImageName = "Horizontals";
    [SerializeField] private Vector2 fallbackSizeMeters = new Vector2(1.4f, 1.4f);

    private ARTrackedImageManager imageManager;

    //save the AR image manager and check the texture can be read from
    public bool Initialize(ARTrackedImageManager manager)
    {
        imageManager = manager;
        return imageManager != null && samplingTexture != null && samplingTexture.isReadable;
    }

    //get the painting colour where the ray is pointing
    public bool TrySample(Ray ray, out Color color)
    {
        color = Color.white;
        if (imageManager == null || !imageManager.isActiveAndEnabled)
        {
            return false;
        }

        float closestDistance = float.PositiveInfinity;
        Vector2 closestUv = Vector2.zero;

        //check every tracked image, the manager's list handles added and removed images
        foreach (ARTrackedImage image in imageManager.trackables)
        {
            //skip images that are missing, have never been found, or are not the painting
            //"Limited" is still allowed: the painting doesn't move, so its last known position stays correct after looking away
            if (image == null || image.trackingState == TrackingState.None
                || image.referenceImage.name != referenceImageName)
            {
                continue;
            }

            //use the fallback size if the image has no size yet
            Vector2 size = image.size;
            if (size.x <= 0f || size.y <= 0f)
            {
                size = fallbackSizeMeters;
            }

            //keep the closest hit
            if (TryGetUV(ray, image.transform, size, out Vector2 uv, out float distance)
                && distance < closestDistance)
            {
                closestDistance = distance;
                closestUv = uv;
            }
        }

        //nothing was hit
        if (float.IsPositiveInfinity(closestDistance))
        {
            return false;
        }

        color = samplingTexture.GetPixelBilinear(closestUv.x, closestUv.y);
        color.a = 1f;
        return true;
    }

    //turn a ray hit on the painting into a texture position (UV) and distance
    public static bool TryGetUV(Ray ray, Transform painting, Vector2 size, out Vector2 uv, out float distance)
    {
        uv = Vector2.zero;
        distance = 0f;
        if (painting == null || size.x <= 0f || size.y <= 0f)
        {
            return false;
        }

        //check where the ray hits the flat surface of the painting
        Plane surface = new Plane(painting.up, painting.position);
        if (!surface.Raycast(ray, out distance))
        {
            return false;
        }

        Vector3 localHit = painting.InverseTransformPoint(ray.GetPoint(distance));

        // AR Foundation's simulation quad maps positive local X to U and positive Z to V.
        uv = new Vector2(localHit.x / size.x + .5f, localHit.z / size.y + .5f);

        //only count it if the hit is inside the painting
        return uv.x >= 0f && uv.x <= 1f && uv.y >= 0f && uv.y <= 1f;
    }
}
