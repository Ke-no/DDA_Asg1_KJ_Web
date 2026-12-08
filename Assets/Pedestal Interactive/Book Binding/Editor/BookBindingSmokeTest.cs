using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[InitializeOnLoad]
public static class BookBindingSmokeTest
{
    private const string Pending = "Bynd.BookBindingSmokeTest.Pending";
    private const string ExitCode = "Bynd.BookBindingSmokeTest.ExitCode";
    private static IEnumerator check;
    private static double deadline;
    private static int lastFrame;
    private static bool wasRunningInBackground;
    private static string stage;

    static BookBindingSmokeTest() => EditorApplication.playModeStateChanged += WhenPlayModeChanges;

    [MenuItem("Tools/Book Binding/Run Play Mode Smoke Test")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Start this smoke test from Edit Mode.");
        BookBindingAuthoring.VerifyScene();
        SessionState.SetBool(Pending, true);
        EditorApplication.EnterPlaymode();
    }

    private static void WhenPlayModeChanges(PlayModeStateChange state)
    {
        int exitCode = SessionState.GetInt(ExitCode, -1);
        if (Application.isBatchMode && state == PlayModeStateChange.EnteredEditMode && exitCode >= 0)
        {
            SessionState.EraseInt(ExitCode);
            EditorApplication.delayCall += () => EditorApplication.Exit(exitCode);
        }
        if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false))
            return;
        SessionState.EraseBool(Pending);
        wasRunningInBackground = Application.runInBackground;
        Application.runInBackground = true;
        lastFrame = -1;
        stage = "startup";
        check = Test();
        deadline = EditorApplication.timeSinceStartup + 90;
        EditorApplication.update += Advance;
    }

    private static void Advance()
    {
        if (lastFrame == Time.frameCount && EditorApplication.timeSinceStartup < deadline)
            return;
        lastFrame = Time.frameCount;
        int exitCode = 0;
        try
        {
            Require(EditorApplication.timeSinceStartup < deadline, $"Play Mode smoke test timed out during {stage}.");
            if (check.MoveNext())
                return;
            Debug.Log("[Book binding] PLAY MODE PASS — exclusive placement UI, real pedestal and sockets, " +
                "Animator-driven opening and closing events, matching poses, fades, all four pages and exits, " +
                "assembly reset, one descent, one swap, one second rise, and no visible or orphaned heritage UI.");
        }
        catch (Exception error)
        {
            exitCode = 1;
            Debug.LogException(error);
        }
        EditorApplication.update -= Advance;
        Application.runInBackground = wasRunningInBackground;
        if (Application.isBatchMode)
            SessionState.SetInt(ExitCode, exitCode);
        if (EditorApplication.isPlaying)
            EditorApplication.ExitPlaymode();
    }

    private static IEnumerator Test()
    {
        yield return null;
        var book = UnityEngine.Object.FindAnyObjectByType<BookInteractionManager>();
        var coordinator = UnityEngine.Object.FindAnyObjectByType<PedestalPlacementCoordinator>();
        var spawner = UnityEngine.Object.FindAnyObjectByType<PedestalPlacementSpawner>();
        var data = new SerializedObject(book);
        var assembly = Reference<GameObject>(data, "assemblyStage");
        var animated = Reference<GameObject>(data, "animatedBook");
        var animator = Reference<Animator>(data, "animator");
        var canvas = Reference<Canvas>(data, "heritageCanvas");
        var heritage = Reference<BookHeritageUI>(data, "heritageUI");
        var hand = Reference<BookTouchInteractor>(data, "touchInteractor");
        var front = Reference<Renderer>(data, "assemblyFrontCover");
        var sockets = new[] { Reference<BookPartSocket>(data, "coverSocket"), Reference<BookPartSocket>(data, "pagesSocket"),
            Reference<BookPartSocket>(data, "stringsSocket") };
        Require(!assembly.activeSelf && !animated.activeSelf && !canvas.gameObject.activeSelf,
            "Stages must be idle before pedestal confirmation.");
        coordinator.OnBookInteractionReady.Invoke();
        Require(!assembly.activeSelf, "An unconfirmed pedestal must not start the book.");

        stage = "independent heritage exit checks";
        foreach (var frame in TestOtherExitPages(heritage))
            yield return frame;

        // Use the real pedestal prefab and callbacks. Inject a simulated placement result
        // because the editor may have no tracked image, floor plane, or AR anchor provider.
        stage = "placement and first rise";
        var prefab = Reference<PedestalController>(new SerializedObject(spawner), "pedestalPrefab");
        var pedestal = UnityEngine.Object.Instantiate(prefab);
        pedestal.name = "Smoke Test Pedestal";
        SetField(spawner, "pedestal", pedestal);
        SetField(coordinator, "observedPedestal", pedestal);
        Bind(pedestal.onPedestalRaised, coordinator, "OnPedestalRaised");
        Bind(pedestal.onPedestalLowered, coordinator, "OnPedestalLowered");
        Bind(pedestal.onItemSwapped, coordinator, "OnItemSwapped");
        SetPlacementState(coordinator, PedestalPlacementCoordinator.ExperienceState.RaisingPedestal);
        pedestal.RaisePedestal();
        while (coordinator.State != PedestalPlacementCoordinator.ExperienceState.AwaitingPlacement)
            yield return null;
        TestPlacementPanels(coordinator, spawner);
        var marker = pedestal.transform.Find(data.FindProperty("pedestalBookPath").stringValue);
        Require(marker != null && marker.gameObject.activeInHierarchy, "Could not resolve the real pedestal Book slot.");
        var camera = new GameObject("Smoke Test Camera").AddComponent<Camera>();
        camera.transform.position = marker.position + new Vector3(0, .62f, .65f);
        camera.transform.LookAt(marker.position);
        data.FindProperty("arCamera").objectReferenceValue = camera;
        data.ApplyModifiedPropertiesWithoutUndo();
        SetField(spawner, "confirmed", true);
        SetPlacementState(coordinator, PedestalPlacementCoordinator.ExperienceState.BookInteraction);
        coordinator.OnBookInteractionReady.Invoke();
        Require(book.transform.parent == marker && assembly.activeInHierarchy && !animated.activeSelf,
            "Assembly did not appear at the pedestal's Book slot.");
        foreach (var socket in sockets)
            Require(socket.transform.Find("Preview").gameObject.activeSelf, "Missing initial preview.");
        yield return null;

        stage = "book assembly";
        Drag(hand, camera, sockets[1], sockets[1].attachTransform.position);
        Require(!sockets[1].IsPlaced, "Pages entered before the cover.");
        Require(!sockets[0].TryDrop(sockets[1].Part), "The cover socket accepted a different part.");
        Drag(hand, camera, sockets[0], sockets[1].Part.transform.position);
        Require(!sockets[0].IsPlaced, "Cover placed outside the release volume.");

        var startPoses = sockets.Select(socket => new Pose(socket.Part.transform.position, socket.Part.transform.rotation)).ToArray();
        Drag(hand, camera, sockets[0], sockets[0].attachTransform.position);
        Require(sockets[0].IsPlaced && sockets[1].socketActive, "Cover did not unlock pages before reset.");
        Physics.SyncTransforms();
        Require(hand.BeginDrag(Aim(camera, sockets[1].GrabCollider.bounds.center)), "Could not start a page drag before reset.");
        book.ResetAssembly();
        Require(book.IsAssembling && !hand.IsSelecting(sockets[1].Part) && front.enabled && sockets[0].socketActive
            && !sockets[1].socketActive && !sockets[2].socketActive && !canvas.gameObject.activeSelf,
            "Reset did not cancel the drag and restore the initial assembly step.");
        for (int i = 0; i < sockets.Length; i++)
        {
            Require(!sockets[i].IsPlaced && sockets[i].transform.Find("Preview").gameObject.activeSelf,
                "Reset left a socket selected or its preview hidden.");
            Transform part = sockets[i].Part.transform;
            Require(Vector3.Distance(startPoses[i].position, part.position) < .001f
                && Quaternion.Angle(startPoses[i].rotation, part.rotation) < .1f,
                "Reset did not return " + part.name + " to its starting pose.");
        }

        for (int i = 0; i < sockets.Length; i++)
        {
            var socket = sockets[i];
            Require(socket.socketActive, socket.name + " did not unlock at its step.");
            Physics.SyncTransforms();
            Vector3 start = socket.GrabCollider.bounds.center;
            Vector3 end = socket.attachTransform.position;
            Require(hand.BeginDrag(Aim(camera, start)), "Could not drag " + socket.Part.name);
            Require(hand.MoveDrag(Aim(camera, Vector3.Lerp(start, end, .6f))),
                "Could not move " + socket.Part.name);
            for (int frame = 0; frame < 4; frame++)
                yield return null;
            Require(hand.IsSelecting(socket.Part) && Vector3.Distance(socket.Part.transform.position, start) > .03f,
                socket.Part.name + " did not stay grabbed and move across frames.");
            hand.ReleaseDrag(Aim(camera, end));
            Require(socket.IsPlaced && !socket.transform.Find("Preview").gameObject.activeSelf,
                socket.name + " did not lock or hide its preview.");
            Require(Vector3.Distance(socket.Part.transform.position, socket.attachTransform.position) < .001f,
                socket.name + " did not snap to its attach transform.");
            if (i == 0)
                Require(!front.enabled, "Front cover should reveal the paper target.");
            if (i == 1)
                Require(front.enabled, "Front cover should return before the binding step.");
        }

        stage = "book opening and heritage navigation";
        var closedPose = CapturePose(animated);
        var expectedOpen = SamplePose(animated, animator.runtimeAnimatorController.animationClips
            .Single(clip => clip.name == "BookOpenIdle"));
        var partCenters = sockets.Select(socket => socket.Part.GetComponentsInChildren<MeshRenderer>()
            .ToDictionary(item => item.name, item => item.bounds.center)).ToArray();
        for (int i = 0; i < 8 && !animated.activeSelf; i++)
            yield return null;
        Require(!assembly.activeSelf && animated.activeSelf && !canvas.gameObject.activeSelf,
            "The final stage swap, or initial Canvas visibility, was incorrect.");
        foreach (var mesh in animated.GetComponentsInChildren<MeshRenderer>())
        {
            Vector3 center = partCenters.Single(group => group.ContainsKey(mesh.name))[mesh.name];
            Require(Vector3.Distance(center, mesh.bounds.center) < .002f, "Visible jump at mesh " + mesh.name);
        }
        bool openingObserved = false;
        while (!canvas.gameObject.activeSelf)
        {
            openingObserved |= animator.GetCurrentAnimatorStateInfo(0).IsName("BookOpening");
            yield return null;
        }
        Require(openingObserved && canvas.transform.parent == null, "The opening event did not activate the overlay.");
        var ui = new SerializedObject(heritage);
        var group = Reference<CanvasGroup>(ui, "canvasGroup");
        var next = Reference<Button>(ui, "nextButton");
        var previous = Reference<Button>(ui, "previousButton");
        var exit = Reference<Button>(ui, "exitButton");
        CheckPage(ui, 0);
        bool intermediate = false;
        while (group.alpha < 1f || !group.interactable)
        {
            Require(!group.blocksRaycasts, "Fade-in intercepted raycasts before it finished.");
            intermediate |= group.alpha > .01f && group.alpha < .99f;
            yield return null;
        }
        Require(intermediate && group.blocksRaycasts, "Fade-in did not finish with input enabled.");
        Require(animator.GetCurrentAnimatorStateInfo(0).IsName("Idle_Open"), "The opening event did not enter open idle.");
        ComparePose(expectedOpen, CapturePose(animated), .001f, .08f, "Open idle");
        for (int i = 1; i < 4; i++) { Click(next); CheckPage(ui, i); }
        for (int i = 2; i >= 0; i--) { Click(previous); CheckPage(ui, i); }
        for (int i = 1; i < 4; i++) Click(next);
        CheckPage(ui, 3);

        stage = "book closing and pouch transition";
        var pouch = marker.parent.Find("Pouch").gameObject;
        float raisedY = marker.parent.parent.localPosition.y;
        int lowered = 0, swapped = 0, pouchReady = 0;
        bool loweredWithBook = false, swappedAfterDescent = false;
        pedestal.onPedestalLowered.AddListener(() =>
        {
            lowered++;
            loweredWithBook = marker.gameObject.activeSelf && !pouch.activeSelf;
        });
        pedestal.onItemSwapped.AddListener(() =>
        {
            swapped++;
            swappedAfterDescent = lowered == 1 && !marker.gameObject.activeSelf && pouch.activeSelf;
        });
        coordinator.OnPouchInteractionReady.AddListener(() => pouchReady++);
        Click(exit);
        exit.onClick.Invoke(); // Force a duplicate request past the Button's Selectable check.
        next.onClick.Invoke();
        CheckPage(ui, 3);
        Require(!group.interactable && !group.blocksRaycasts, "Exit did not immediately disable UI input.");
        intermediate = false;
        while (canvas.gameObject.activeSelf)
        {
            Require(animator.GetCurrentAnimatorStateInfo(0).IsName("Idle_Open"), "Closing began before fade-out ended.");
            intermediate |= group.alpha > .01f && group.alpha < .99f;
            yield return null;
        }
        Require(intermediate && group.alpha == 0 && canvas.transform.parent == book.transform, "The overlay did not fade and reattach.");
        while (!animator.GetCurrentAnimatorStateInfo(0).IsName("BookClosing"))
            yield return null;
        ComparePose(expectedOpen, CapturePose(animated), .002f, 3f, "Start of reverse");
        Require(coordinator.CanInteractWithBook, "The pedestal moved before closing finished.");
        while (coordinator.State != PedestalPlacementCoordinator.ExperienceState.TransitioningToPouch)
            yield return null;
        // No event method is called by this test. The Animator must drive both endpoints.
        ComparePose(closedPose, CapturePose(animated), .001f, .10f, "Closed at descent");
        Require(animated.activeInHierarchy && marker.gameObject.activeInHierarchy && !pouch.activeSelf,
            "The book must remain visible when the closing event starts the descent.");
        while (coordinator.State != PedestalPlacementCoordinator.ExperienceState.PouchInteraction)
            yield return null;
        Require(lowered == 1 && swapped == 1 && pouchReady == 1 && loweredWithBook && swappedAfterDescent,
            "Expected exactly one descent with the book, swap, and second rise.");
        var pouchAssembly = pouch.GetComponentInChildren<PouchPedestalLink>();
        var pouchControllers = UnityEngine.Object.FindObjectsByType<PouchColoringController>(FindObjectsSortMode.None);
        Require(pouch.activeInHierarchy && pouch.transform.childCount == 1 && pouchAssembly != null
            && pouchAssembly.transform.parent == pouch.transform && pouchControllers.Length == 1 && pouchControllers[0].CanAim
            && Mathf.Abs(marker.parent.parent.localPosition.y - raisedY) < .001f,
            "The original pouch must end raised, with one ready colouring controller.");
        Require(!canvas.gameObject.activeInHierarchy && !group.blocksRaycasts && !animated.activeInHierarchy,
            "Book or heritage overlay remained active after the swap.");
    }

    private static System.Collections.Generic.IEnumerable<object> TestOtherExitPages(BookHeritageUI template)
    {
        var ui = UnityEngine.Object.Instantiate(template.gameObject).GetComponent<BookHeritageUI>();
        var data = new SerializedObject(ui);
        var group = Reference<CanvasGroup>(data, "canvasGroup");
        var next = Reference<Button>(data, "nextButton");
        var exit = Reference<Button>(data, "exitButton");
        int exits = 0, completed = 0;
        ui.ExitRequested += () =>
        {
            exits++;
            ui.FadeOut(() => completed++);
        };
        for (int page = 0; page < 3; page++)
        {
            ui.Show();
            CheckPage(data, 0);
            while (!group.interactable) yield return null;
            for (int i = 0; i < page; i++) Click(next);
            CheckPage(data, page);
            Click(exit);
            exit.onClick.Invoke();
            Require(!group.blocksRaycasts, "A fading Canvas still blocked input.");
            while (ui.gameObject.activeSelf) yield return null;
            Require(exits == page + 1 && completed == exits && group.alpha == 0, "Exit or reset failed on a heritage page.");
        }
        UnityEngine.Object.Destroy(ui.gameObject);
    }

    private static void TestPlacementPanels(PedestalPlacementCoordinator coordinator, PedestalPlacementSpawner spawner)
    {
        var data = new SerializedObject(coordinator);
        var panel = Reference<GameObject>(data, "placementPanel");
        var move = Reference<GameObject>(data, "moveInstructions");
        var status = Reference<GameObject>(data, "placementStatusPanel");
        var confirm = Reference<Button>(data, "confirmPositionButton");
        var done = move.GetComponentInChildren<Button>(true);
        Require(panel.activeInHierarchy && !move.activeSelf, "AwaitingPlacement must show only confirmation.");
        for (int i = 0; i < 2; i++)
        {
            SetPlacementState(coordinator, PedestalPlacementCoordinator.ExperienceState.MovingPedestal);
            Require(!panel.activeInHierarchy && !confirm.gameObject.activeInHierarchy && move.activeInHierarchy
                && !status.activeInHierarchy && (bool)GetField(spawner, "moveMode"), "Placement and movement UI overlapped.");
            var pointer = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(null, confirm.transform.position)
            };
            var hits = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Require(hits.All(hit => !hit.gameObject.transform.IsChildOf(panel.transform)), "Hidden confirmation blocked input.");
            Click(done);
            Require(panel.activeInHierarchy && !move.activeSelf && !(bool)GetField(spawner, "moveMode")
                && coordinator.State == PedestalPlacementCoordinator.ExperienceState.AwaitingPlacement,
                "Done moving did not restore confirmation and cancel drag mode.");
        }
        SetPlacementState(coordinator, PedestalPlacementCoordinator.ExperienceState.ConfirmingPlacement);
        Require(!panel.activeSelf && !move.activeSelf && status.activeInHierarchy && !confirm.interactable,
            "Confirmation did not hide the previous controls while showing progress.");
        SetPlacementState(coordinator, PedestalPlacementCoordinator.ExperienceState.BookInteraction);
        Require(!panel.activeSelf && !move.activeSelf && !status.activeSelf && !(bool)GetField(spawner, "moveMode"),
            "Placement UI or movement survived into BookInteraction.");
    }

    private static void CheckPage(SerializedObject data, int page)
    {
        var pages = data.FindProperty("pages");
        for (int i = 0; i < pages.arraySize; i++)
            Require(((GameObject)pages.GetArrayElementAtIndex(i).objectReferenceValue).activeSelf == (i == page), "Wrong page visible.");
        Require(Reference<TMP_Text>(data, "pageIndicator").text == $"{page + 1} / {pages.arraySize}"
            && Reference<Button>(data, "previousButton").interactable == (page > 0)
            && Reference<Button>(data, "nextButton").interactable == (page < pages.arraySize - 1), "Navigation state is incorrect.");
    }

    private static void Click(Button button)
    {
        Require(button.gameObject.activeInHierarchy && button.IsInteractable(), "Button is unavailable: " + button.name);
        ExecuteEvents.Execute(button.gameObject, new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left },
            ExecuteEvents.pointerClickHandler);
    }

    private static (string name, Vector3 position, Quaternion rotation)[] CapturePose(GameObject root) =>
        root.GetComponentsInChildren<Transform>(true).Select(node => (node.name, node.localPosition, node.localRotation)).ToArray();

    private static (string name, Vector3 position, Quaternion rotation)[] SamplePose(GameObject root, AnimationClip clip)
    {
        var snapshot = UnityEngine.Object.Instantiate(root, root.transform.parent);
        clip.SampleAnimation(snapshot, 0);
        var result = CapturePose(snapshot);
        UnityEngine.Object.DestroyImmediate(snapshot);
        return result;
    }

    private static void ComparePose((string name, Vector3 position, Quaternion rotation)[] expected,
        (string name, Vector3 position, Quaternion rotation)[] actual, float positionLimit, float angleLimit, string phase)
    {
        Require(expected.Length == actual.Length, "Unexpected pose hierarchy.");
        for (int i = 0; i < expected.Length; i++)
        {
            float position = Vector3.Distance(expected[i].position, actual[i].position);
            float angle = Quaternion.Angle(expected[i].rotation, actual[i].rotation);
            Require(position < positionLimit && angle < angleLimit,
                $"{phase}: {actual[i].name} changed by {position:F6} m and {angle:F3} degrees.");
        }
    }

    private static void SetPlacementState(PedestalPlacementCoordinator coordinator, PedestalPlacementCoordinator.ExperienceState state) =>
        coordinator.GetType().GetMethod("SetState", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(coordinator, new object[] { state });

    private static void Bind(UnityEvent output, PedestalPlacementCoordinator coordinator, string method) =>
        output.AddListener((UnityAction)Delegate.CreateDelegate(typeof(UnityAction), coordinator,
            coordinator.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)));

    private static object GetField(object target, string name) =>
        target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);

    private static void SetField(object target, string name, object value) =>
        target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

    private static void Drag(BookTouchInteractor hand, Camera camera, BookPartSocket socket, Vector3 destination)
    {
        Physics.SyncTransforms();
        Ray start = Aim(camera, socket.GrabCollider.bounds.center);
        Require(hand.BeginDrag(start), "Centre ray could not grab " + socket.Part.name);
        Ray end = Aim(camera, destination);
        Require(hand.MoveDrag(end), "Drag plane not reachable for " + socket.Part.name);
        hand.ReleaseDrag(end);
    }

    private static Ray Aim(Camera camera, Vector3 point)
    {
        camera.transform.LookAt(point);
        return camera.ViewportPointToRay(new Vector3(.5f, .5f, 0f));
    }

    private static T Reference<T>(SerializedObject data, string name) where T : UnityEngine.Object =>
        (T)data.FindProperty(name).objectReferenceValue;

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException("[Book binding] " + message);
    }
}
