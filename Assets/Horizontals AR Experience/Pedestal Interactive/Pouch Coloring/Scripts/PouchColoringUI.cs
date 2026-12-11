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

    //checks that all the UI pieces needed by the colouring controller are assigned
    public bool IsConfigured
    {
        get
        {
            if (canvas == null || raycaster == null || controls == null)
            {
                return false;
            }
            if (instructionText == null || feedbackText == null || confirmButton == null)
            {
                return false;
            }

            //there must be exactly 3 swatches and 3 swatch labels
            if (swatches == null || swatches.Length != 3)
            {
                return false;
            }
            if (swatchStates == null || swatchStates.Length != 3)
            {
                return false;
            }

            //every swatch slot must be filled in
            for (int i = 0; i < 3; i++)
            {
                if (swatches[i] == null || swatchStates[i] == null)
                {
                    return false;
                }
            }
            return true;
        }
    }

    //show or hide the colouring controls
    public void SetVisible(bool visible)
    {
        canvas.enabled = visible;
        raycaster.enabled = visible;

        if (visible)
        {
            controls.alpha = 1f;
        }
        else
        {
            controls.alpha = 0f;
        }
        controls.blocksRaycasts = visible;
        controls.interactable = visible;
    }

    //update the main instruction shown to the player
    public void SetInstruction(string instruction)
    {
        //only change the text if it is different
        if (instructionText.text != instruction)
        {
            instructionText.text = instruction;
        }
    }

    //show the feedback message, or hide it if the message is empty
    public void SetFeedback(string message)
    {
        feedbackText.text = message;
        feedbackText.transform.parent.gameObject.SetActive(message.Length != 0);
    }

    //turn the confirm button on or off
    public void SetConfirmEnabled(bool enabled)
    {
        confirmButton.interactable = enabled;
    }

    //update a swatch with the target's colour and whether it was customised
    public void SetSwatch(int index, PouchColorTarget target)
    {
        swatches[index].color = target.CurrentColor;

        if (target.IsCustomized)
        {
            swatchStates[index].text = "Customised";
        }
        else
        {
            swatchStates[index].text = "Ready";
        }
    }
}
