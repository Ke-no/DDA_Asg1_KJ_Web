//Script for managing the entire book interaction sequence in the book binding scene. Linking up all the scripts, stores the state of the book assembly, and plays the events one at a time, in order.

using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

public sealed class BookInteractionManager : MonoBehaviour
{
    [Header("Existing placement system")]
    [SerializeField] private PedestalPlacementCoordinator placement;
    [SerializeField] private Camera arCamera;
    [SerializeField] private string pedestalBookPath;
    [SerializeField] private Vector3 pedestalLocalOffset;

    [Header("Assembly")]
    [SerializeField] private GameObject assemblyStage;
    [SerializeField] private BookTouchInteractor touchInteractor;
    [SerializeField] private BookPartSocket coverSocket;
    [SerializeField] private BookPartSocket pagesSocket;
    [SerializeField] private BookPartSocket stringsSocket;
    [SerializeField] private Renderer assemblyFrontCover;

    [Header("Animator and model")]
    [SerializeField] private GameObject animatedBook;
    [SerializeField] private Transform animatedBookRoot;
    [SerializeField] private Transform frontCover;
    [SerializeField] private Transform spine;
    [SerializeField] private Transform[] orderedPages;
    [SerializeField] private Animator animator;
    [SerializeField] private Canvas heritageCanvas;
    [SerializeField] private BookHeritageUI heritageUI;

    [Header("Audio")]
    [SerializeField] private AudioSource bookReadySound;
    [SerializeField] private AudioSource bookOpeningSound;

    private enum Phase { Waiting, Assembling, Settling, Opening, ViewingHeritage, ExitingHeritage, Closing, TransitioningToPouch, Complete }
    private static readonly int OpenBook = Animator.StringToHash("OpenBook");
    private static readonly int IdleClosed = Animator.StringToHash("Base Layer.Idle_Closed");
    private static readonly int OpeningComplete = Animator.StringToHash("OpeningComplete");
    private static readonly int CloseBook = Animator.StringToHash("CloseBook");
    private static readonly int ClosingComplete = Animator.StringToHash("ClosingComplete");
    private Phase phase;
    private BookPartSocket[] sockets;
    private int step;
    private Coroutine settling;

    // Reports whether the book assembly phase is currently active.
    public bool IsAssembling => phase == Phase.Assembling;
    // Exposes the interactor used for dragging book parts.
    public BookTouchInteractor TouchInteractor => touchInteractor;
    // Returns the maximum ray distance available for drag targeting.
    public float DragRayDistance => arCamera != null ? arCamera.farClipPlane : 100f;

    // Initializes assembly dependencies and listens for placement readiness.
    private void Awake()
    {
        sockets = new[] { coverSocket, pagesSocket, stringsSocket };
        heritageUI.SetButtonAudio(placement.UiPressAudio);
        // The Book slot goes inactive during the swap, before the ready event on the second rise.
        placement.OnPouchInteractionReady.AddListener(OnPouchReady);
    }

    // Subscribes to socket selection and heritage exit events.
    private void OnEnable()
    {
        foreach (BookPartSocket socket in sockets)
            socket.selectEntered.AddListener(OnSocketSelected);
        heritageUI.ExitRequested += ExitHeritage;
    }

    // Unsubscribes from events and restores the heritage overlay when disabled.
    private void OnDisable()
    {
        foreach (BookPartSocket socket in sockets)
            socket.selectEntered.RemoveListener(OnSocketSelected);
        heritageUI.ExitRequested -= ExitHeritage;
        HideHeritage();
        if (settling != null)
        {
            StopCoroutine(settling);
            settling = null;
        }
    }

    // Removes placement listeners and cleans up an orphaned heritage canvas.
    private void OnDestroy()
    {
        if (placement != null)
            placement.OnPouchInteractionReady.RemoveListener(OnPouchReady);
        if (heritageCanvas != null && heritageCanvas.transform.parent == null)
            Destroy(heritageCanvas.gameObject);
    }

    // Starts the assembly once the placed pedestal confirms the book slot.
    public void BeginAfterPlacement()
    {
        if (!placement.CanInteractWithBook || !placement.IsPlacementConfirmed || placement.SpawnedPedestal == null)
            return;
        Transform spawnPoint = placement.SpawnedPedestal.transform.Find(pedestalBookPath);
        if (spawnPoint == null)
        {
            Debug.LogError("The pedestal's configured Book spawn point is missing.", this);
            return;
        }
        InitializeAt(spawnPoint, arCamera);
    }

    // Places the assembly at the pedestal's book spawn point.
    public void InitializeAt(Transform spawnPoint, Camera interactionCamera)
    {
        if (phase != Phase.Waiting || spawnPoint == null || interactionCamera == null)
            return;

        transform.SetParent(spawnPoint, false);
        transform.SetLocalPositionAndRotation(pedestalLocalOffset, Quaternion.identity);
        arCamera = interactionCamera;
        ResetAssembly();
        ExperienceAudio.Play(bookReadySound);
    }

    // Resets the assembly from any active stage back to the first book part.
    public void ResetAssembly()
    {
        if ((phase == Phase.Waiting && transform.parent == null) || phase >= Phase.ExitingHeritage)
            return;
        phase = Phase.Assembling;
        step = 0;
        if (settling != null)
        {
            StopCoroutine(settling);
            settling = null;
        }
        touchInteractor.CancelDrag();
        HideHeritage();
        if (animatedBook.activeSelf)
        {
            ResetAnimator();
            animatedBook.SetActive(false);
        }
        assemblyStage.SetActive(true);
        foreach (BookPartSocket socket in sockets)
            socket.ResetPart();
        RefreshAssembly();
    }

    // Finds the nearest book part that is directly under the drag ray.
    public BookPartSocket FindGrabbable(Ray ray)
    {
        BookPartSocket nearest = null;
        float distance = DragRayDistance;
        foreach (BookPartSocket socket in sockets)
        {
            if (!socket.IsPlaced && socket.GrabCollider.Raycast(ray, out RaycastHit hit, distance))
            {
                nearest = socket;
                distance = hit.distance;
            }
        }
        return nearest;
    }

    // Advances the assembly whenever the player places the expected socket part.
    private void OnSocketSelected(SelectEnterEventArgs args)
    {
        if (phase != Phase.Assembling || !ReferenceEquals(args.interactorObject, sockets[step]))
            return;

        step++;
        if (step < sockets.Length)
        {
            RefreshAssembly();
            return;
        }
        phase = Phase.Settling;
        settling = StartCoroutine(SwitchToAnimatedBook());
    }

    // Highlights the current assembly step and updates cover visibility.
    private void RefreshAssembly()
    {
        for (int i = 0; i < sockets.Length; i++)
            sockets[i].SetCurrent(i == step);
        // The paper target is inside the closed cover. Reveal it only during that step.
        assemblyFrontCover.enabled = step != 1;
    }

    // Waits for XRI to settle, then switches from parts to the animated book.
    private IEnumerator SwitchToAnimatedBook()
    {
        yield return null; // Let XRI finish applying the final socket's attach pose.
        settling = null;
        foreach (BookPartSocket socket in sockets)
            socket.ReleaseSelection();
        assemblyStage.SetActive(false);
        phase = Phase.Opening;
        animatedBook.SetActive(true);
        ResetAnimator();
        animator.SetTrigger(OpenBook);
        ExperienceAudio.Play(bookOpeningSound, oneShot: false);
    }

    // Opens the heritage view after the book's opening animation finishes.
    public void OnBookOpeningComplete()
    {
        if (phase != Phase.Opening)
            return;
        phase = Phase.ViewingHeritage;
        ExperienceAudio.Stop(bookOpeningSound);
        animator.SetBool(OpeningComplete, true);
        // Overlay canvases render at the scene root, independently of the AR pedestal.
        heritageCanvas.transform.SetParent(null, false);
        heritageUI.Show();
    }

    // Begins leaving the heritage view and closing the animated book.
    private void ExitHeritage()
    {
        if (phase != Phase.ViewingHeritage)
            return;
        phase = Phase.ExitingHeritage;
        heritageUI.FadeOut(BeginClosing);
    }

    // Hides heritage content and starts the book closing animation.
    private void BeginClosing()
    {
        if (phase != Phase.ExitingHeritage)
            return;
        HideHeritage();
        phase = Phase.Closing;
        animator.SetTrigger(CloseBook);
    }

    // Completes the book interaction after the closing animation finishes.
    public void OnBookClosingComplete()
    {
        if (phase != Phase.Closing || !placement.CanInteractWithBook || !placement.IsPlacementConfirmed)
            return;
        phase = Phase.TransitioningToPouch;
        animator.SetTrigger(ClosingComplete);
        placement.CompleteBookInteraction();
    }

    // Marks the sequence complete once the pouch becomes ready again.
    private void OnPouchReady()
    {
        if (phase == Phase.TransitioningToPouch)
            phase = Phase.Complete;
    }

    // Hides the heritage UI and restores its canvas beneath the manager.
    private void HideHeritage()
    {
        if (heritageUI == null)
            return;
        heritageUI.HideImmediately();
        if (heritageCanvas.transform.parent == null)
            heritageCanvas.transform.SetParent(transform, false);
    }

    // Restores the animator to a clean, closed-book state.
    private void ResetAnimator()
    {
        animator.Rebind();
        animator.ResetTrigger(OpenBook);
        animator.ResetTrigger(CloseBook);
        animator.ResetTrigger(ClosingComplete);
        animator.SetBool(OpeningComplete, false);
        animator.Play(IdleClosed, 0, 0f);
        animator.Update(0f);
    }
}
