using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;

public static class BookBindingAuthoring
{
    private const string Folder = "Assets/Pedestal Interactive/Book Binding/";
    internal const string ScenePath = "Assets/Scenes/Horizontals_Animation.unity";
    private const string PrefabPath = Folder + "Prefabs/BookExperience.prefab";
    private static readonly Color Ivory = new Color32(250, 244, 231, 248);
    private static readonly Color Ink = new Color32(49, 33, 25, 255);
    private static readonly Color Brown = new Color32(100, 63, 43, 255);
    private static readonly Color Sand = new Color32(232, 218, 198, 255);
    private static readonly Color Muted = new Color32(116, 88, 69, 255);

    [MenuItem("Tools/Book Binding/Configure Existing Scene")]
    public static void Configure()
    {
        OpenTargetSceneInBatch();
        Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Exit Play Mode before setup.");
        var scene = EditorSceneManager.GetActiveScene();
        Require(scene.path == ScenePath, "Open Horizontals_Animation for setup.");
        BookInteractionManager instance = SceneComponent<BookInteractionManager>();
        var placement = SceneComponent<PedestalPlacementCoordinator>();
        var placementData = new SerializedObject(placement);
        var placementPanel = Reference<GameObject>(placementData, "placementPanel");
        Sprite panelSprite = placementPanel.GetComponent<Image>().sprite;
        TMP_FontAsset font = placementPanel.GetComponentInChildren<TMP_Text>(true).font;
        ConfigureClipsAndController();

        GameObject prefab = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            var book = prefab.GetComponent<BookInteractionManager>();
            var data = new SerializedObject(book);
            var canvas = Reference<Canvas>(data, "heritageCanvas");
            if (canvas.GetComponent<BookHeritageUI>() == null)
            {
                ConfigureHeritage(canvas, book, panelSprite, font);
                Require(PrefabUtility.SaveAsPrefabAsset(prefab, PrefabPath) != null, "BookExperience save failed.");
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefab);
        }

        var instanceData = new SerializedObject(instance);
        var animated = Reference<GameObject>(instanceData, "animatedBook");
        var active = new SerializedObject(animated).FindProperty("m_IsActive");
        if (active.boolValue && active.prefabOverride)
            PrefabUtility.RevertPropertyOverride(active, InteractionMode.AutomatedAction);
        Require(!animated.activeSelf, "AnimatedBook must inherit the prefab's inactive startup state.");
        ConfigurePlacementUi(placement, placementData, placementPanel, panelSprite, font);
        if (scene.isDirty)
            Require(EditorSceneManager.SaveScene(scene), "Could not save the existing scene.");
        AssetDatabase.SaveAssets();
        VerifyScene();
        Debug.Log("[Book binding] Completed setup in the existing scene, prefab, and controller.");
    }

    private static void ConfigureClipsAndController()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Folder + "BookOpening.controller");
        var opening = AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + "BookOpening.anim");
        var idle = AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + "BookOpenIdle.anim");
        Require(controller != null && opening != null && idle != null, "Existing book animations are required.");
        var machine = controller.layers[0].stateMachine;
        var openingState = State(machine, "BookOpening");
        var openIdleState = State(machine, "Idle_Open");
        var closedIdleState = State(machine, "Idle_Closed");
        Require(openingState.motion == opening, "Keep the authored clip on BookOpening.");
        var existingClosing = machine.states.SingleOrDefault(child => child.state.name == "BookClosing").state;
        if (existingClosing != null)
            return; // The Animator and clips are editable after the first setup.

        var bindings = AnimationUtility.GetCurveBindings(opening);
        Require(bindings.Length > 0 && AnimationUtility.GetObjectReferenceCurveBindings(opening).Length == 0,
            "The opening clip must contain transform curves.");
        var source = bindings.Select(binding => AnimationUtility.GetEditorCurve(opening, binding)).ToArray();
        float poseLength = Mathf.Max(idle.length, 1f / opening.frameRate);
        foreach (var binding in AnimationUtility.GetCurveBindings(idle).Except(bindings))
            AnimationUtility.SetEditorCurve(idle, binding, null);
        AnimationUtility.SetEditorCurves(idle, bindings, source.Select(curve =>
            AnimationCurve.Constant(0f, poseLength, curve.Evaluate(opening.length))).ToArray());
        SetLoopOff(idle);
        EditorUtility.SetDirty(idle);

        var closedPose = NewClip("BookClosedPose", opening.frameRate);
        AnimationUtility.SetEditorCurves(closedPose, bindings, source.Select(curve =>
            AnimationCurve.Constant(0f, 1f / opening.frameRate, curve.Evaluate(0f))).ToArray());
        SetLoopOff(closedPose);

        var closing = NewClip("BookClosing", opening.frameRate);
        AnimationUtility.SetEditorCurves(closing, bindings, source.Select(curve => Reverse(curve, opening.length)).ToArray());
        SetLoopOff(closing);
        AnimationUtility.SetAnimationEvents(closing, new[] {
            new AnimationEvent { time = closing.length, functionName = nameof(BookAnimationEvents.OnBookClosingComplete) },
        });
        Require(Mathf.Abs(closing.length - opening.length) < .0001f, "Reversed clip duration changed.");
        EditorUtility.SetDirty(closing);

        var closingState = machine.AddState("BookClosing", new Vector3(415, 145));
        closingState.motion = closing;
        closedIdleState.motion = closedPose;
        openIdleState.motion = idle;
        machine.defaultState = closedIdleState;
        foreach (ChildAnimatorState child in machine.states)
        {
            child.state.writeDefaultValues = false;
            EditorUtility.SetDirty(child.state);
        }
        controller.AddParameter("CloseBook", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("ClosingComplete", AnimatorControllerParameterType.Trigger);
        AddTransition(openIdleState, closingState, "CloseBook");
        AddTransition(closingState, closedIdleState, "ClosingComplete");
        EditorUtility.SetDirty(controller);
    }

    private static AnimationCurve Reverse(AnimationCurve source, float duration)
    {
        var keys = source.keys.Reverse().Select(key =>
        {
            // Time reversal swaps the tangent sides, negates their slopes, and keeps the weights.
            WeightedMode weights = WeightedMode.None;
            if ((key.weightedMode & WeightedMode.In) != 0) weights |= WeightedMode.Out;
            if ((key.weightedMode & WeightedMode.Out) != 0) weights |= WeightedMode.In;
            float time = Mathf.Clamp(duration - key.time, 0f, duration);
            return new Keyframe(time, key.value, ReverseSlope(key.outTangent), ReverseSlope(key.inTangent),
                key.outWeight, key.inWeight) { weightedMode = weights };
        }).ToArray();
        return new AnimationCurve(keys) { preWrapMode = source.postWrapMode, postWrapMode = source.preWrapMode };
    }

    private static float ReverseSlope(float slope) => float.IsInfinity(slope) ? slope : -slope;

    private static AnimationClip NewClip(string name, float rate)
    {
        string path = Folder + name + ".anim";
        Require(AssetDatabase.LoadMainAssetAtPath(path) == null, "An asset already exists at " + path);
        var clip = new AnimationClip { name = name, frameRate = rate };
        AssetDatabase.CreateAsset(clip, path);
        return clip;
    }

    private static void SetLoopOff(AnimationClip clip)
    {
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = false;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
    }

    private static void ConfigureHeritage(Canvas canvas, BookInteractionManager book, Sprite sprite, TMP_FontAsset font)
    {
        Require(canvas.transform.childCount == 2 && canvas.transform.Find("Image") != null
            && canvas.transform.Find("Text (TMP)") != null, "HeritageCanvas contents changed before setup.");
        UnityEngine.Object.DestroyImmediate(canvas.transform.Find("Image").gameObject);
        UnityEngine.Object.DestroyImmediate(canvas.transform.Find("Text (TMP)").gameObject);
        var group = canvas.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;
        var ui = canvas.gameObject.AddComponent<BookHeritageUI>();

        RectTransform safe = Rect("SafeArea", canvas.transform);
        Stretch(safe);
        safe.gameObject.AddComponent<PedestalPlacementSafeArea>();
        RectTransform panel = Rect("HeritagePanel", safe);
        Anchored(panel, new Vector2(.05f, 0f), new Vector2(.95f, 0f), new Vector2(0f, 260f), new Vector2(0f, 468f));
        Card(panel, sprite, Ivory);
        var stack = panel.gameObject.AddComponent<VerticalLayoutGroup>();
        stack.padding = new RectOffset(28, 28, 22, 22);
        stack.spacing = 12;
        stack.childControlWidth = stack.childControlHeight = true;
        stack.childForceExpandWidth = true;
        stack.childForceExpandHeight = false;

        RectTransform header = Row("Header", panel, 64);
        var brand = Text("Title", header, "BYND ARTISAN", font, 24, Muted, TextAlignmentOptions.MidlineLeft);
        brand.fontStyle = FontStyles.Bold;
        brand.characterSpacing = 4;
        Layout(brand.rectTransform, flexibleWidth: 1);
        Button exit = MakeButton("ExitButton", header, "Exit", font, sprite, Sand, Ink);
        Layout((RectTransform)exit.transform, preferredWidth: 124);

        RectTransform content = Rect("PageContainer", panel);
        Layout(content, flexibleHeight: 1);
        string[] names = { "Page01_Beginnings", "Page02_Heritage", "Page03_Bookbinding", "Page04_ModernDesign" };
        string[] titles = { "The Beginnings", "A Heritage of Craftsmanship", "The Art of Bookbinding",
            "From Tradition to Modern Design" };
        string[] descriptions = {
            "A notebook begins with familiar materials: paper, cover material and thread. Bynd Artisan brings together bookbinding and leather craftsmanship in objects made for everyday use.",
            "Craft skills grow through practice. Cutting, folding and stitching by hand teaches a maker how each material behaves. Passing on those skills lets new makers build on them.",
            "You just assembled the three parts of a notebook. The covers protect the paper, the pages give it purpose, and the binding thread holds the pieces together so the notebook can open.",
            "A traditional technique can make room for something personal. Colour, texture and small design choices give each object its own character. A pouch offers another way to explore those choices.",
        };
        var pages = new GameObject[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            RectTransform page = Rect(names[i], content);
            Stretch(page);
            RectTransform heading = Text("Title", page, titles[i], font, 39, Ink, TextAlignmentOptions.TopLeft, 31).rectTransform;
            Anchored(heading, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -43), new Vector2(0, 86));
            heading.GetComponent<TMP_Text>().fontStyle = FontStyles.Bold;
            RectTransform description = Text("Description", page, descriptions[i], font, 29, Ink, TextAlignmentOptions.TopLeft, 22).rectTransform;
            Stretch(description);
            description.offsetMax = new Vector2(0, -90);
            pages[i] = page.gameObject;
            page.gameObject.SetActive(i == 0);
        }

        RectTransform nav = Row("Navigation", panel, 68);
        Button previous = MakeButton("PreviousButton", nav, "Previous", font, sprite, Sand, Ink);
        Layout((RectTransform)previous.transform, flexibleWidth: 1, minWidth: 136);
        previous.interactable = false;
        var indicator = Text("PageIndicator", nav, "1 / 4", font, 24, Muted, TextAlignmentOptions.Center);
        Layout(indicator.rectTransform, preferredWidth: 96);
        Button next = MakeButton("NextButton", nav, "Next", font, sprite, Brown, Color.white);
        Layout((RectTransform)next.transform, flexibleWidth: 1, minWidth: 136);
        SetReferences(ui, ("previousButton", previous), ("nextButton", next), ("pageIndicator", indicator),
            ("exitButton", exit), ("canvasGroup", group));
        var uiData = new SerializedObject(ui);
        var array = uiData.FindProperty("pages");
        array.arraySize = pages.Length;
        for (int i = 0; i < pages.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = pages[i];
        uiData.ApplyModifiedPropertiesWithoutUndo();
        SetReferences(book, ("heritageUI", ui));
    }

    private static void ConfigurePlacementUi(PedestalPlacementCoordinator placement, SerializedObject data,
        GameObject panel, Sprite sprite, TMP_FontAsset font)
    {
        var instructions = Reference<GameObject>(data, "moveInstructions");
        if (instructions.name == "MovementPanel")
            return;
        Transform safe = panel.transform.parent;
        RectTransform move = Rect("MovementPanel", safe);
        Anchored(move, new Vector2(.055f, 0f), new Vector2(.945f, 0f), new Vector2(0, 129), new Vector2(0, 190));
        Card(move, sprite, Ivory);
        instructions.transform.SetParent(move, false);
        var prompt = instructions.GetComponent<TMP_Text>();
        prompt.text = "Drag the pedestal to move";
        prompt.alignment = TextAlignmentOptions.Center;
        Anchored(prompt.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0,-50), new Vector2(-40,64));
        instructions.SetActive(true);
        var done = MakeButton("DoneMovingButton", move, "Done moving", font, sprite, Brown, Color.white);
        Anchored((RectTransform)done.transform, new Vector2(.5f, 0), new Vector2(.5f, 0),
            new Vector2(0, 56), new Vector2(232, 68));
        UnityEventTools.AddPersistentListener(done.onClick, placement.FinishMoveMode);
        move.gameObject.SetActive(false);

        RectTransform status = Rect("PlacementStatusPanel", safe);
        Anchored(status, new Vector2(.055f, 0f), new Vector2(.945f, 0f), new Vector2(0, 377), new Vector2(0, 66));
        Card(status, sprite, Ivory);
        var statusText = Reference<TMP_Text>(data, "placementStatus");
        statusText.rectTransform.SetParent(status, false);
        Stretch(statusText.rectTransform);
        statusText.rectTransform.offsetMin = new Vector2(14, 4);
        statusText.rectTransform.offsetMax = new Vector2(-14, -4);
        statusText.raycastTarget = false;
        statusText.gameObject.SetActive(true);
        status.gameObject.SetActive(false);
        SetReferences(placement, ("moveInstructions", move.gameObject), ("placementStatusPanel", status.gameObject));
        EditorSceneManager.MarkSceneDirty(placement.gameObject.scene);
    }

    [MenuItem("Tools/Book Binding/Verify Scene References")]
    public static void VerifyScene()
    {
        OpenTargetSceneInBatch();
        Require(EditorSceneManager.GetActiveScene().path == ScenePath, "Open Horizontals_Animation for verification.");
        var manager = new SerializedObject(SceneComponent<BookInteractionManager>());
        foreach (string name in new[] { "placement", "arCamera", "assemblyStage", "touchInteractor", "coverSocket",
            "pagesSocket", "stringsSocket", "assemblyFrontCover", "animatedBook", "animatedBookRoot", "frontCover",
            "spine", "animator", "heritageCanvas", "heritageUI" })
            Require(manager.FindProperty(name).objectReferenceValue != null, "Missing book reference: " + name);
        var animated = Reference<GameObject>(manager, "animatedBook");
        var assembly = Reference<GameObject>(manager, "assemblyStage");
        var canvas = Reference<Canvas>(manager, "heritageCanvas");
        var ui = new SerializedObject(Reference<BookHeritageUI>(manager, "heritageUI"));
        Require(!animated.activeSelf && !assembly.activeSelf && !canvas.gameObject.activeSelf, "Book stages must start inactive.");
        Require(animated.GetComponent<BookAnimationEvents>() != null && canvas.renderMode == RenderMode.ScreenSpaceOverlay,
            "Missing Animator relay or overlay Canvas.");
        var group = Reference<CanvasGroup>(ui, "canvasGroup");
        Require(group != null && group.alpha == 0 && !group.blocksRaycasts && !group.interactable, "Canvas must start transparent.");
        foreach (string name in new[] { "previousButton", "nextButton", "pageIndicator", "exitButton" })
            Require(ui.FindProperty(name).objectReferenceValue != null, "Missing UI reference: " + name);
        var pages = ui.FindProperty("pages");
        Require(pages.arraySize >= 4 && Enumerable.Range(0, pages.arraySize).All(i =>
            pages.GetArrayElementAtIndex(i).objectReferenceValue != null), "Heritage pages are incomplete.");
        var meshes = animated.GetComponentsInChildren<MeshRenderer>(true);
        Require(meshes.Length == 12 && meshes.Select(mesh => mesh.sharedMaterial).Distinct().Count() == 1,
            "Animated book meshes must retain the shared material.");
        foreach (var socket in assembly.GetComponentsInChildren<BookPartSocket>(true))
            Require(socket.interactionManager != null && socket.Part.interactionManager == socket.interactionManager
                && socket.Part.GetComponent<Rigidbody>().isKinematic, "Incomplete XR wiring on " + socket.name);
        Require(SceneComponents<EventSystem>().Length == 1, "The scene must share one EventSystem.");
        var aim = new SerializedObject(SceneComponent<ExperienceAimInput>());
        Require(Reference<Camera>(aim, "arCamera") == Reference<Camera>(manager, "arCamera")
            && Reference<BookInteractionManager>(aim, "book") == manager.targetObject
            && Reference<AimReticle>(aim, "reticlePrefab") != null,
            "Shared spatial input must use the book, the AR camera and the reticle prefab.");
        var coordinator = Reference<PedestalPlacementCoordinator>(manager, "placement");
        Require(Enumerable.Range(0, coordinator.OnBookInteractionReady.GetPersistentEventCount()).Any(i =>
            coordinator.OnBookInteractionReady.GetPersistentMethodName(i) == nameof(BookInteractionManager.BeginAfterPlacement)),
            "The pedestal ready event is missing its book listener.");
        var placement = new SerializedObject(coordinator);
        var move = Reference<GameObject>(placement, "moveInstructions");
        var panel = Reference<GameObject>(placement, "placementPanel");
        Require(move.transform.parent == panel.transform.parent && Reference<GameObject>(placement, "placementStatusPanel") != null,
            "Placement and move UI must have separate roots and a status panel.");
        VerifyAnimator(Reference<Animator>(manager, "animator"));
        Debug.Log("[Book binding] Scene, XR, Heritage UI, placement panels, clip bindings and events verified.");
    }

    private static void VerifyAnimator(Animator animator)
    {
        Require(animator.runtimeAnimatorController is AnimatorController, "Missing Book Animator Controller.");
        var controller = (AnimatorController)animator.runtimeAnimatorController;
        var machine = controller.layers[0].stateMachine;
        var closed = State(machine, "Idle_Closed");
        var opening = State(machine, "BookOpening");
        var open = State(machine, "Idle_Open");
        var closing = State(machine, "BookClosing");
        Require(machine.defaultState == closed && machine.states.All(child => !child.state.writeDefaultValues),
            "Animator needs a closed default and consistent Write Defaults.");
        foreach (var entry in new[] { (closed, opening, "OpenBook"), (opening, open, "OpeningComplete"),
            (open, closing, "CloseBook"), (closing, closed, "ClosingComplete") })
            Require(entry.Item1.transitions.Any(t => t.destinationState == entry.Item2 && !t.hasExitTime
                && t.conditions.Any(c => c.parameter == entry.Item3)), "Missing transition for " + entry.Item3);
        VerifyEvent((AnimationClip)opening.motion, nameof(BookAnimationEvents.OnBookOpeningComplete));
        VerifyEvent((AnimationClip)closing.motion, nameof(BookAnimationEvents.OnBookClosingComplete));
        var source = (AnimationClip)opening.motion;
        foreach (var binding in AnimationUtility.GetCurveBindings(source))
        {
            Require(binding.path.Length == 0 || animator.transform.Find(binding.path) != null,
                "Animation binding path no longer resolves: " + binding.path);
            var a = AnimationUtility.GetEditorCurve(source, binding);
            float end = a.Evaluate(source.length);
            float start = a.Evaluate(0f);
            Require(Holds((AnimationClip)open.motion, binding, end) && Holds((AnimationClip)closed.motion, binding, start),
                "Pose clip does not hold " + binding.path + " " + binding.propertyName);
            var reverse = (AnimationClip)closing.motion;
            var reversed = AnimationUtility.GetEditorCurve(reverse, binding);
            Require(reversed != null && Mathf.Abs(reversed.Evaluate(0f) - end) < .001f
                && Mathf.Abs(reversed.Evaluate(reverse.length) - start) < .001f, "Closing endpoint mismatch.");
        }
    }

    private static bool Holds(AnimationClip clip, EditorCurveBinding binding, float expected)
    {
        if (clip == null)
            return false;
        var curve = AnimationUtility.GetEditorCurve(clip, binding);
        return curve != null && curve.keys.All(key => Mathf.Abs(key.value - expected) < .001f);
    }

    private static void VerifyEvent(AnimationClip clip, string method)
    {
        Require(clip != null && !clip.isLooping && AnimationUtility.GetAnimationEvents(clip)
            .Count(e => e.functionName == method && Mathf.Abs(e.time - clip.length) < .018f) == 1,
            "Expected one non-looping completion event for " + method);
    }

    private static AnimatorState State(AnimatorStateMachine machine, string name) =>
        machine.states.Single(child => child.state.name == name).state;

    private static void AddTransition(AnimatorState from, AnimatorState to, string parameter)
    {
        var transition = from.AddTransition(to);
        transition.hasExitTime = false;
        transition.hasFixedDuration = true;
        transition.duration = 0;
        transition.AddCondition(AnimatorConditionMode.If, 0, parameter);
    }

    private static RectTransform Rect(string name, Transform parent)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    private static void Anchored(RectTransform rect, Vector2 minimum, Vector2 maximum, Vector2 position, Vector2 size)
    {
        rect.anchorMin = minimum;
        rect.anchorMax = maximum;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static void Stretch(RectTransform rect) => Anchored(rect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

    private static RectTransform Row(string name, Transform parent, int height)
    {
        RectTransform rect = Rect(name, parent);
        Layout(rect, preferredHeight: height);
        var row = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
        row.spacing = 12;
        row.childControlWidth = row.childControlHeight = row.childForceExpandHeight = true;
        row.childForceExpandWidth = false;
        row.childAlignment = TextAnchor.MiddleLeft;
        return rect;
    }

    private static void Layout(RectTransform rect, float preferredWidth = -1, float preferredHeight = -1,
        float flexibleWidth = -1, float flexibleHeight = -1, float minWidth = -1)
    {
        var element = rect.gameObject.AddComponent<LayoutElement>();
        element.preferredWidth = preferredWidth;
        element.preferredHeight = preferredHeight;
        element.flexibleWidth = flexibleWidth;
        element.flexibleHeight = flexibleHeight;
        element.minWidth = minWidth;
    }

    private static Image Card(RectTransform rect, Sprite sprite, Color color)
    {
        var bg = rect.gameObject.AddComponent<Image>();
        bg.sprite = sprite;
        bg.type = Image.Type.Sliced;
        bg.color = color;
        bg.raycastTarget = false;
        return bg;
    }

    private static TextMeshProUGUI Text(string name, Transform parent, string content, TMP_FontAsset font, float size,
        Color color, TextAlignmentOptions alignment, float minimumSize = 0)
    {
        var text = Rect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
        text.font = font;
        text.text = content;
        text.color = color;
        text.fontSize = size;
        text.alignment = alignment;
        text.raycastTarget = false;
        if (minimumSize > 0)
        {
            text.enableAutoSizing = true;
            text.fontSizeMin = minimumSize;
            text.fontSizeMax = size;
        }
        return text;
    }

    private static Button MakeButton(string name, Transform parent, string label, TMP_FontAsset font, Sprite sprite,
        Color color, Color labelColor)
    {
        RectTransform rect = Rect(name, parent);
        var bg = Card(rect, sprite, Color.white);
        bg.raycastTarget = true;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = bg;
        button.colors = new ColorBlock
        {
            normalColor = color,
            highlightedColor = Color.Lerp(color, Color.white, .14f),
            selectedColor = Color.Lerp(color, Color.white, .14f),
            pressedColor = Color.Lerp(color, Color.black, .20f),
            disabledColor = new Color32(202, 189, 174, 255),
            colorMultiplier = 1,
            fadeDuration = .12f,
        };
        Stretch(Text("Label", rect, label, font, 26, labelColor, TextAlignmentOptions.Center, 21).rectTransform);
        return button;
    }

    internal static void OpenTargetSceneInBatch()
    {
        if (Application.isBatchMode && EditorSceneManager.GetActiveScene().path != ScenePath)
            EditorSceneManager.OpenScene(ScenePath);
    }

    private static T[] SceneComponents<T>() where T : Component => EditorSceneManager.GetActiveScene()
        .GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();

    private static T SceneComponent<T>() where T : Component => SceneComponents<T>().Single();

    private static T Reference<T>(SerializedObject data, string name) where T : UnityEngine.Object =>
        (T)data.FindProperty(name).objectReferenceValue;

    private static void SetReferences(UnityEngine.Object target, params (string name, UnityEngine.Object value)[] fields)
    {
        var data = new SerializedObject(target);
        foreach (var field in fields) data.FindProperty(field.name).objectReferenceValue = field.value;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
