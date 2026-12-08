using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class PouchColoringUI : MonoBehaviour
{
    [SerializeField] private Canvas canvas;
    [SerializeField] private GraphicRaycaster raycaster;
    [SerializeField] private CanvasGroup controls;
    [SerializeField] private RectTransform reticle;
    [SerializeField] private Image outerRing;
    [SerializeField] private Image colourDot;
    [SerializeField] private TMP_Text instructionText;
    [SerializeField] private TMP_Text feedbackText;
    [SerializeField] private Button confirmButton;
    [SerializeField] private Image[] swatches;
    [SerializeField] private TMP_Text[] swatchStates;

    private static readonly Color Neutral = new(.93f, .90f, .82f);
    private static readonly Color TargetRing = new(.42f, .93f, .70f);

    public bool IsConfigured => canvas != null && raycaster != null && controls != null
        && reticle != null && outerRing != null && colourDot != null && instructionText != null
        && feedbackText != null && confirmButton != null && swatches?.Length == 3 && swatchStates?.Length == 3
        && swatches[0] != null && swatches[1] != null && swatches[2] != null
        && swatchStates[0] != null && swatchStates[1] != null && swatchStates[2] != null;

    public void SetVisible(bool visible)
    {
        canvas.enabled = visible;
        raycaster.enabled = visible;
        controls.alpha = visible ? 1f : 0f;
        controls.blocksRaycasts = visible;
        controls.interactable = visible;
    }

    public void AlignReticle(Vector2 screenCenter)
    {
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, screenCenter,
                null, out Vector2 point))
            reticle.anchoredPosition = point;
    }

    public void ShowAim(string instruction, Color? color, bool isPouchTarget)
    {
        instructionText.text = instruction;
        colourDot.color = color ?? Neutral;
        outerRing.color = isPouchTarget ? TargetRing : Neutral;
    }

    public void SetFeedback(string message)
    {
        feedbackText.text = message;
        feedbackText.transform.parent.gameObject.SetActive(message.Length != 0);
    }

    public void SetConfirmEnabled(bool enabled) => confirmButton.interactable = enabled;

    public void SetSwatch(int index, PouchColorTarget target)
    {
        swatches[index].color = target.CurrentColor;
        swatchStates[index].text = target.IsCustomized ? "Customised" : "Ready";
    }
}
