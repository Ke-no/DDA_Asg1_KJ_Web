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

    public bool IsAssembling => phase == Phase.Assembling;
    public BookTouchInteractor TouchInteractor => touchInteractor;
    public float DragRayDistance => arCamera != null ? arCamera.farClipPlane : 100f;

    private void Awake()
    {
        sockets = new[] { coverSocket, pagesSocket, stringsSocket };
        heritageUI.SetButtonAudio(placement.UiPressAudio);
        // The Book slot goes inactive during the swap, before the ready event on the second rise.
        placement.OnPouchInteractionReady.AddListener(OnPouchReady);
    }

    private void OnEnable()
    {
        foreach (BookPartSocket socket in sockets)
            socket.selectEntered.AddListener(OnSocketSelected);
        heritageUI.ExitRequested += ExitHeritage;
    }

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

    private void OnDestroy()
    {
        if (placement != null)
            placement.OnPouchInteractionReady.RemoveListener(OnPouchReady);
        if (heritageCanvas != null && heritageCanvas.transform.parent == null)
            Destroy(heritageCanvas.gameObject);
    }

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

    private void RefreshAssembly()
    {
        for (int i = 0; i < sockets.Length; i++)
            sockets[i].SetCurrent(i == step);
        // The paper target is inside the closed cover. Reveal it only during that step.
        assemblyFrontCover.enabled = step != 1;
    }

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

    private void ExitHeritage()
    {
        if (phase != Phase.ViewingHeritage)
            return;
        phase = Phase.ExitingHeritage;
        heritageUI.FadeOut(BeginClosing);
    }

    private void BeginClosing()
    {
        if (phase != Phase.ExitingHeritage)
            return;
        HideHeritage();
        phase = Phase.Closing;
        animator.SetTrigger(CloseBook);
    }

    public void OnBookClosingComplete()
    {
        if (phase != Phase.Closing || !placement.CanInteractWithBook || !placement.IsPlacementConfirmed)
            return;
        phase = Phase.TransitioningToPouch;
        animator.SetTrigger(ClosingComplete);
        placement.CompleteBookInteraction();
    }

    private void OnPouchReady()
    {
        if (phase == Phase.TransitioningToPouch)
            phase = Phase.Complete;
    }

    private void HideHeritage()
    {
        if (heritageUI == null)
            return;
        heritageUI.HideImmediately();
        if (heritageCanvas.transform.parent == null)
            heritageCanvas.transform.SetParent(transform, false);
    }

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
