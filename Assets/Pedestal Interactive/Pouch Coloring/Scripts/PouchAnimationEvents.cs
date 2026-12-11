// Plays and tracks the pouch completion animation.

using UnityEngine;
using UnityEngine.Events;

[DisallowMultipleComponent]
[RequireComponent(typeof(Animator))]
public sealed class PouchAnimationEvents : MonoBehaviour
{
    [SerializeField] private Animator animator;
    [SerializeField] private AudioSource animationSound;
    [SerializeField] private UnityEvent onPouchAnimationCompleted = new();


    private static readonly int PlayCompletion = Animator.StringToHash("PlayCompletion");
    private static readonly int CompletionState = Animator.StringToHash("PouchCompletion");
    private static readonly int PlayShowcase = Animator.StringToHash("PlayShowcase");
    private bool playing;

    // Shows whether the pouch completion animation has finished.
    public bool IsFinished { get; private set; }
    // Provides the event raised after the completion animation finishes.
    public UnityEvent OnPouchAnimationCompleted => onPouchAnimationCompleted;

    // Starts the pouch completion animation when the controller allows it.
    public void BeginCompletion()
    {
        if (playing || IsFinished || !isActiveAndEnabled || animator == null ||
            !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null)
            return;

        playing = true;
        animationSound.Play();
        animator.SetTrigger(PlayCompletion);
    }

    // Handles the animation event at the end of the PouchCompletion clip.
    public void OnPouchAnimationComplete()
    {
        if (!playing || !isActiveAndEnabled ||
            animator.GetCurrentAnimatorStateInfo(0).shortNameHash != CompletionState)
            return;

        playing = false;
        IsFinished = true;
        animator.SetTrigger(PlayShowcase);
        onPouchAnimationCompleted.Invoke();
    }
}
