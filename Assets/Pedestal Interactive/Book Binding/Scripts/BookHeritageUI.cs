using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class BookHeritageUI : MonoBehaviour
{
    [Header("Editable pages, in reading order")]
    [SerializeField] private GameObject[] pages;
    [SerializeField] private Button previousButton;
    [SerializeField] private Button nextButton;
    [SerializeField] private TMP_Text pageIndicator;
    [SerializeField] private Button exitButton;

    [Header("Canvas fade")]
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField, Min(0f)] private float fadeDuration = .5f;

    [Header("Audio")]
    [SerializeField] private AudioSource heritageMusic;

    private AudioSource buttonSound;
    private float musicVolume;
    private bool musicStarted;
    private int page;
    private Coroutine fade;
    public event Action ExitRequested;

    public void SetButtonAudio(AudioSource source) => buttonSound = source;

    private void OnEnable()
    {
        previousButton.onClick.AddListener(Previous);
        nextButton.onClick.AddListener(Next);
        exitButton.onClick.AddListener(RequestExit);
    }

    private void OnDisable()
    {
        previousButton.onClick.RemoveListener(Previous);
        nextButton.onClick.RemoveListener(Next);
        exitButton.onClick.RemoveListener(RequestExit);
        StopFade();
        if (musicStarted && heritageMusic != null)
        {
            ExperienceAudio.Stop(heritageMusic);
            heritageMusic.volume = musicVolume;
        }
        musicStarted = false;
        SetInput(false);
        canvasGroup.alpha = 0f;
    }

    public void Show()
    {
        StopFade();
        SetInput(false);
        canvasGroup.alpha = 0f;
        ShowPage(0);
        gameObject.SetActive(true);
        if (!musicStarted && heritageMusic != null)
        {
            musicVolume = heritageMusic.volume;
            musicStarted = ExperienceAudio.Play(heritageMusic, oneShot: false);
        }
        if (fadeDuration <= 0f)
        {
            canvasGroup.alpha = 1f;
            SetInput(true);
            return;
        }
        fade = StartCoroutine(FadeTo(1f, () => SetInput(true)));
    }

    public void FadeOut(Action finished)
    {
        SetInput(false);
        StopFade();
        if (!isActiveAndEnabled || fadeDuration <= 0f)
        {
            HideImmediately();
            finished();
            return;
        }
        fade = StartCoroutine(FadeTo(0f, () =>
        {
            gameObject.SetActive(false);
            finished();
        }));
    }

    public void HideImmediately()
    {
        StopFade();
        SetInput(false);
        canvasGroup.alpha = 0f;
        ShowPage(0);
        gameObject.SetActive(false);
    }

    private void Previous()
    {
        if (!canvasGroup.interactable || page <= 0)
            return;

        ShowPage(page - 1);
        ExperienceAudio.Play(buttonSound);
    }

    private void Next()
    {
        if (!canvasGroup.interactable || page >= pages.Length - 1)
            return;

        ShowPage(page + 1);
        ExperienceAudio.Play(buttonSound);
    }

    private void RequestExit()
    {
        if (!canvasGroup.interactable)
            return;
        SetInput(false);
        ExperienceAudio.Play(buttonSound);
        ExitRequested?.Invoke();
    }

    private void ShowPage(int index)
    {
        page = Mathf.Clamp(index, 0, pages.Length - 1);
        for (int i = 0; i < pages.Length; i++)
            pages[i].SetActive(i == page);
        pageIndicator.text = $"{page + 1} / {pages.Length}";
        previousButton.interactable = page > 0;
        nextButton.interactable = page < pages.Length - 1;
    }

    private IEnumerator FadeTo(float target, Action finished)
    {
        float elapsed = 0f;
        float from = canvasGroup.alpha;
        bool fadingMusic = target == 0f && musicStarted && heritageMusic != null;
        float fromVolume = fadingMusic ? heritageMusic.volume : 0f;
        while (elapsed < fadeDuration)
        {
            yield return null;
            elapsed += Time.unscaledDeltaTime;
            canvasGroup.alpha = Mathf.SmoothStep(from, target, elapsed / fadeDuration);
            if (fadingMusic)
                heritageMusic.volume = Mathf.SmoothStep(fromVolume, 0f, elapsed / fadeDuration);
        }
        canvasGroup.alpha = target;
        fade = null;
        finished();
    }

    private void StopFade()
    {
        if (fade == null)
            return;
        StopCoroutine(fade);
        fade = null;
    }

    private void SetInput(bool enabled)
    {
        canvasGroup.interactable = enabled;
        canvasGroup.blocksRaycasts = enabled;
    }
}
