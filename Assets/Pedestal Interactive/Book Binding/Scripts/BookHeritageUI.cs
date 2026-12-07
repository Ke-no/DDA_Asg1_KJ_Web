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

    private int page;
    private Coroutine fade;
    public event Action ExitRequested;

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
        if (canvasGroup.interactable && page > 0)
            ShowPage(page - 1);
    }

    private void Next()
    {
        if (canvasGroup.interactable && page < pages.Length - 1)
            ShowPage(page + 1);
    }

    private void RequestExit()
    {
        if (!canvasGroup.interactable)
            return;
        SetInput(false);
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
        while (elapsed < fadeDuration)
        {
            yield return null;
            elapsed += Time.unscaledDeltaTime;
            canvasGroup.alpha = Mathf.SmoothStep(from, target, elapsed / fadeDuration);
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
