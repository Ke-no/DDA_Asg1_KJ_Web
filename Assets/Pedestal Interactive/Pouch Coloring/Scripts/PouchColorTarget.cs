//Script that manages the pouch target's colour, material properties, and raycast detection for the pouch colouring experience.

using UnityEngine;


[DisallowMultipleComponent]
public sealed class PouchColorTarget : MonoBehaviour
{
    [SerializeField] private MeshRenderer bodyRenderer;
    [SerializeField] private BoxCollider targetCollider;

    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private MaterialPropertyBlock properties;

    // Stores the target's current colour using the same sRGB convention as the swatches.
    public Color CurrentColor { get; private set; } = Color.white;
    // Shows whether this target has been customised from its default white colour.
    public bool IsCustomized { get; private set; }
    // Checks whether the renderer and collider are ready to use.
    public bool IsConfigured => bodyRenderer != null && targetCollider != null
        && bodyRenderer.sharedMaterial != null && bodyRenderer.sharedMaterial.HasProperty(BaseColor);

    // Checks whether a ray hits this target within the given distance.
    public bool Raycast(Ray ray, float maxDistance, out RaycastHit hit)
    {
        hit = default;
        return isActiveAndEnabled && targetCollider.enabled && targetCollider.Raycast(ray, out hit, maxDistance);
    }

    // Applies a custom colour to this pouch target.
    public void ApplyColor(Color color) => SetColor(color, true);

    // Resets this target back to white.
    public void ResetColor() => SetColor(Color.white, false);

    // Updates the target's material properties and tracks whether it was customised.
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
