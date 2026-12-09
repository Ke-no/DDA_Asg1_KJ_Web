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

    public bool IsShowing => showing && gameObject.activeInHierarchy;
    public bool HasSubmitted => submitted;
    public CanvasGroup PanelGroup => panelGroup;
    public Button ScannedButton => scannedButton;

    private void Awake()
    {
        SetInput(false);
        panelGroup.alpha = 0f;
        scannedButton.interactable = false;
    }

    private void OnEnable()
    {
        scannedButton.onClick.AddListener(OnScannedButtonPressed);
    }

    private void OnDisable()
    {
        scannedButton.onClick.RemoveListener(OnScannedButtonPressed);
        StopFade();
        SetInput(false);
    }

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

    public void HideForTransition()
    {
        StopFade();
        showing = false;
        SetInput(false);
        scannedButton.interactable = false;
        panelGroup.alpha = 0f;
        gameObject.SetActive(false);
    }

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

    private void FinishFadeIn()
    {
        panelGroup.alpha = 1f;
        SetInput(true);
        scannedButton.interactable = true;
    }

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

    private void SetInput(bool enabled)
    {
        panelGroup.interactable = enabled;
        panelGroup.blocksRaycasts = enabled;
    }

    private void StopFade()
    {
        if (fade == null)
            return;

        StopCoroutine(fade);
        fade = null;
    }
}
