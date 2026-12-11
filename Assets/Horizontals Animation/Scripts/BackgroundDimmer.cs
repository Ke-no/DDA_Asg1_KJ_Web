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

    // Checks newly detected or updated AR images and dims once the target image is tracked.
    public void OnImageDetected(
        ARTrackablesChangedEventArgs<ARTrackedImage> args)
    {
        if (hasDimmed)
            return;

        foreach (var image in args.added)
            CheckImage(image);

        foreach (var image in args.updated)
            CheckImage(image);
    }

    // Dims the background when the Horizontals reference image is actively tracked.
    private void CheckImage(ARTrackedImage image)
    {
        if (hasDimmed)
            return;

        if (image.referenceImage.name != "Horizontals")
            return;

        if (image.trackingState != TrackingState.Tracking)
            return;

        hasDimmed = true;
        Dim();
    }

    // Initializes the dimming renderer and starts with it fully hidden.
    private void Awake()
    {
        dimRenderer = GetComponent<Renderer>();
        block = new MaterialPropertyBlock();

        SetAlpha(0f);
        dimRenderer.enabled = false;
    }

    // Gradually moves the dimming overlay toward its target opacity.
    private void Update()
    {
        if (Mathf.Approximately(currentAlpha, targetAlpha))
            return;

        currentAlpha = Mathf.MoveTowards(
            currentAlpha,
            targetAlpha,
            Time.unscaledDeltaTime /
            Mathf.Max(0.01f, fadeDuration)
        );

        SetAlpha(currentAlpha);

        dimRenderer.enabled = currentAlpha > 0f;
    }

    // Begins dimming the AR background to the configured amount.
    public void Dim()
    {
        targetAlpha = dimAmount;
    }

    // Begins fading the background dimmer back to fully transparent.
    public void Restore()
    {
        targetAlpha = 0f;
    }

    // Updates the dimmer material color with the supplied alpha value.
    private void SetAlpha(float alpha)
    {
        dimRenderer.GetPropertyBlock(block);

        block.SetColor(
            "_BaseColor",
            new Color(0f, 0f, 0f, alpha)
        );

        dimRenderer.SetPropertyBlock(block);
    }
}
