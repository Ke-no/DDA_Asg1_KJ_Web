//Script for dimming the environment by controlling the alpha of a black plane during the horizontals animation.

using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
public class ARBackgroundDimmer : MonoBehaviour
{
    [Header("Dimming Settings")]
    [SerializeField, Range(0f, 1f)]
    private float dimAmount = 0.65f;

    [SerializeField]
    private float fadeDuration = 1f;

    private Renderer dimRenderer;
    private MaterialPropertyBlock block;

    private float currentAlpha = 0f;
    private float targetAlpha = 0f;

    private bool hasDimmed = false;

    //called when AR images are found or updated, dims once the painting is tracked
    public void OnImageDetected(ARTrackablesChangedEventArgs<ARTrackedImage> args)
    {
        //only dim once
        if (hasDimmed)
        {
            return;
        }

        foreach (ARTrackedImage image in args.added)
        {
            CheckImage(image);
        }

        foreach (ARTrackedImage image in args.updated)
        {
            CheckImage(image);
        }
    }

    //dim the background if this image is the Horizontals painting and it is being tracked
    private void CheckImage(ARTrackedImage image)
    {
        if (hasDimmed)
        {
            return;
        }

        if (image.referenceImage.name != "Horizontals")
        {
            return;
        }

        if (image.trackingState != TrackingState.Tracking)
        {
            return;
        }

        hasDimmed = true;
        Dim();
    }

    //get the renderer and start fully see-through and hidden
    private void Awake()
    {
        dimRenderer = GetComponent<Renderer>();
        block = new MaterialPropertyBlock();

        SetAlpha(0f);
        dimRenderer.enabled = false;
    }

    //slowly move the dimming towards the target amount
    private void Update()
    {
        //already at the target, nothing to do
        if (Mathf.Approximately(currentAlpha, targetAlpha))
        {
            return;
        }

        float step = Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeDuration);
        currentAlpha = Mathf.MoveTowards(currentAlpha, targetAlpha, step);

        SetAlpha(currentAlpha);

        //only show the plane while it is dimming anything
        dimRenderer.enabled = currentAlpha > 0f;
    }

    //start dimming the AR background
    public void Dim()
    {
        targetAlpha = dimAmount;
    }

    //start fading the dimming back out
    public void Restore()
    {
        targetAlpha = 0f;
    }

    //set the see-through amount of the black plane
    private void SetAlpha(float alpha)
    {
        dimRenderer.GetPropertyBlock(block);
        block.SetColor("_BaseColor", new Color(0f, 0f, 0f, alpha));
        dimRenderer.SetPropertyBlock(block);
    }
}
