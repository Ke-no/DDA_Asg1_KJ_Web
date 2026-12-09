using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public sealed class HorizontalsExperienceEnd : MonoBehaviour
{
    [SerializeField] private CanvasGroup fadeOverlay;
    [SerializeField, Min(.01f)] private float fadeDuration = .85f;
    [SerializeField] private string homepageScene = "Assets/Scenes/StartScreenScene.unity";
    [SerializeField] private GameObject blackScreen;
    [SerializeField] private PouchRedemptionUI redemptionUI;
    [SerializeField] private ExperienceAimInput aimInput;

    private readonly List<(AudioSource source, float volume)> playingAudio = new();
    private bool animationFinished;
    private bool returning;

    public bool IsReturning => returning;

    public void OnPouchAnimationFinished()
    {
        if (animationFinished)
            return;

        animationFinished = true;
        if (aimInput != null)
            aimInput.DisableForShowcase();
        ShowRedemption();
    }

    public void ReturnToHome()
    {
        if (!animationFinished || returning || !isActiveAndEnabled)
            return;

        int sceneIndex = SceneUtility.GetBuildIndexByScenePath(homepageScene);
        if (!Application.CanStreamedLevelBeLoaded(sceneIndex))
        {
            Debug.LogWarning($"The homepage scene is not loadable: {homepageScene}", this);
            return;
        }

        if (fadeOverlay == null)
        {
            Debug.LogError("Assign the homepage transition CanvasGroup.", this);
            return;
        }

        returning = true;
        redemptionUI?.HideForTransition();
        if (blackScreen != null)
        {
            blackScreen.SetActive(true);
            blackScreen.transform.SetAsLastSibling();
        }
        fadeOverlay.alpha = 0f;
        fadeOverlay.interactable = false;
        fadeOverlay.blocksRaycasts = false;
        StartCoroutine(FadeAndLoad(sceneIndex));
    }

    private IEnumerator FadeAndLoad(int sceneIndex)
    {
        // Only sources owned by the departing scene participate in the fade.
        foreach (GameObject root in gameObject.scene.GetRootGameObjects())
        {
            foreach (AudioSource source in root.GetComponentsInChildren<AudioSource>())
                if (source.isPlaying)
                    playingAudio.Add((source, source.volume));
        }

        fadeOverlay.blocksRaycasts = true;
        yield return Fade(0f, 1f);

        AsyncOperation load = null;
        try
        {
            load = SceneManager.LoadSceneAsync(sceneIndex, LoadSceneMode.Single);
        }
        catch (Exception error)
        {
            Debug.LogWarning($"Could not load the homepage: {error.Message}", this);
        }

        if (load != null)
        {
            yield return load;
            yield break;
        }

        yield return Fade(1f, 0f);
        RestoreOverlay();
        if (animationFinished && isActiveAndEnabled)
            ShowRedemption();
    }

    private IEnumerator Fade(float from, float to)
    {
        float duration = Mathf.Max(.01f, fadeDuration);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float alpha = Mathf.SmoothStep(from, to, elapsed / duration);
            fadeOverlay.alpha = alpha;
            foreach (var track in playingAudio)
                if (track.source != null)
                    track.source.volume = track.volume * (1f - alpha);
            yield return null;
        }
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        RestoreOverlay();
    }

    private void RestoreOverlay()
    {
        foreach (var track in playingAudio)
            if (track.source != null)
                track.source.volume = track.volume;
        playingAudio.Clear();

        if (fadeOverlay != null)
        {
            fadeOverlay.alpha = 0f;
            fadeOverlay.interactable = false;
            fadeOverlay.blocksRaycasts = false;
        }
        if (blackScreen != null)
            blackScreen.SetActive(false);
        returning = false;
    }

    private void ShowRedemption()
    {
        if (blackScreen != null)
            blackScreen.SetActive(false);
        if (fadeOverlay != null)
        {
            fadeOverlay.alpha = 1f;
            fadeOverlay.interactable = true;
            fadeOverlay.blocksRaycasts = false;
        }
        if (redemptionUI != null)
            redemptionUI.Show();
        else
            Debug.LogError("Assign the pouch redemption UI.", this);
    }
}
