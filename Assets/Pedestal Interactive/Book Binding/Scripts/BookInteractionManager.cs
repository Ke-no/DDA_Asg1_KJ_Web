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

    private enum Phase { Waiting, Assembling, Settling, Opening, Complete }
    private static readonly int OpenBook = Animator.StringToHash("OpenBook");
    private static readonly int IdleClosed = Animator.StringToHash("Base Layer.Idle_Closed");
    private static readonly int OpeningComplete = Animator.StringToHash("OpeningComplete");
    private Phase phase;
    private BookPartSocket[] sockets;
    private int step;
    private Coroutine settling;

    public bool IsAssembling => phase == Phase.Assembling;

    private void Awake() => sockets = new[] { coverSocket, pagesSocket, stringsSocket };

    private void OnEnable()
    {
        foreach (BookPartSocket socket in sockets)
            socket.selectEntered.AddListener(OnSocketSelected);
    }

    private void OnDisable()
    {
        foreach (BookPartSocket socket in sockets)
            socket.selectEntered.RemoveListener(OnSocketSelected);
        if (settling != null)
        {
            StopCoroutine(settling);
            settling = null;
        }
    }

    private void OnDestroy()
    {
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
        touchInteractor.SetCamera(interactionCamera);
        ResetAssembly();
    }

    public void ResetAssembly()
    {
        if (phase == Phase.Waiting && transform.parent == null)
            return;
        phase = Phase.Assembling;
        step = 0;
        if (settling != null)
        {
            StopCoroutine(settling);
            settling = null;
        }
        touchInteractor.CancelDrag();
        heritageCanvas.gameObject.SetActive(false);
        heritageCanvas.transform.SetParent(transform, false);
        if (animatedBook.activeSelf)
        {
            animator.Rebind();
            animator.Play(IdleClosed, 0, 0f);
            animator.Update(0f);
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
        float distance = arCamera != null ? arCamera.farClipPlane : 100f;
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
        animator.SetTrigger(OpenBook);
    }

    public void OnBookOpeningComplete()
    {
        if (phase != Phase.Opening)
            return;
        phase = Phase.Complete;
        animator.SetBool(OpeningComplete, true);
        // Overlay canvases render at the scene root, independently of the AR pedestal.
        heritageCanvas.transform.SetParent(null, false);
        heritageCanvas.gameObject.SetActive(true);
    }
}
