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

    //audio that was playing when the fade started, with its original volume
    private readonly List<(AudioSource source, float volume)> playingAudio = new List<(AudioSource source, float volume)>();
    private bool animationFinished;
    private bool returning;

    //true while the experience is going back to the homepage
    public bool IsReturning
    {
        get { return returning; }
    }

    //called when the pouch animation finishes: saves to Firebase, stops aiming and shows the redemption panel
    public void OnPouchAnimationFinished()
    {
        //only run once
        if (animationFinished)
        {
            return;
        }

        animationFinished = true;
        if (firebaseUpdater != null)
        {
            firebaseUpdater.SaveCompletedExperience();
        }
        if (aimInput != null)
        {
            aimInput.DisableForShowcase();
        }
        ShowRedemption();
    }

    //check the homepage scene can be loaded, then start fading out to it
    public void ReturnToHome()
    {
        if (!animationFinished || returning || !isActiveAndEnabled)
        {
            return;
        }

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
        if (redemptionUI != null)
        {
            redemptionUI.HideForTransition();
        }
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

    //fade out, load the homepage, and put the overlay back if loading fails
    private IEnumerator FadeAndLoad(int sceneIndex)
    {
        // Only objects owned by the ending scene fade out. homepage scene will not be affected.
        foreach (GameObject root in gameObject.scene.GetRootGameObjects())
        {
            foreach (AudioSource source in root.GetComponentsInChildren<AudioSource>())
            {
                if (source.isPlaying)
                {
                    playingAudio.Add((source, source.volume));
                }
            }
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

        //the homepage is loading, so we are done
        if (load != null)
        {
            yield return load;
            yield break;
        }

        //loading failed, so fade back in and show the redemption panel again
        yield return Fade(1f, 0f);
        RestoreOverlay();
        if (animationFinished && isActiveAndEnabled)
        {
            ShowRedemption();
        }
    }

    //smoothly fade the overlay while turning down the playing audio
    private IEnumerator Fade(float from, float to)
    {
        float duration = Mathf.Max(.01f, fadeDuration);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float alpha = Mathf.SmoothStep(from, to, elapsed / duration);
            fadeOverlay.alpha = alpha;

            foreach ((AudioSource source, float volume) track in playingAudio)
            {
                if (track.source != null)
                {
                    track.source.volume = track.volume * (1f - alpha);
                }
            }
            yield return null;
        }
    }

    //stop any transition and reset the UI if this is turned off
    private void OnDisable()
    {
        StopAllCoroutines();
        RestoreOverlay();
    }

    //put the audio volumes, overlay and black screen back to normal
    private void RestoreOverlay()
    {
        foreach ((AudioSource source, float volume) track in playingAudio)
        {
            if (track.source != null)
            {
                track.source.volume = track.volume;
            }
        }
        playingAudio.Clear();

        if (fadeOverlay != null)
        {
            fadeOverlay.alpha = 0f;
            fadeOverlay.interactable = false;
            fadeOverlay.blocksRaycasts = false;
        }
        if (blackScreen != null)
        {
            blackScreen.SetActive(false);
        }
        returning = false;
    }

    //show the pouch redemption panel at the end
    private void ShowRedemption()
    {
        if (blackScreen != null)
        {
            blackScreen.SetActive(false);
        }
        if (fadeOverlay != null)
        {
            fadeOverlay.alpha = 1f;
            fadeOverlay.interactable = true;
            fadeOverlay.blocksRaycasts = false;
        }

        if (redemptionUI != null)
        {
            redemptionUI.Show();
        }
        else
        {
            Debug.LogError("Assign the pouch redemption UI.", this);
        }
    }
}
