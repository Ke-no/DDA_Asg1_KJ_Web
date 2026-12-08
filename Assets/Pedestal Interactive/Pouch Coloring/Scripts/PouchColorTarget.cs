using UnityEngine;

[DisallowMultipleComponent]
public sealed class PouchColorTarget : MonoBehaviour
{
    [SerializeField] private MeshRenderer bodyRenderer;
    [SerializeField] private BoxCollider targetCollider;

    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private MaterialPropertyBlock properties;

    // Colour values are sRGB, the same convention used by the swatches.
    public Color CurrentColor { get; private set; } = Color.white;
    public bool IsCustomized { get; private set; }
    public bool IsConfigured => bodyRenderer != null && targetCollider != null
        && bodyRenderer.sharedMaterial != null && bodyRenderer.sharedMaterial.HasProperty(BaseColor);

    public bool Raycast(Ray ray, float maxDistance, out RaycastHit hit)
    {
        hit = default;
        return isActiveAndEnabled && targetCollider.enabled && targetCollider.Raycast(ray, out hit, maxDistance);
    }

    public void ApplyColor(Color color) => SetColor(color, true);

    public void ResetColor() => SetColor(Color.white, false);

    private void SetColor(Color color, bool customized)
    {
        color.a = 1f;
        properties ??= new MaterialPropertyBlock();
        bodyRenderer.GetPropertyBlock(properties);
        properties.SetColor(BaseColor, color);
        bodyRenderer.SetPropertyBlock(properties);
        CurrentColor = color;
        IsCustomized = customized;
    }
}
