//Script for managing the ending sequence of the Horizontals experience, including fading out, returning to the homepage, and displaying the pouch redemption interface.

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
    [SerializeField] private FirebaseUpdater firebaseUpdater;

    private readonly List<(AudioSource source, float volume)> playingAudio = new();
    private bool animationFinished;
    private bool returning;

    // Reports whether the experience is currently returning home.
    public bool IsReturning => returning;

    // Disables aim input and displays redemption after the pouch animation completes.
    public void OnPouchAnimationFinished()
    {
        if (animationFinished)
            return;

        animationFinished = true;
        if (firebaseUpdater != null)
            firebaseUpdater.SaveCompletedExperience();
        if (aimInput != null)
            aimInput.DisableForShowcase();
        ShowRedemption();
    }

    // Validates the target scene and starts the fade to the homepage.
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

    // Fades out, loads the homepage, and restores the overlay if loading fails.
    private IEnumerator FadeAndLoad(int sceneIndex)
    {
        // Only objects owned by the ending scene fade out. homepage scene will not be affected. 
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

    // Smoothly fades the overlay while lowering active audio volumes.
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

    // Stops transitions and restores the UI if this component is disabled.
    private void OnDisable()
    {
        StopAllCoroutines();
        RestoreOverlay();
    }

    // Restores audio, overlay state, and black screen after a transition.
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

    // Displays the pouch redemption interface after the ending sequence.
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
