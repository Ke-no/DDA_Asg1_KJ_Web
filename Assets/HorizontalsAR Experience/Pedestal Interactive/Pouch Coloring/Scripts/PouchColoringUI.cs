//Script that manages the UI that pops up during the pouch colour experience, including the dynamic instruction text and colour swatches.

using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class PouchColoringUI : MonoBehaviour
{
    [SerializeField] private Canvas canvas;
    [SerializeField] private GraphicRaycaster raycaster;
    [SerializeField] private CanvasGroup controls;
    [SerializeField] private TMP_Text instructionText;
    [SerializeField] private TMP_Text feedbackText;
    [SerializeField] private Button confirmButton;
    [SerializeField] private Image[] swatches;
    [SerializeField] private TMP_Text[] swatchStates;

    // Checks that all the UI pieces needed by the colouring controller are assigned.
    public bool IsConfigured => canvas != null && raycaster != null && controls != null
        && instructionText != null
        && feedbackText != null && confirmButton != null && swatches?.Length == 3 && swatchStates?.Length == 3
        && swatches[0] != null && swatches[1] != null && swatches[2] != null
        && swatchStates[0] != null && swatchStates[1] != null && swatchStates[2] != null;

    // Shows or hides the colouring controls.
    public void SetVisible(bool visible)
    {
        canvas.enabled = visible;
        raycaster.enabled = visible;
        controls.alpha = visible ? 1f : 0f;
        controls.blocksRaycasts = visible;
        controls.interactable = visible;
    }

    // Updates the main instruction shown to the player.
    public void SetInstruction(string instruction)
    {
        if (instructionText.text != instruction)
            instructionText.text = instruction;
    }

    // Shows or hides feedback based on the message supplied.
    public void SetFeedback(string message)
    {
        feedbackText.text = message;
        feedbackText.transform.parent.gameObject.SetActive(message.Length != 0);
    }

    // Enables or disables the confirm button.
    public void SetConfirmEnabled(bool enabled) => confirmButton.interactable = enabled;

    // Updates a swatch with the target's colour and current state.
    public void SetSwatch(int index, PouchColorTarget target)
    {
        swatches[index].color = target.CurrentColor;
        swatchStates[index].text = target.IsCustomized ? "Customised" : "Ready";
    }
}
