using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// Keep music alive when switching scenes
public class BackgroundMusic : MonoBehaviour
{
    public static BackgroundMusic Instance;

    // How long the music takes to fade out or back in
    [SerializeField] private float fadeDuration = 1.5f;

    // The music stays off in this scene (the AR experience)
    [SerializeField] private string silentScene = "Horizontals_Animation";

    private AudioSource audioSource;
    private float normalVolume;
    private Coroutine fadeRoutine;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);

            audioSource = GetComponent<AudioSource>();
            if (audioSource != null)
                normalVolume = audioSource.volume;

            SceneManager.sceneLoaded += OnSceneLoaded;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
            SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    // Brings the music back when the player returns to a menu scene after the AR experience
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != silentScene && audioSource != null && !audioSource.isPlaying)
            FadeIn();
    }

    // Fades the music to silence, then stops it
    public void FadeOut()
    {
        StartFade(0f, true);
    }

    // Starts the music again and fades it up to its normal volume
    public void FadeIn()
    {
        if (audioSource == null)
            return;

        if (!audioSource.isPlaying)
        {
            audioSource.volume = 0f;
            audioSource.Play();
        }

        StartFade(normalVolume, false);
    }

    private void StartFade(float targetVolume, bool stopAtEnd)
    {
        if (audioSource == null)
            return;

        if (fadeRoutine != null)
            StopCoroutine(fadeRoutine);

        fadeRoutine = StartCoroutine(Fade(targetVolume, stopAtEnd));
    }

    private IEnumerator Fade(float targetVolume, bool stopAtEnd)
    {
        float startVolume = audioSource.volume;
        float time = 0f;

        // Unscaled time so the fade still runs if the game is paused
        while (time < fadeDuration)
        {
            time += Time.unscaledDeltaTime;
            audioSource.volume = Mathf.Lerp(startVolume, targetVolume, time / fadeDuration);
            yield return null;
        }

        audioSource.volume = targetVolume;

        if (stopAtEnd)
            audioSource.Stop();

        fadeRoutine = null;
    }
}
