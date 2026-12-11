//Script that manages the redemption UI panel shown after the pouch animation finishes.

using System.Collections;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class PouchRedemptionUI : MonoBehaviour
{
    [SerializeField] private CanvasGroup panelGroup;
    [SerializeField] private Button scannedButton;
    [SerializeField] private HorizontalsExperienceEnd experienceEnd;
    [SerializeField] private AudioSource uiAudio;
    [SerializeField, Min(0f)] private float fadeDuration = .7f;

    private Coroutine fade;
    private bool showing;
    private bool submitted;

    //tells other scripts whether the redemption panel is currently visible
    public bool IsShowing
    {
        get { return showing && gameObject.activeInHierarchy; }
    }

    //tells other scripts whether the player already pressed the scanned button
    public bool HasSubmitted
    {
        get { return submitted; }
    }

    //gives access to the panel's canvas group
    public CanvasGroup PanelGroup
    {
        get { return panelGroup; }
    }

    //gives access to the button used after the pouch is scanned
    public Button ScannedButton
    {
        get { return scannedButton; }
    }

    //start with the panel hidden and not clickable
    private void Awake()
    {
        SetInput(false);
        panelGroup.alpha = 0f;
        scannedButton.interactable = false;
    }

    //listen for the scanned button while this panel is enabled
    private void OnEnable()
    {
        scannedButton.onClick.AddListener(OnScannedButtonPressed);
    }

    //stop listening and stop any fade when the panel is disabled
    private void OnDisable()
    {
        scannedButton.onClick.RemoveListener(OnScannedButtonPressed);
        StopFade();
        SetInput(false);
    }

    //open the redemption panel and fade it in
    public void Show()
    {
        StopFade();
        showing = true;
        submitted = false;
        scannedButton.interactable = false;
        panelGroup.alpha = 0f;
        SetInput(false);

        if (!gameObject.activeSelf)
        {
            gameObject.SetActive(true);
        }

        //no fade time, so show it straight away
        if (fadeDuration <= 0f)
        {
            FinishFadeIn();
            return;
        }

        fade = StartCoroutine(FadeIn());
    }

    //hide the panel straight away (no fade) when changing scenes
    public void HideForTransition()
    {
        StopFade();
        showing = false;
        SetInput(false);
        scannedButton.interactable = false;
        panelGroup.alpha = 0f;
        gameObject.SetActive(false);
    }

    //fade the panel in over the fade duration
    private IEnumerator FadeIn()
    {
        float elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            panelGroup.alpha = Mathf.SmoothStep(0f, 1f, elapsed / fadeDuration);
            yield return null;
        }

        fade = null;
        FinishFadeIn();
    }

    //finish the fade and let the player use the panel
    private void FinishFadeIn()
    {
        panelGroup.alpha = 1f;
        SetInput(true);
        scannedButton.interactable = true;
    }

    //when the scanned button is pressed, go back to the home scene
    private void OnScannedButtonPressed()
    {
        //ignore the press if the panel isn't ready or it was already pressed
        if (!showing || submitted || !panelGroup.interactable)
        {
            return;
        }

        submitted = true;
        scannedButton.interactable = false;
        SetInput(false);
        ExperienceAudio.Play(uiAudio);
        experienceEnd.ReturnToHome();

        //going home failed, so let the player press the button again
        if (!experienceEnd.IsReturning)
        {
            submitted = false;
            scannedButton.interactable = true;
            SetInput(true);
        }
    }

    //turn clicking on the panel on or off
    private void SetInput(bool enabled)
    {
        panelGroup.interactable = enabled;
        panelGroup.blocksRaycasts = enabled;
    }

    //stop the fade if one is running
    private void StopFade()
    {
        if (fade == null)
        {
            return;
        }

        StopCoroutine(fade);
        fade = null;
    }
}
