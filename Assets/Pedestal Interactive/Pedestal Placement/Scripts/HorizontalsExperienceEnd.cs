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
    [SerializeField] private bool returnToHomeAutomatically = true;

    private readonly List<(AudioSource source, float volume)> playingAudio = new();
    private bool animationFinished;
    private bool returning;

    public void OnPouchAnimationFinished()
    {
        if (animationFinished)
            return;

        animationFinished = true;
        if (returnToHomeAutomatically)
            ReturnToHome();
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
            fadeOverlay.blocksRaycasts = false;
        }
        returning = false;
    }
}
