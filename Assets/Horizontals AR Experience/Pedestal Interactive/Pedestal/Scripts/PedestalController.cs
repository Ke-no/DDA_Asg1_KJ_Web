//Script for controlling the pedestal in the Pedestal Interactive experience. This script handles raising and lowering the pedestal, swapping items, and playing relavant sounds and events.

using System.Collections;
using UnityEngine;
using UnityEngine.Events;

public class PedestalController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform pedestalPivot;
    [SerializeField] private GameObject book;
    [SerializeField] private GameObject pouch;

    [Header("Animation Settings")]
    [SerializeField] private float descentDistance = 1.5f;
    [SerializeField] private float raiseDuration = 1.5f;
    [SerializeField] private float lowerDuration = 1.2f;

    [SerializeField] private AnimationCurve easing = AnimationCurve.EaseInOut(0, 0, 1, 1);

    [Header("Audio")]
    [SerializeField] private AudioSource placementConfirmedSound;
    [SerializeField] private AudioSource riseSound;
    [SerializeField] private AudioSource lowerSound;
    [SerializeField] private AudioSource transitionSound;

    [Header("Events")]
    public UnityEvent onPedestalRaised;
    public UnityEvent onPedestalLowered;
    public UnityEvent onItemSwapped;

    private Vector3 raisedPosition;
    private Vector3 loweredPosition;

    private bool isMoving;
    private bool isRaised;

    //save the raised and lowered positions and start hidden under the floor with the book on top
    private void Awake()
    {
        raisedPosition = pedestalPivot.localPosition;
        loweredPosition = raisedPosition - Vector3.up * descentDistance;

        book.SetActive(true);
        pouch.SetActive(false);

        pedestalPivot.localPosition = loweredPosition;
        pedestalPivot.gameObject.SetActive(false);
    }

    //raise the pedestal up from the floor
    [ContextMenu("Raise Pedestal")]
    public void RaisePedestal()
    {
        if (!Application.isPlaying || isMoving || isRaised)
        {
            return;
        }

        StartCoroutine(RaiseRoutine());
    }

    //lower the pedestal into the floor
    [ContextMenu("Lower Pedestal")]
    public void LowerPedestal()
    {
        if (!Application.isPlaying || isMoving || !isRaised)
        {
            return;
        }

        StartCoroutine(LowerRoutine());
    }

    //swap the book on the pedestal for the pouch
    [ContextMenu("Transition To Pouch")]
    public void TransitionToPouch()
    {
        if (!Application.isPlaying || isMoving || !isRaised || pouch.activeSelf)
        {
            return;
        }

        StartCoroutine(TransitionRoutine());
    }

    //play the sound for when the pedestal placement is confirmed
    public void PlayPlacementConfirmed()
    {
        ExperienceAudio.Play(placementConfirmedSound);
    }

    //raise the pedestal over time, then run the raised event
    private IEnumerator RaiseRoutine(bool standaloneSound = true)
    {
        isMoving = true;

        pedestalPivot.gameObject.SetActive(true);
        if (standaloneSound)
        {
            ExperienceAudio.Play(riseSound, oneShot: false);
        }

        //the sound that fades out at the end of the movement
        AudioSource endingSound = transitionSound;
        if (standaloneSound)
        {
            endingSound = riseSound;
        }
        yield return MovePedestal(raisedPosition, raiseDuration, endingSound);

        isRaised = true;
        isMoving = false;

        if (onPedestalRaised != null)
        {
            onPedestalRaised.Invoke();
        }
    }

    //lower the pedestal over time, then run the lowered event
    private IEnumerator LowerRoutine()
    {
        isMoving = true;
        ExperienceAudio.Play(lowerSound, oneShot: false);

        yield return MovePedestal(loweredPosition, lowerDuration, lowerSound);

        pedestalPivot.gameObject.SetActive(false);

        isRaised = false;
        isMoving = false;

        if (onPedestalLowered != null)
        {
            onPedestalLowered.Invoke();
        }
    }

    //lower the pedestal, swap the book for the pouch, then raise it again
    private IEnumerator TransitionRoutine()
    {
        isMoving = true;

        //use the combined transition sound if there is one, otherwise the lower sound
        bool combinedSound = ExperienceAudio.Play(transitionSound, oneShot: false);
        if (!combinedSound)
        {
            ExperienceAudio.Play(lowerSound, oneShot: false);
        }

        AudioSource lowerEndingSound = lowerSound;
        if (combinedSound)
        {
            lowerEndingSound = null;
        }
        yield return MovePedestal(loweredPosition, lowerDuration, lowerEndingSound);

        pedestalPivot.gameObject.SetActive(false);

        isRaised = false;
        if (onPedestalLowered != null)
        {
            onPedestalLowered.Invoke();
        }

        // Change slots while the whole pivot is hidden under the floor.
        book.SetActive(false);
        pouch.SetActive(true);

        if (onItemSwapped != null)
        {
            onItemSwapped.Invoke();
        }

        yield return RaiseRoutine(standaloneSound: !combinedSound);
    }

    //smoothly move the pedestal to the target position, fading out the ending sound near the end
    private IEnumerator MovePedestal(Vector3 target, float duration, AudioSource endingSound)
    {
        Vector3 start = pedestalPivot.localPosition;

        float elapsed = 0f;
        duration = Mathf.Max(duration, 0.01f);

        float originalVolume = 0f;
        if (endingSound != null)
        {
            originalVolume = endingSound.volume;
        }

        //the sound starts fading 0.25 seconds before the end
        float fadeStart = Mathf.Max(0f, duration - .25f);

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;

            float t = Mathf.Clamp01(elapsed / duration);
            float easedT = easing.Evaluate(t);

            pedestalPivot.localPosition = Vector3.Lerp(start, target, easedT);
            if (endingSound != null && endingSound.isPlaying && elapsed >= fadeStart)
            {
                endingSound.volume = originalVolume * (1f - Mathf.InverseLerp(fadeStart, duration, elapsed));
            }

            yield return null;
        }

        pedestalPivot.localPosition = target;

        //stop the sound and put its volume back
        if (endingSound != null)
        {
            ExperienceAudio.Stop(endingSound);
            endingSound.volume = originalVolume;
        }
    }
}
