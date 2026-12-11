//Script for managing audio playback in the experience, including playing and stopping audio sources.

using UnityEngine;

internal static class ExperienceAudio
{
    //play an audio source if it is ready, either once (one shot) or normally (e.g. looping)
    public static bool Play(AudioSource source, bool oneShot = true)
    {
        //can't play if there is no source, it is turned off, or it has no clip
        if (source == null || !source.isActiveAndEnabled || source.clip == null)
        {
            return false;
        }

        if (oneShot)
        {
            source.PlayOneShot(source.clip);
        }
        else
        {
            source.Play();
        }
        return true;
    }

    //stop the audio source if it is playing
    public static void Stop(AudioSource source)
    {
        if (source != null && source.isPlaying)
        {
            source.Stop();
        }
    }
}
