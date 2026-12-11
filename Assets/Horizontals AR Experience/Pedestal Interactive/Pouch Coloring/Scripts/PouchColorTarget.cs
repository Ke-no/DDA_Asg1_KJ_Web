//Script that manages the pouch target's colour, material properties, and raycast detection for the pouch colouring experience.

using UnityEngine;


[DisallowMultipleComponent]
public sealed class PouchColorTarget : MonoBehaviour
{
    [SerializeField] private MeshRenderer bodyRenderer;
    [SerializeField] private BoxCollider targetCollider;

    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private MaterialPropertyBlock properties;

    //the pouch's current colour (same colour format as the swatches)
    public Color CurrentColor { get; private set; } = Color.white;

    //true once the player has given this pouch a colour
    public bool IsCustomized { get; private set; }

    //checks that the renderer and collider are set up and the material has a colour
    public bool IsConfigured
    {
        get
        {
            return bodyRenderer != null && targetCollider != null
                && bodyRenderer.sharedMaterial != null && bodyRenderer.sharedMaterial.HasProperty(BaseColor);
        }
    }

    //check whether a ray hits this pouch within the given distance
    public bool Raycast(Ray ray, float maxDistance, out RaycastHit hit)
    {
        hit = new RaycastHit();
        return isActiveAndEnabled && targetCollider.enabled && targetCollider.Raycast(ray, out hit, maxDistance);
    }

    //give this pouch a custom colour
    public void ApplyColor(Color color)
    {
        SetColor(color, true);
    }

    //reset this pouch back to white
    public void ResetColor()
    {
        SetColor(Color.white, false);
    }

    //change the pouch's material colour and remember whether it was customised
    private void SetColor(Color color, bool customized)
    {
        color.a = 1f;

        if (properties == null)
        {
            properties = new MaterialPropertyBlock();
        }

        bodyRenderer.GetPropertyBlock(properties);
        properties.SetColor(BaseColor, color);
        bodyRenderer.SetPropertyBlock(properties);

        CurrentColor = color;
        IsCustomized = customized;
    }
}
