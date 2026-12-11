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

    //other scripts listen to this to know when the player pressed exit
    public event Action ExitRequested;

    //save the audio source that plays when UI buttons are pressed
    public void SetButtonAudio(AudioSource source)
    {
        buttonSound = source;
    }

    //connect the page and exit buttons
    private void OnEnable()
    {
        previousButton.onClick.AddListener(Previous);
        nextButton.onClick.AddListener(Next);
        exitButton.onClick.AddListener(RequestExit);
    }

    //disconnect the buttons and reset the UI and music when turned off
    private void OnDisable()
    {
        previousButton.onClick.RemoveListener(Previous);
        nextButton.onClick.RemoveListener(Next);
        exitButton.onClick.RemoveListener(RequestExit);
        StopFade();

        //stop the music and put its volume back
        if (musicStarted && heritageMusic != null)
        {
            ExperienceAudio.Stop(heritageMusic);
            heritageMusic.volume = musicVolume;
        }
        musicStarted = false;
        SetInput(false);
        canvasGroup.alpha = 0f;
    }

    //open the heritage UI on the first page and fade it in
    public void Show()
    {
        StopFade();
        SetInput(false);
        canvasGroup.alpha = 0f;
        ShowPage(0);
        gameObject.SetActive(true);

        //start the background music once
        if (!musicStarted && heritageMusic != null)
        {
            musicVolume = heritageMusic.volume;
            musicStarted = ExperienceAudio.Play(heritageMusic, oneShot: false);
        }

        //no fade time, so show it straight away
        if (fadeDuration <= 0f)
        {
            canvasGroup.alpha = 1f;
            SetInput(true);
            return;
        }

        //fade in, then allow input
        fade = StartCoroutine(FadeTo(1f, () => SetInput(true)));
    }

    //fade the heritage UI out, then run "finished"
    public void FadeOut(Action finished)
    {
        SetInput(false);
        StopFade();

        //can't fade, so hide straight away
        if (!isActiveAndEnabled || fadeDuration <= 0f)
        {
            HideImmediately();
            finished();
            return;
        }

        //fade out, then turn the UI off and run "finished"
        fade = StartCoroutine(FadeTo(0f, () =>
        {
            gameObject.SetActive(false);
            finished();
        }));
    }

    //hide the heritage UI straight away and go back to the first page
    public void HideImmediately()
    {
        StopFade();
        SetInput(false);
        canvasGroup.alpha = 0f;
        ShowPage(0);
        gameObject.SetActive(false);
    }

    //go to the previous page
    private void Previous()
    {
        if (!canvasGroup.interactable || page <= 0)
        {
            return;
        }

        ShowPage(page - 1);
        ExperienceAudio.Play(buttonSound);
    }

    //go to the next page
    private void Next()
    {
        if (!canvasGroup.interactable || page >= pages.Length - 1)
        {
            return;
        }

        ShowPage(page + 1);
        ExperienceAudio.Play(buttonSound);
    }

    //stop input and tell other scripts the player wants to exit
    private void RequestExit()
    {
        if (!canvasGroup.interactable)
        {
            return;
        }

        SetInput(false);
        ExperienceAudio.Play(buttonSound);

        if (ExitRequested != null)
        {
            ExitRequested();
        }
    }

    //show one page and update the page number and buttons
    private void ShowPage(int index)
    {
        page = Mathf.Clamp(index, 0, pages.Length - 1);

        //only the chosen page is turned on
        for (int i = 0; i < pages.Length; i++)
        {
            pages[i].SetActive(i == page);
        }

        pageIndicator.text = $"{page + 1} / {pages.Length}";
        previousButton.interactable = page > 0;
        nextButton.interactable = page < pages.Length - 1;
    }

    //smoothly fade the canvas, and fade the music out too when hiding
    private IEnumerator FadeTo(float target, Action finished)
    {
        float elapsed = 0f;
        float from = canvasGroup.alpha;

        //only fade the music when fading out and the music is playing
        bool fadingMusic = target == 0f && musicStarted && heritageMusic != null;
        float fromVolume = 0f;
        if (fadingMusic)
        {
            fromVolume = heritageMusic.volume;
        }

        while (elapsed < fadeDuration)
        {
            yield return null;
            elapsed += Time.unscaledDeltaTime;
            canvasGroup.alpha = Mathf.SmoothStep(from, target, elapsed / fadeDuration);
            if (fadingMusic)
            {
                heritageMusic.volume = Mathf.SmoothStep(fromVolume, 0f, elapsed / fadeDuration);
            }
        }

        canvasGroup.alpha = target;
        fade = null;
        finished();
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

    //turn clicking on the canvas on or off
    private void SetInput(bool enabled)
    {
        canvasGroup.interactable = enabled;
        canvasGroup.blocksRaycasts = enabled;
    }
}
