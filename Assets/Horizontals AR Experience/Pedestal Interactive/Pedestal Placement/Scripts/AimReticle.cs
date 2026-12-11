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

    //reticle colours used during the pouch colouring part
    private static readonly Color PouchNeutral = new Color(.93f, .90f, .82f);
    private static readonly Color PouchTarget = new Color(.42f, .93f, .70f);

    //move the reticle and update its colours based on what the player is doing
    public void Show(Vector2 viewportCenter, bool validTarget, bool holding, bool pouchMode, Color? colour)
    {
        canvas.enabled = true;

        //move the reticle to the aim position on the screen
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                (RectTransform)transform, viewportCenter, null, out Vector2 position))
        {
            reticle.anchoredPosition = position;
        }

        if (pouchMode)
        {
            //green ring when aiming at a pouch, otherwise neutral
            if (validTarget)
            {
                outerRing.color = PouchTarget;
            }
            else
            {
                outerRing.color = PouchNeutral;
            }

            //show the held colour in the dot, otherwise neutral
            if (colour.HasValue)
            {
                colourDot.color = colour.Value;
            }
            else
            {
                colourDot.color = PouchNeutral;
            }
            return;
        }

        //white reticle that is faded when there is nothing to interact with
        float ringAlpha = .55f;
        if (validTarget)
        {
            ringAlpha = 1f;
        }

        float dotAlpha = .55f;
        if (holding || validTarget)
        {
            dotAlpha = 1f;
        }

        outerRing.color = new Color(1f, 1f, 1f, ringAlpha);
        colourDot.color = new Color(1f, 1f, 1f, dotAlpha);
    }

    //hide the reticle by turning off its canvas
    public void Hide()
    {
        canvas.enabled = false;
    }
}
