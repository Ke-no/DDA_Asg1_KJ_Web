using UnityEngine;

internal static class ExperienceAudio
{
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

    public static void Stop(AudioSource source)
    {
        if (source != null && source.isPlaying)
            source.Stop();
    }
}
