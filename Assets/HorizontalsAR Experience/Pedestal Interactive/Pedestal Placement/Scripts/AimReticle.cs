// Handles the aiming crosshair and interaction reticle in the experience.

using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class AimReticle : MonoBehaviour
{
    [SerializeField] private Canvas canvas;
    [SerializeField] private RectTransform reticle;
    [SerializeField] private Image outerRing;
    [SerializeField] private Image colourDot;

    private static readonly Color PouchNeutral = new(.93f, .90f, .82f);
    private static readonly Color PouchTarget = new(.42f, .93f, .70f);

    // Moves and updates the reticle based on the current input state.
    public void Show(Vector2 viewportCenter, bool validTarget, bool holding, bool pouchMode, Color? colour)
    {
        canvas.enabled = true;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                (RectTransform)transform, viewportCenter, null, out Vector2 position))
            reticle.anchoredPosition = position;

        if (pouchMode)
        {
            outerRing.color = validTarget ? PouchTarget : PouchNeutral;
            colourDot.color = colour ?? PouchNeutral;
            return;
        }

        outerRing.color = new Color(1f, 1f, 1f, validTarget ? 1f : .55f);
        colourDot.color = new Color(1f, 1f, 1f, holding || validTarget ? 1f : .55f);
    }

    // Hides the reticle by disabling its canvas.
    public void Hide() => canvas.enabled = false;
}
