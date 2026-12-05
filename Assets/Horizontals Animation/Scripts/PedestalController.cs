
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

        loweredPosition = raisedPosition
            - Vector3.up * descentDistance;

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
        if (!Application.isPlaying || isMoving ||
            !isRaised || pouch.activeSelf)
            return;

        StartCoroutine(TransitionRoutine());
    }

    private IEnumerator RaiseRoutine()
    {
        isMoving = true;

        pedestalPivot.gameObject.SetActive(true);

        yield return MovePedestal(
            raisedPosition, raiseDuration);

        isRaised = true;
        isMoving = false;

        onPedestalRaised?.Invoke();
    }

    private IEnumerator LowerRoutine()
    {
        isMoving = true;

        yield return MovePedestal(
            loweredPosition, lowerDuration);

        pedestalPivot.gameObject.SetActive(false);

        isRaised = false;
        isMoving = false;

        onPedestalLowered?.Invoke();
    }

    private IEnumerator TransitionRoutine()
    {
        isMoving = true;

        // Lower the pedestal.
        yield return MovePedestal(
            loweredPosition, lowerDuration);

        pedestalPivot.gameObject.SetActive(false);

        isRaised = false;
        onPedestalLowered?.Invoke();

        // Replace the book with the pouch.
        book.SetActive(false);
        pouch.SetActive(true);

        onItemSwapped?.Invoke();

        // Raise the pedestal again.
        pedestalPivot.gameObject.SetActive(true);

        yield return MovePedestal(
            raisedPosition, raiseDuration);

        isRaised = true;
        isMoving = false;

        onPedestalRaised?.Invoke();
    }

    private IEnumerator MovePedestal(
        Vector3 target, float duration)
    {
        Vector3 start = pedestalPivot.localPosition;

        float elapsed = 0f;
        duration = Mathf.Max(duration, 0.01f);

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;

            float t = Mathf.Clamp01(elapsed / duration);
            float easedT = easing.Evaluate(t);

            pedestalPivot.localPosition =
                Vector3.Lerp(start, target, easedT);

            yield return null;
        }

        pedestalPivot.localPosition = target;
    }
}
