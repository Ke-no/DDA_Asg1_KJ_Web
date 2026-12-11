//Script for managing the heritage book UI, page navigation, fade in and out transitions as well as bg music. This script also handles the exit request event when the user presses the exit button.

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

    // Stores the audio source used when UI buttons are pressed.
    public void SetButtonAudio(AudioSource source) => buttonSound = source;

    // Connects navigation and exit buttons to their handlers.
    private void OnEnable()
    {
        previousButton.onClick.AddListener(Previous);
        nextButton.onClick.AddListener(Next);
        exitButton.onClick.AddListener(RequestExit);
    }

    // Disconnects button handlers and restores the UI and music state when disabled.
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

    // Opens the heritage UI at its first page and starts the fade-in.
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

    // Fades the heritage UI out, then runs the supplied completion callback.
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

    // Immediately hides the heritage UI and resets it to the first page.
    public void HideImmediately()
    {
        StopFade();
        SetInput(false);
        canvasGroup.alpha = 0f;
        ShowPage(0);
        gameObject.SetActive(false);
    }

    // Moves to the previous page and plays the button sound.
    private void Previous()
    {
        if (!canvasGroup.interactable || page <= 0)
            return;

        ShowPage(page - 1);
        ExperienceAudio.Play(buttonSound);
    }

    // Moves to the next page and plays the button sound.
    private void Next()
    {
        if (!canvasGroup.interactable || page >= pages.Length - 1)
            return;

        ShowPage(page + 1);
        ExperienceAudio.Play(buttonSound);
    }

    // Stops further input and requests that the heritage view close.
    private void RequestExit()
    {
        if (!canvasGroup.interactable)
            return;
        SetInput(false);
        ExperienceAudio.Play(buttonSound);
        ExitRequested?.Invoke();
    }

    // Displays the requested page and updates navigation controls.
    private void ShowPage(int index)
    {
        page = Mathf.Clamp(index, 0, pages.Length - 1);
        for (int i = 0; i < pages.Length; i++)
            pages[i].SetActive(i == page);
        pageIndicator.text = $"{page + 1} / {pages.Length}";
        previousButton.interactable = page > 0;
        nextButton.interactable = page < pages.Length - 1;
    }

    // Smoothly fades the canvas and optionally its background music.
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

    // Stops any active canvas fade coroutine.
    private void StopFade()
    {
        if (fade == null)
            return;
        StopCoroutine(fade);
        fade = null;
    }

    // Enables or disables interaction and raycast handling for the canvas.
    private void SetInput(bool enabled)
    {
        canvasGroup.interactable = enabled;
        canvasGroup.blocksRaycasts = enabled;
    }
}
