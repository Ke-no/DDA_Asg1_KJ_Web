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

    //the stages of the book interaction, in order (the order matters, later stages are "greater")
    private enum Phase
    {
        Waiting,
        Assembling,
        Settling,
        Opening,
        ViewingHeritage,
        ExitingHeritage,
        Closing,
        TransitioningToPouch,
        Complete
    }

    //names of the animator triggers, bools and states
    private static readonly int OpenBook = Animator.StringToHash("OpenBook");
    private static readonly int IdleClosed = Animator.StringToHash("Base Layer.Idle_Closed");
    private static readonly int OpeningComplete = Animator.StringToHash("OpeningComplete");
    private static readonly int CloseBook = Animator.StringToHash("CloseBook");
    private static readonly int ClosingComplete = Animator.StringToHash("ClosingComplete");

    private Phase phase;
    private BookPartSocket[] sockets;
    private int step; //which book part the player has to place next
    private Coroutine settling;

    //true while the player is putting the book together
    public bool IsAssembling
    {
        get { return phase == Phase.Assembling; }
    }

    //the interactor used for dragging book parts
    public BookTouchInteractor TouchInteractor
    {
        get { return touchInteractor; }
    }

    //how far the drag ray can reach
    public float DragRayDistance
    {
        get
        {
            if (arCamera != null)
            {
                return arCamera.farClipPlane;
            }
            return 100f;
        }
    }

    //set up the sockets and wait for the pouch part of the pedestal
    private void Awake()
    {
        sockets = new BookPartSocket[] { coverSocket, pagesSocket, stringsSocket };
        heritageUI.SetButtonAudio(placement.UiPressAudio);

        // The Book slot goes inactive during the swap, before the ready event on the second rise.
        placement.OnPouchInteractionReady.AddListener(OnPouchReady);
    }

    //listen for book parts being placed and for the heritage exit button
    private void OnEnable()
    {
        foreach (BookPartSocket socket in sockets)
        {
            socket.selectEntered.AddListener(OnSocketSelected);
        }
        heritageUI.ExitRequested += ExitHeritage;
    }

    //stop listening and hide the heritage UI when turned off
    private void OnDisable()
    {
        foreach (BookPartSocket socket in sockets)
        {
            socket.selectEntered.RemoveListener(OnSocketSelected);
        }
        heritageUI.ExitRequested -= ExitHeritage;
        HideHeritage();

        if (settling != null)
        {
            StopCoroutine(settling);
            settling = null;
        }
    }

    //stop listening to the pedestal and clean up the heritage canvas if it was left on its own
    private void OnDestroy()
    {
        if (placement != null)
        {
            placement.OnPouchInteractionReady.RemoveListener(OnPouchReady);
        }
        if (heritageCanvas != null && heritageCanvas.transform.parent == null)
        {
            Destroy(heritageCanvas.gameObject);
        }
    }

    //start the book assembly once the pedestal is placed with the book slot
    public void BeginAfterPlacement()
    {
        if (!placement.CanInteractWithBook || !placement.IsPlacementConfirmed || placement.SpawnedPedestal == null)
        {
            return;
        }

        Transform spawnPoint = placement.SpawnedPedestal.transform.Find(pedestalBookPath);
        if (spawnPoint == null)
        {
            Debug.LogError("The pedestal's configured Book spawn point is missing.", this);
            return;
        }
        InitializeAt(spawnPoint, arCamera);
    }

    //put the book assembly on the pedestal's book spawn point
    public void InitializeAt(Transform spawnPoint, Camera interactionCamera)
    {
        if (phase != Phase.Waiting || spawnPoint == null || interactionCamera == null)
        {
            return;
        }

        transform.SetParent(spawnPoint, false);
        transform.SetLocalPositionAndRotation(pedestalLocalOffset, Quaternion.identity);
        arCamera = interactionCamera;
        ResetAssembly();
        ExperienceAudio.Play(bookReadySound);
    }

    //reset the assembly back to the first book part
    public void ResetAssembly()
    {
        //can't reset before it's placed, or once the player is leaving the heritage view
        if (phase == Phase.Waiting && transform.parent == null)
        {
            return;
        }
        if (phase >= Phase.ExitingHeritage)
        {
            return;
        }

        phase = Phase.Assembling;
        step = 0;
        if (settling != null)
        {
            StopCoroutine(settling);
            settling = null;
        }
        touchInteractor.CancelDrag();
        HideHeritage();

        //swap the animated book back to the loose parts
        if (animatedBook.activeSelf)
        {
            ResetAnimator();
            animatedBook.SetActive(false);
        }
        assemblyStage.SetActive(true);
        foreach (BookPartSocket socket in sockets)
        {
            socket.ResetPart();
        }
        RefreshAssembly();
    }

    //find the closest book part that the drag ray is pointing at
    public BookPartSocket FindGrabbable(Ray ray)
    {
        BookPartSocket nearest = null;
        float distance = DragRayDistance;
        foreach (BookPartSocket socket in sockets)
        {
            if (!socket.IsPlaced && socket.GrabCollider.Raycast(ray, out RaycastHit hit, distance))
            {
                nearest = socket;
                //only accept closer hits from now on
                distance = hit.distance;
            }
        }
        return nearest;
    }

    //move to the next step when the player places the right book part
    private void OnSocketSelected(SelectEnterEventArgs args)
    {
        //ignore it if we're not assembling or it's not the socket for this step
        if (phase != Phase.Assembling || !ReferenceEquals(args.interactorObject, sockets[step]))
        {
            return;
        }

        step++;
        if (step < sockets.Length)
        {
            RefreshAssembly();
            return;
        }

        //all parts are placed
        phase = Phase.Settling;
        settling = StartCoroutine(SwitchToAnimatedBook());
    }

    //highlight the socket for the current step and show or hide the front cover
    private void RefreshAssembly()
    {
        for (int i = 0; i < sockets.Length; i++)
        {
            sockets[i].SetCurrent(i == step);
        }

        // The paper target is inside the closed cover. Reveal it only during that step.
        assemblyFrontCover.enabled = step != 1;
    }

    //wait one frame, then swap the loose parts for the animated book and open it
    private IEnumerator SwitchToAnimatedBook()
    {
        yield return null; // Let XRI finish applying the final socket's attach pose.
        settling = null;
        foreach (BookPartSocket socket in sockets)
        {
            socket.ReleaseSelection();
        }
        assemblyStage.SetActive(false);
        phase = Phase.Opening;
        animatedBook.SetActive(true);
        ResetAnimator();
        animator.SetTrigger(OpenBook);
        ExperienceAudio.Play(bookOpeningSound, oneShot: false);
    }

    //called when the book has finished opening, shows the heritage pages
    public void OnBookOpeningComplete()
    {
        if (phase != Phase.Opening)
        {
            return;
        }

        phase = Phase.ViewingHeritage;
        ExperienceAudio.Stop(bookOpeningSound);
        animator.SetBool(OpeningComplete, true);

        // Overlay canvases render at the scene root, independently of the AR pedestal.
        heritageCanvas.transform.SetParent(null, false);
        heritageUI.Show();
    }

    //player pressed exit on the heritage pages, fade them out then close the book
    private void ExitHeritage()
    {
        if (phase != Phase.ViewingHeritage)
        {
            return;
        }
        phase = Phase.ExitingHeritage;
        heritageUI.FadeOut(BeginClosing);
    }

    //hide the heritage pages and start the book closing animation
    private void BeginClosing()
    {
        if (phase != Phase.ExitingHeritage)
        {
            return;
        }
        HideHeritage();
        phase = Phase.Closing;
        animator.SetTrigger(CloseBook);
    }

    //called when the book has finished closing, moves on to the pouch
    public void OnBookClosingComplete()
    {
        if (phase != Phase.Closing || !placement.CanInteractWithBook || !placement.IsPlacementConfirmed)
        {
            return;
        }
        phase = Phase.TransitioningToPouch;
        animator.SetTrigger(ClosingComplete);
        placement.CompleteBookInteraction();
    }

    //the pouch is ready, so the book part is complete
    private void OnPouchReady()
    {
        if (phase == Phase.TransitioningToPouch)
        {
            phase = Phase.Complete;
        }
    }

    //hide the heritage UI and put its canvas back under this object
    private void HideHeritage()
    {
        if (heritageUI == null)
        {
            return;
        }
        heritageUI.HideImmediately();
        if (heritageCanvas.transform.parent == null)
        {
            heritageCanvas.transform.SetParent(transform, false);
        }
    }

    //put the animator back to a clean, closed book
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
