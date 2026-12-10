using System;
using System.Collections;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class PouchShowcaseSmokeTest
{
    private const string PendingKey = "ITD.DDA.PouchShowcase.Pending";
    private static IEnumerator check;
    private static double deadline;
    private static bool waitingForHome;

    static PouchShowcaseSmokeTest() => EditorApplication.playModeStateChanged += OnPlayModeChanged;

    [MenuItem("Tools/Pouch Showcase/Run Play Mode Smoke Test")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Start the pouch showcase test from Edit Mode.");
        PouchShowcaseAuthoring.VerifyOpenScene();
        SessionState.SetBool(PendingKey, true);
        EditorApplication.EnterPlaymode();
    }

    private static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(PendingKey, false))
            return;

        SessionState.EraseBool(PendingKey);
        waitingForHome = false;
        deadline = EditorApplication.timeSinceStartup + 24d;
        check = Test();
        EditorApplication.update += Advance;
    }

    private static void Advance()
    {
        try
        {
            Require(EditorApplication.timeSinceStartup < deadline, "Play Mode smoke test timed out.");
            if (waitingForHome)
            {
                if (SceneManager.GetActiveScene().path == "Assets/Scenes/StartScreenScene.unity")
                {
                    Debug.Log("[Pouch showcase] PLAY MODE PASS — original pouch instance, preserved custom colours, " +
                        "actual completion event, looping showcase, hidden AR input, one scanned-button sound, " +
                        "black fade and StartScreenScene load.");
                    Finish();
                }
                return;
            }

            if (check.MoveNext())
                return;
            waitingForHome = true;
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            Finish();
        }
    }

    private static IEnumerator Test()
    {
        yield return null;
        yield return null;

        Scene scene = SceneManager.GetSceneByName("Horizontals_Animation");
        PouchPedestalLink link = scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<PouchPedestalLink>(true)).Single();
        GameObject originalPouches = link.gameObject;
        int instanceId = originalPouches.GetInstanceID();
        var end = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<HorizontalsExperienceEnd>(true)).Single();
        var input = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ExperienceAimInput>(true)).Single();
        PouchAnimationEvents animationEvents = originalPouches.GetComponent<PouchAnimationEvents>();
        Animator animator = originalPouches.GetComponent<Animator>();
        var ui = end.GetComponentInChildren<PouchRedemptionUI>(true);
        CanvasGroup rootGroup = end.GetComponent<CanvasGroup>();
        Transform blackScreen = end.transform.Find("Black Screen");
        int completionEvents = 0;
        animationEvents.OnPouchAnimationCompleted.AddListener(() => completionEvents++);

        var anchor = new GameObject("Pouch Showcase Smoke Test Anchor").transform;
        SceneManager.MoveGameObjectToScene(anchor.gameObject, scene);
        Camera arCamera = input.GetComponent<PedestalPlacementCoordinator>()
            .GetComponentInChildren<Camera>(true);
        anchor.position = arCamera != null ? arCamera.transform.position + arCamera.transform.forward * .65f : Vector3.zero;
        anchor.rotation = Quaternion.identity;
        originalPouches.transform.SetParent(anchor, false);
        originalPouches.transform.localPosition = new Vector3(.0069626495f, .03183993f, -.003153677f);
        originalPouches.transform.localRotation = Quaternion.Euler(58f, 0f, 0f);
        originalPouches.transform.localScale = Vector3.one * .45699742f;
        originalPouches.SetActive(true);

        Color[] colors = { new(.68f, .16f, .20f), new(.18f, .38f, .27f), new(.82f, .62f, .25f) };
        PouchColorTarget[] targets = { link.Big, link.Medium, link.Small };
        var propertyId = Shader.PropertyToID("_BaseColor");
        var block = new MaterialPropertyBlock();
        for (int index = 0; index < targets.Length; index++)
        {
            targets[index].ApplyColor(colors[index]);
            MeshRenderer renderer = targets[index].GetComponentInChildren<MeshRenderer>(true);
            renderer.GetPropertyBlock(block);
            Require(ColorApproximately(block.GetColor(propertyId), colors[index]), "A test colour did not reach its renderer.");
        }

        Require(rootGroup.alpha == 0f && ui.PanelGroup.alpha == 0f && !ui.IsShowing && !end.IsReturning,
            "The redemption UI must stay hidden until the Animation Event fires.");
        animationEvents.BeginCompletion();
        double completionDeadline = EditorApplication.timeSinceStartup + 2d;
        while (!animationEvents.IsFinished && EditorApplication.timeSinceStartup < completionDeadline)
            yield return null;

        Require(animationEvents.IsFinished && completionEvents == 1,
            "The real completion clip did not deliver exactly one Animation Event.");
        Require(ui.IsShowing && input.IsShowcaseLocked && !end.IsReturning,
            "The completion event did not reveal redemption while disabling AR input.");
        bool sawFade = false;
        double fadeDeadline = EditorApplication.timeSinceStartup + 2d;
        while (ui.PanelGroup.alpha < .999f && EditorApplication.timeSinceStartup < fadeDeadline)
        {
            sawFade |= ui.PanelGroup.alpha > .02f && ui.PanelGroup.alpha < .98f;
            Require(!ui.PanelGroup.interactable && !ui.PanelGroup.blocksRaycasts,
                "The redemption button became interactive before the fade ended.");
            yield return null;
        }
        Require(sawFade && ui.PanelGroup.interactable && ui.PanelGroup.blocksRaycasts && ui.ScannedButton.interactable,
            "The panel did not finish its fade and enable the collection button.");

        int showcaseHash = Animator.StringToHash("PouchShowcase");
        while (animator.GetCurrentAnimatorStateInfo(0).shortNameHash != showcaseHash)
            yield return null;
        Transform slotAnchor = anchor;
        Vector3 fixedAnchorPosition = slotAnchor.position;
        Quaternion fixedAnchorRotation = slotAnchor.rotation;
        float closedLoopHeight = .03183993f;
        double loopDeadline = EditorApplication.timeSinceStartup + 12d;
        bool completedTwoLoops = false;
        while (EditorApplication.timeSinceStartup < loopDeadline)
        {
            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            float cycle = state.normalizedTime - Mathf.Floor(state.normalizedTime);
            if (state.normalizedTime >= 2f && cycle < .06f)
            {
                completedTwoLoops = true;
                break;
            }
            Require(Mathf.Abs(anchor.position.x - fixedAnchorPosition.x) < .0001f
                && Mathf.Abs(anchor.position.y - fixedAnchorPosition.y) < .0001f
                && Mathf.Abs(anchor.position.z - fixedAnchorPosition.z) < .0001f
                && Quaternion.Angle(anchor.rotation, fixedAnchorRotation) < .01f,
                "The pedestal slot anchor moved during the showcase.");
            Require(originalPouches.GetInstanceID() == instanceId,
                "The showcase replaced or instantiated another pouch assembly.");
            for (int index = 0; index < targets.Length; index++)
            {
                MeshRenderer renderer = targets[index].GetComponentInChildren<MeshRenderer>(true);
                renderer.GetPropertyBlock(block);
                Require(ColorApproximately(block.GetColor(propertyId), colors[index]),
                    "A custom colour changed during the showcase.");
            }
            yield return null;
        }
        Require(completedTwoLoops && Mathf.Abs(originalPouches.transform.localPosition.y - closedLoopHeight) < .004f,
            "The looped animation drifted away from its pedestal-relative starting position.");
        Require(!end.IsReturning && !blackScreen.gameObject.activeSelf,
            "The completion event started the homepage transition automatically.");

        yield return null;
        ExecuteEvents.Execute(ui.ScannedButton.gameObject,
            new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left },
            ExecuteEvents.pointerClickHandler);
        ExecuteEvents.Execute(ui.ScannedButton.gameObject,
            new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left },
            ExecuteEvents.pointerClickHandler);
        Require(ui.HasSubmitted && !ui.ScannedButton.interactable && end.IsReturning,
            "The scan button did not submit once and start the existing return transition.");
        Require(blackScreen.gameObject.activeSelf && link.gameObject.GetComponentInChildren<PouchColorTarget>(true) != null,
            "The black transition did not reuse the existing screen or it lost the pouch.");
        AudioSource uiAudio = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<AudioSource>(true))
            .FirstOrDefault(source => source.gameObject.name == "UI Audio");
        Require(uiAudio != null && uiAudio.isPlaying, "The scan button did not play the scene UI sound.");
        waitingForHome = true;
    }

    private static bool ColorApproximately(Color first, Color second) =>
        Mathf.Abs(first.r - second.r) < .002f && Mathf.Abs(first.g - second.g) < .002f
        && Mathf.Abs(first.b - second.b) < .002f;

    private static void Finish()
    {
        EditorApplication.update -= Advance;
        check = null;
        waitingForHome = false;
        if (EditorApplication.isPlaying)
            EditorApplication.ExitPlaymode();
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException("[Pouch showcase] " + message);
    }
}
