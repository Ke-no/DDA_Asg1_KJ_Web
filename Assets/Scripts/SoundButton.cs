using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class SoundButton : MonoBehaviour
{
    // Audio clip played when button is pressed
    [SerializeField] private AudioClip buttonClick;

    // Reference to component AudioSource
    private AudioSource audioSource;

    // Calls when GameObject initialized and retrieves attached AudioSource component
    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
    }

    // plays sound when clicked
    public void PlayButtonClick()
    {
        if (buttonClick != null)
        {
            audioSource.PlayOneShot(buttonClick);
        }
    }
}