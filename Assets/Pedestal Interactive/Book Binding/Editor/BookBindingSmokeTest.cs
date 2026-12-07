using System;
using System.Collections;
using System.Linq;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class BookBindingSmokeTest
{
    private const string Pending = "Bynd.BookBindingSmokeTest.Pending";
    private static IEnumerator check;
    private static double deadline;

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
        if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false))
            return;
        SessionState.EraseBool(Pending);
        check = Test();
        deadline = EditorApplication.timeSinceStartup + 35;
        EditorApplication.update += Advance;
    }

    private static void Advance()
    {
        try
        {
            Require(EditorApplication.timeSinceStartup < deadline, "Play Mode smoke test timed out.");
            if (check.MoveNext())
                return;
            Debug.Log("[Book binding] PLAY MODE PASS: pre-placement gate, anchored spawn, pointer grabs, " +
                "wrong order and out-of-range rejection, three socket locks, preview visibility, seamless swap, " +
                "Animator trigger, event-only Canvas activation, repeat-event guard, and reset.");
        }
        catch (Exception error)
        {
            Debug.LogException(error);
        }
        EditorApplication.update -= Advance;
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
        var hand = Reference<BookTouchInteractor>(data, "touchInteractor");
        var front = Reference<Renderer>(data, "assemblyFrontCover");
        var sockets = new[] { Reference<BookPartSocket>(data, "coverSocket"), Reference<BookPartSocket>(data, "pagesSocket"),
            Reference<BookPartSocket>(data, "stringsSocket") };
        Require(!assembly.activeSelf && !animated.activeSelf && !canvas.gameObject.activeSelf,
            "Stages must be idle before pedestal confirmation.");
        coordinator.OnBookInteractionReady.Invoke();
        Require(!assembly.activeSelf, "An unconfirmed pedestal must not start the book.");

        // Simulate the already positioned pedestal. The installed AR provider and real
        // painting/anchor acquisition are tested separately on a physical device.
        var prefab = Reference<PedestalController>(new SerializedObject(spawner), "pedestalPrefab");
        var pedestal = UnityEngine.Object.Instantiate(prefab);
        pedestal.name = "Smoke Test Pedestal";
        bool raised = false;
        pedestal.onPedestalRaised.AddListener(() => raised = true);
        pedestal.RaisePedestal();
        while (!raised)
            yield return null;
        var marker = pedestal.transform.Find(data.FindProperty("pedestalBookPath").stringValue);
        Require(marker != null && marker.gameObject.activeInHierarchy, "Could not resolve the real pedestal Book slot.");
        var camera = new GameObject("Smoke Test Camera").AddComponent<Camera>();
        camera.transform.position = marker.position + new Vector3(0, .62f, .65f);
        camera.transform.LookAt(marker.position);
        book.InitializeAt(marker, camera);
        Require(book.transform.parent == marker && assembly.activeInHierarchy && !animated.activeSelf,
            "Assembly did not appear at the pedestal's Book slot.");
        foreach (var socket in sockets)
            Require(socket.transform.Find("Preview").gameObject.activeSelf, "Missing initial preview.");
        yield return null;

        Drag(hand, camera, sockets[1], sockets[1].attachTransform.position);
        Require(!sockets[1].IsPlaced, "Pages entered before the cover.");
        Require(!sockets[0].TryDrop(sockets[1].Part), "The cover socket accepted a different part.");
        Drag(hand, camera, sockets[0], sockets[1].Part.transform.position);
        Require(!sockets[0].IsPlaced, "Cover placed outside the release volume.");
        for (int i = 0; i < sockets.Length; i++)
        {
            var socket = sockets[i];
            Require(socket.socketActive, socket.name + " did not unlock at its step.");
            Physics.SyncTransforms();
            Vector3 start = socket.GrabCollider.bounds.center;
            Vector3 end = socket.attachTransform.position;
            Require(hand.BeginDrag(camera.WorldToScreenPoint(start)), "Could not drag " + socket.Part.name);
            Require(hand.MoveDrag(camera.WorldToScreenPoint(Vector3.Lerp(start, end, .6f))),
                "Could not move " + socket.Part.name);
            for (int frame = 0; frame < 4; frame++)
                yield return null;
            Require(hand.IsSelecting(socket.Part) && Vector3.Distance(socket.Part.transform.position, start) > .03f,
                socket.Part.name + " did not stay grabbed and move across frames.");
            hand.ReleaseDrag(camera.WorldToScreenPoint(end));
            Require(socket.IsPlaced && !socket.transform.Find("Preview").gameObject.activeSelf,
                socket.name + " did not lock or hide its preview.");
            Require(Vector3.Distance(socket.Part.transform.position, socket.attachTransform.position) < .001f,
                socket.name + " did not snap to its attach transform.");
            if (i == 0)
                Require(!front.enabled, "Front cover should reveal the paper target.");
            if (i == 1)
                Require(front.enabled, "Front cover should return before the binding step.");
        }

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
        for (int i = 0; i < 5; i++)
            yield return null;
        Require(animator.GetCurrentAnimatorStateInfo(0).IsName("BookOpening"), "Animator did not enter BookOpening.");
        animated.GetComponent<BookAnimationEvents>().OnBookOpeningComplete();
        Require(canvas.gameObject.activeSelf && canvas.transform.parent == null && canvas.transform.childCount == 0,
            "Animation event did not activate the empty HeritageCanvas.");
        animated.GetComponent<BookAnimationEvents>().OnBookOpeningComplete();
        Require(!assembly.activeSelf, "A repeat animation event restarted the assembly.");
        book.ResetAssembly();
        Require(assembly.activeSelf && !animated.activeSelf && !canvas.gameObject.activeSelf
                && sockets[0].socketActive && !sockets[1].socketActive,
            "Reset did not restore the starting stage.");
    }

    private static void Drag(BookTouchInteractor hand, Camera camera, BookPartSocket socket, Vector3 destination)
    {
        Physics.SyncTransforms();
        Vector3 start = camera.WorldToScreenPoint(socket.GrabCollider.bounds.center);
        Require(hand.BeginDrag(start), "Screen ray could not grab " + socket.Part.name);
        Vector3 end = camera.WorldToScreenPoint(destination);
        Require(hand.MoveDrag(end), "Drag plane not reachable for " + socket.Part.name);
        hand.ReleaseDrag(end);
    }

    private static T Reference<T>(SerializedObject data, string name) where T : UnityEngine.Object =>
        (T)data.FindProperty(name).objectReferenceValue;

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException("[Book binding] " + message);
    }
}
