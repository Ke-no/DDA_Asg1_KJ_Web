using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;
using TMPro;

public class LoadScene : MonoBehaviour
{
    [Header("UI References")]
    public TMP_Text loadText;

    [Header("Fade Animation Settings")]
    public float fadeDuration = 3f;

    [Header("Loading Settings")]
    public float waitTime = 5f;

    void Start()
    {
        StartCoroutine(PlayIntro());
    }

    // Fades in loading text and wait before transitioning to next scene (StartScreenScene)
    IEnumerator PlayIntro()
    {
        Color color = loadText.color;
        color.a = 0;
        loadText.color = color;

        float elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            color.a = Mathf.Lerp(0f, 1f, elapsed / fadeDuration);
            loadText.color = color;

            yield return null;
        }

        color.a = 1f;
        loadText.color = color;

        // Wait before going to next scene
        yield return new WaitForSeconds(waitTime);

        // Load to next scene
        SceneManager.LoadScene("StartScreenScene");
    }
}