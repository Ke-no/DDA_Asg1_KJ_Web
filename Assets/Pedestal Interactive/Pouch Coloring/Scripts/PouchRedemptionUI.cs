//Script that manages the redemption UI panel shown after the pouch animation finishes.

using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// Handles the panel shown after the pouch gets redeemed.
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

    // Tells other scripts whether the redemption panel is currently visible.
    public bool IsShowing => showing && gameObject.activeInHierarchy;
    // Tells other scripts whether the player already submitted the redemption.
    public bool HasSubmitted => submitted;
    // Gives access to the panel's canvas group.
    public CanvasGroup PanelGroup => panelGroup;
    // Gives access to the button used after the pouch is scanned.
    public Button ScannedButton => scannedButton;

    // Sets up the hidden, non-interactive panel state.
    private void Awake()
    {
        SetInput(false);
        panelGroup.alpha = 0f;
        scannedButton.interactable = false;
    }

    // Makes sure the scanned button responds while this panel is enabled.
    private void OnEnable()
    {
        scannedButton.onClick.AddListener(OnScannedButtonPressed);
    }

    // Cleans up listeners and stops any fade when the panel is disabled.
    private void OnDisable()
    {
        scannedButton.onClick.RemoveListener(OnScannedButtonPressed);
        StopFade();
        SetInput(false);
    }

    // Opens the redemption panel and fades it in.
    public void Show()
    {
        StopFade();
        showing = true;
        submitted = false;
        scannedButton.interactable = false;
        panelGroup.alpha = 0f;
        SetInput(false);

        if (!gameObject.activeSelf)
            gameObject.SetActive(true);

        if (fadeDuration <= 0f)
        {
            FinishFadeIn();
            return;
        }

        fade = StartCoroutine(FadeIn());
    }

    // Hides the panel without a fade during the scene transition.
    public void HideForTransition()
    {
        StopFade();
        showing = false;
        SetInput(false);
        scannedButton.interactable = false;
        panelGroup.alpha = 0f;
        gameObject.SetActive(false);
    }

    // Fades the panel in over the configured duration.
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

    // Finishes the fade and enables the redemption controls.
    private void FinishFadeIn()
    {
        panelGroup.alpha = 1f;
        SetInput(true);
        scannedButton.interactable = true;
    }

    // Handles the scanned button and starts the return to the home scene.
    private void OnScannedButtonPressed()
    {
        if (!showing || submitted || !panelGroup.interactable)
            return;

        submitted = true;
        scannedButton.interactable = false;
        SetInput(false);
        ExperienceAudio.Play(uiAudio);
        experienceEnd.ReturnToHome();

        if (!experienceEnd.IsReturning)
        {
            submitted = false;
            scannedButton.interactable = true;
            SetInput(true);
        }
    }

    // Toggles whether the panel accepts pointer input.
    private void SetInput(bool enabled)
    {
        panelGroup.interactable = enabled;
        panelGroup.blocksRaycasts = enabled;
    }

    // Stops the current fade coroutine, if one is running.
    private void StopFade()
    {
        if (fade == null)
            return;

        StopCoroutine(fade);
        fade = null;
    }
}
