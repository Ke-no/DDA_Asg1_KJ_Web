using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;
using TMPro;

public class LoadScene : MonoBehaviour
{
    public TMP_Text loadText;
    public float fadeDuration = 3f;
    public float waitTime = 5f;

    void Start()
    {
        StartCoroutine(PlayIntro());
    }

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

        yield return new WaitForSeconds(waitTime);
        SceneManager.LoadScene("StartScreenScene");
    }
}