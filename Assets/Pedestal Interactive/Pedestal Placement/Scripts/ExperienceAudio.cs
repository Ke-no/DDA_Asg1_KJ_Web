//Script for managing audio playback in the experience, including playing and stopping audio sources.

using UnityEngine;

internal static class ExperienceAudio
{
    // Plays an audio source when it is ready, either as a one-shot or looping sound.
    public static bool Play(AudioSource source, bool oneShot = true)
    {
        if (source == null || !source.isActiveAndEnabled || source.clip == null)
            return false;

        if (oneShot)
            source.PlayOneShot(source.clip);
        else
            source.Play();
        return true;
    }

    // Stops the audio source if it is currently playing.
    public static void Stop(AudioSource source)
    {
        if (source != null && source.isPlaying)
            source.Stop();
    }
}
