// Plays and tracks the pouch completion animation.

using UnityEngine;
using UnityEngine.Events;

[DisallowMultipleComponent]
[RequireComponent(typeof(Animator))]
public sealed class PouchAnimationEvents : MonoBehaviour
{
    [SerializeField] private Animator animator;
    [SerializeField] private AudioSource animationSound;
    [SerializeField] private UnityEvent onPouchAnimationCompleted = new UnityEvent();

    //names of the animator triggers and state
    private static readonly int PlayCompletion = Animator.StringToHash("PlayCompletion");
    private static readonly int CompletionState = Animator.StringToHash("PouchCompletion");
    private static readonly int PlayShowcase = Animator.StringToHash("PlayShowcase");
    private bool playing;

    //true once the completion animation has finished
    public bool IsFinished { get; private set; }

    //event that runs after the completion animation finishes
    public UnityEvent OnPouchAnimationCompleted
    {
        get { return onPouchAnimationCompleted; }
    }

    //start the pouch completion animation if everything is ready
    public void BeginCompletion()
    {
        //don't start if it is already playing, already done, or the animator isn't ready
        if (playing || IsFinished || !isActiveAndEnabled || animator == null ||
            !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null)
        {
            return;
        }

        playing = true;
        animationSound.Play();
        animator.SetTrigger(PlayCompletion);
    }

    //called by the animation event at the end of the PouchCompletion clip
    public void OnPouchAnimationComplete()
    {
        //ignore it unless the completion animation is the one playing
        if (!playing || !isActiveAndEnabled ||
            animator.GetCurrentAnimatorStateInfo(0).shortNameHash != CompletionState)
        {
            return;
        }

        playing = false;
        IsFinished = true;
        animator.SetTrigger(PlayShowcase);
        onPouchAnimationCompleted.Invoke();
    }
}
