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

    [SerializeField] private AnimationCurve easing =
        AnimationCurve.EaseInOut(0, 0, 1, 1);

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

    private void Awake()
    {
        raisedPosition = pedestalPivot.localPosition;

        loweredPosition = raisedPosition - Vector3.up * descentDistance;

        book.SetActive(true);
        pouch.SetActive(false);

        pedestalPivot.localPosition = loweredPosition;
        pedestalPivot.gameObject.SetActive(false);
    }

    [ContextMenu("Raise Pedestal")]
    public void RaisePedestal()
    {
        if (!Application.isPlaying || isMoving || isRaised)
            return;

        StartCoroutine(RaiseRoutine());
    }

    [ContextMenu("Lower Pedestal")]
    public void LowerPedestal()
    {
        if (!Application.isPlaying || isMoving || !isRaised)
            return;

        StartCoroutine(LowerRoutine());
    }

    [ContextMenu("Transition To Pouch")]
    public void TransitionToPouch()
    {
        if (!Application.isPlaying || isMoving || !isRaised || pouch.activeSelf)
            return;

        StartCoroutine(TransitionRoutine());
    }

    public void PlayPlacementConfirmed() => ExperienceAudio.Play(placementConfirmedSound);

    private IEnumerator RaiseRoutine(bool standaloneSound = true)
    {
        isMoving = true;

        pedestalPivot.gameObject.SetActive(true);
        if (standaloneSound)
            ExperienceAudio.Play(riseSound, oneShot: false);

        AudioSource endingSound = standaloneSound ? riseSound : transitionSound;
        yield return MovePedestal(raisedPosition, raiseDuration, endingSound);

        isRaised = true;
        isMoving = false;

        onPedestalRaised?.Invoke();
    }

    private IEnumerator LowerRoutine()
    {
        isMoving = true;
        ExperienceAudio.Play(lowerSound, oneShot: false);

        yield return MovePedestal(loweredPosition, lowerDuration, lowerSound);

        pedestalPivot.gameObject.SetActive(false);

        isRaised = false;
        isMoving = false;

        onPedestalLowered?.Invoke();
    }

    private IEnumerator TransitionRoutine()
    {
        isMoving = true;
        bool combinedSound = ExperienceAudio.Play(transitionSound, oneShot: false);
        if (!combinedSound)
            ExperienceAudio.Play(lowerSound, oneShot: false);

        yield return MovePedestal(loweredPosition, lowerDuration, combinedSound ? null : lowerSound);

        pedestalPivot.gameObject.SetActive(false);

        isRaised = false;
        onPedestalLowered?.Invoke();

        // Change slots while the whole pivot is hidden under the floor.
        book.SetActive(false);
        pouch.SetActive(true);

        onItemSwapped?.Invoke();

        yield return RaiseRoutine(standaloneSound: !combinedSound);
    }

    private IEnumerator MovePedestal(Vector3 target, float duration, AudioSource endingSound)
    {
        Vector3 start = pedestalPivot.localPosition;

        float elapsed = 0f;
        duration = Mathf.Max(duration, 0.01f);
        float originalVolume = endingSound != null ? endingSound.volume : 0f;
        float fadeStart = Mathf.Max(0f, duration - .25f);

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;

            float t = Mathf.Clamp01(elapsed / duration);
            float easedT = easing.Evaluate(t);

            pedestalPivot.localPosition = Vector3.Lerp(start, target, easedT);
            if (endingSound != null && endingSound.isPlaying && elapsed >= fadeStart)
                endingSound.volume = originalVolume * (1f - Mathf.InverseLerp(fadeStart, duration, elapsed));

            yield return null;
        }

        pedestalPivot.localPosition = target;
        if (endingSound != null)
        {
            ExperienceAudio.Stop(endingSound);
            endingSound.volume = originalVolume;
        }
    }
}
