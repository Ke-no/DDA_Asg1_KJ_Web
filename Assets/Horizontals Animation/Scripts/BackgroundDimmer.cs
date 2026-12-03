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

    private void Awake()
    {
        dimRenderer = GetComponent<Renderer>();
        block = new MaterialPropertyBlock();

        SetAlpha(0f);
        dimRenderer.enabled = false;
    }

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

    public void Dim()
    {
        targetAlpha = dimAmount;
    }

    public void Restore()
    {
        targetAlpha = 0f;
    }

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
