#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Simulation;

internal static class PedestalPlacementSceneAuthoring
{
    private const string ScenePath = "Assets/Scenes/Horizontals_Animation.unity";
    private const string Folder = "Assets/Pedestal Interactive/Pedestal Placement";
    private const string ActionsPath = Folder + "/UI/PedestalPlacementUIActions.asset";
    private const string FontPath = "Assets/MobileARTemplateAssets/UI/Fonts/Inter-Regular_SDF.asset";
    private const string PedestalPath = "Assets/Pedestal Interactive/Prefabs/PedestalRoot.prefab";
    private static readonly Color Ivory = new Color32(250, 245, 234, 255);
    private static readonly Color Ink = new Color32(37, 44, 40, 255);
    private static readonly Color Secondary = new Color32(82, 75, 64, 255);
    private static readonly Color Accent = new Color32(164, 97, 67, 255);

    [MenuItem("Tools/Pedestal Placement/Configure Current Scene")]
    private static void Configure()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Open the saved Horizontals_Animation scene in Edit Mode before configuring placement.");

        if (Find<PedestalPlacementCoordinator>(scene) != null)
        {
            if (KeepScreenSpaceUiModule(scene) && !EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Unity could not save the placement UI override.");
            ValidateScene();
            return;
        }
        if (Find<EventSystem>(scene) != null || scene.GetRootGameObjects().Any(root =>
            root.name == "PedestalPlacementUI" || root.name == "PedestalPlacementSystem"))
            throw new InvalidOperationException("An EventSystem or placement root already exists in this scene.");

        ARSession session = Require(Find<ARSession>(scene), "ARSession");
        ARPlaneManager planes = Require(Find<ARPlaneManager>(scene), "ARPlaneManager");
        ARRaycastManager raycasts = Require(Find<ARRaycastManager>(scene), "ARRaycastManager");
        ARAnchorManager anchors = Require(Find<ARAnchorManager>(scene), "ARAnchorManager");
        ARTrackedImageManager trackedImages = Require(Find<ARTrackedImageManager>(scene), "ARTrackedImageManager");
        MeshRenderer dimmer = Require(Find<ARBackgroundDimmer>(scene), "ARBackgroundDimmer").GetComponent<MeshRenderer>();
        Require(dimmer, "BackgroundDimmer MeshRenderer");
        Camera arCamera = Require(Find<ARCameraManager>(scene), "ARCameraManager").GetComponent<Camera>();
        Require(arCamera, "AR camera");
        TMP_FontAsset font = Require(AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath), "Inter font");
        PedestalController prefab = Require(AssetDatabase.LoadAssetAtPath<GameObject>(PedestalPath), "Pedestal prefab")
            .GetComponent<PedestalController>();
        Require(prefab, "PedestalController on prefab root");

        InputActionAsset actions = CreateUiActions();
        var eventObject = new GameObject("EventSystem");
        eventObject.SetActive(false);
        EventSystem eventSystem = eventObject.AddComponent<EventSystem>();
        InputSystemUIInputModule input = eventObject.AddComponent<InputSystemUIInputModule>();
        input.actionsAsset = actions;
        var actionReferences = AssetDatabase.LoadAllAssetsAtPath(ActionsPath).OfType<InputActionReference>()
            .ToDictionary(reference => reference.action.name);
        input.point = actionReferences["Point"];
        input.leftClick = actionReferences["Click"];
        input.move = actionReferences["Navigate"];
        input.submit = actionReferences["Submit"];
        input.cancel = actionReferences["Cancel"];
        eventObject.SetActive(true);

        var system = new GameObject("PedestalPlacementSystem");
        var spawner = system.AddComponent<PedestalPlacementSpawner>();
        var coordinator = system.AddComponent<PedestalPlacementCoordinator>();
        var canvasObject = new GameObject("PedestalPlacementUI", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(720f, 1280f);
        scaler.matchWidthOrHeight = 0.35f;
        RectTransform safeArea = AddRect("SafeArea", canvas.transform);
        safeArea.gameObject.AddComponent<PedestalPlacementSafeArea>();

        Sprite rounded = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        RectTransform scan = BottomCard("ScanFloorPrompt", safeArea, 84f, rounded);
        TMP_Text scanText = Label("PromptText", scan, font, "Slowly point your device towards the floor.",
            25f, Ink, TextAlignmentOptions.Center);
        Inset(scanText.rectTransform, 22f, 8f);

        RectTransform panel = BottomCard("PlacementPanel", safeArea, 302f, rounded);
        TMP_Text title = Label("PlacementTitle", panel, font, "Is this position comfortable?",
            33f, Ink, TextAlignmentOptions.MidlineLeft);
        title.fontStyle = FontStyles.Bold;
        TopRow(title.rectTransform, 24f, 43f);
        TMP_Text description = Label("PlacementDescription", panel, font,
            "Move the pedestal to a suitable position before continuing.", 23f, Secondary,
            TextAlignmentOptions.TopLeft);
        TopRow(description.rectTransform, 71f, 60f);

        Button move = AddButton("MovePedestalButton", panel, font, rounded, "Move Pedestal", false);
        Button confirm = AddButton("ConfirmPositionButton", panel, font, rounded, "Confirm Position", true);
        ButtonBounds((RectTransform)move.transform, 0f, 0.5f, 24f, 8f);
        ButtonBounds((RectTransform)confirm.transform, 0.5f, 1f, 8f, 24f);
        UnityEventTools.AddPersistentListener(move.onClick, coordinator.EnableMoveMode);
        UnityEventTools.AddPersistentListener(confirm.onClick, coordinator.ConfirmPlacement);

        TMP_Text instructions = Label("MoveInstructions", panel, font, "Drag across the floor to reposition the pedestal.",
            22f, Ink, TextAlignmentOptions.MidlineLeft);
        TopRow(instructions.rectTransform, 207f, 31f);
        TMP_Text status = Label("PlacementStatus", panel, font, string.Empty, 21f, Secondary,
            TextAlignmentOptions.MidlineLeft);
        TopRow(status.rectTransform, 240f, 46f);

        SetReferences(spawner, ("arSession", session), ("arCamera", arCamera), ("planeManager", planes),
            ("raycastManager", raycasts), ("anchorManager", anchors), ("pedestalPrefab", prefab),
            ("placementRaycaster", canvas.GetComponent<GraphicRaycaster>()), ("eventSystem", eventSystem));
        SetReferences(coordinator, ("trackedImageManager", trackedImages), ("dimmerRenderer", dimmer),
            ("spawner", spawner), ("scanFloorPrompt", scan.gameObject), ("scanPromptText", scanText),
            ("placementPanel", panel.gameObject), ("movePedestalButton", move), ("confirmPositionButton", confirm),
            ("moveInstructions", instructions.gameObject), ("placementStatus", status));

        scan.gameObject.SetActive(false);
        panel.gameObject.SetActive(false);
        instructions.gameObject.SetActive(false);
        status.gameObject.SetActive(false);

        KeepScreenSpaceUiModule(scene);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException("Unity could not save the placement scene.");
        ValidateScene();
    }

    [MenuItem("Tools/Pedestal Placement/Validate Scene Wiring")]
    private static void ValidateScene()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
            throw new InvalidOperationException("Open Horizontals_Animation to verify placement wiring.");
        var coordinator = Require(Find<PedestalPlacementCoordinator>(scene), "placement coordinator");
        var spawner = Require(Find<PedestalPlacementSpawner>(scene), "placement spawner");
        ValidateReferences(coordinator, "trackedImageManager", "dimmerRenderer", "spawner",
            "scanFloorPrompt", "scanPromptText", "placementPanel", "movePedestalButton",
            "confirmPositionButton", "moveInstructions", "placementStatus");
        ValidateReferences(spawner, "arSession", "arCamera", "planeManager", "raycastManager",
            "anchorManager", "pedestalPrefab", "placementRaycaster", "eventSystem");
        if (scene.GetRootGameObjects().Sum(root => root.GetComponentsInChildren<EventSystem>(true).Length) != 1)
            throw new InvalidOperationException("Expected exactly one EventSystem in the scene.");
        InputSystemUIInputModule input = Require(Find<InputSystemUIInputModule>(scene), "UI input module");
        if (input.point == null || input.leftClick == null || input.submit == null || input.move == null || input.cancel == null)
            throw new InvalidOperationException("The placement input actions are incomplete.");
        if (!input.isActiveAndEnabled || Find<XRRayInteractor>(scene)?.enableUIInteraction == true)
            throw new InvalidOperationException("The scene's XRI screen-space ray must leave UI input to InputSystemUIInputModule.");

        SerializedObject settings = new SerializedObject(coordinator);
        ValidateButton((Button)settings.FindProperty("movePedestalButton").objectReferenceValue,
            coordinator, nameof(PedestalPlacementCoordinator.EnableMoveMode));
        ValidateButton((Button)settings.FindProperty("confirmPositionButton").objectReferenceValue,
            coordinator, nameof(PedestalPlacementCoordinator.ConfirmPlacement));
        Debug.Log("[Pedestal placement] Scene wiring passed: manager references, prefab, UI actions, both buttons, and one EventSystem.", coordinator);
    }

    private static bool KeepScreenSpaceUiModule(Scene scene)
    {
        XRRayInteractor interactor = Find<XRRayInteractor>(scene);
        if (interactor == null || !interactor.enableUIInteraction)
            return false;

        // XRI would otherwise install XRUIInputModule and disable the screen-space input module.
        interactor.enableUIInteraction = false;
        PrefabUtility.RecordPrefabInstancePropertyModifications(interactor);
        EditorSceneManager.MarkSceneDirty(scene);
        return true;
    }

    [MenuItem("Tools/Pedestal Placement/Test/Aim XR Simulation at Painting")]
    private static void AimAtPainting()
    {
        SimulationCameraPoseProvider simulation = GetSimulationCamera();
        // The environment is a separate runtime scene and its objects can be hidden from global searches.
        var images = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt)
            .Where(scene => scene.isLoaded).SelectMany(scene => scene.GetRootGameObjects())
            .SelectMany(root => root.GetComponentsInChildren<SimulatedTrackedImage>());
        var image = images.FirstOrDefault(candidate => candidate.name == "Horizontals") ?? images.FirstOrDefault();
        Require(image, "Horizontals image in the running XR Simulation environment");
        Vector3 target = image.transform.position;
        Vector3 normal = Vector3.ProjectOnPlane(image.transform.up, Vector3.up).normalized;
        Vector3 position = target + normal * 2.4f + Vector3.up * 0.34f;
        simulation.transform.SetPositionAndRotation(position, Quaternion.LookRotation(target - position, Vector3.up));
    }

    [MenuItem("Tools/Pedestal Placement/Test/Aim XR Simulation at Floor")]
    private static void AimAtFloor()
    {
        SimulationCameraPoseProvider simulation = GetSimulationCamera();
        Vector3 forward = Vector3.ProjectOnPlane(simulation.transform.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < 0.5f)
            forward = Vector3.forward;
        simulation.transform.rotation = Quaternion.LookRotation(forward - Vector3.up * 0.7f, Vector3.up);
    }

    [MenuItem("Tools/Pedestal Placement/Test/Report Runtime State")]
    private static void ReportRuntimeState() => LogRuntimeState(GetSimulationCamera(), "current view");

    private static void LogRuntimeState(SimulationCameraPoseProvider simulation, string view)
    {
        var coordinator = Require(Find<PedestalPlacementCoordinator>(SceneManager.GetActiveScene()), "placement coordinator");
        var spawner = coordinator.GetComponent<PedestalPlacementSpawner>();
        GameObject pedestal = coordinator.SpawnedPedestal;
        string pose = pedestal != null
            ? $"pedestal={pedestal.GetInstanceID()}, position={pedestal.transform.position:F3}, " +
                $"rotation={pedestal.transform.eulerAngles:F3}, target={spawner.PlacementRotation.eulerAngles:F3}, " +
                $"target error={Quaternion.Angle(pedestal.transform.rotation, spawner.PlacementRotation):F3}°, " +
                $"tilt={Vector3.Angle(pedestal.transform.up, Vector3.up):F3}°"
            : "no placement pedestal";
        var anchor = spawner.ConfirmedAnchor;
        var spawnPoint = pedestal != null ? pedestal.transform.Find("PedestalPivot/ItemSpawnPoint") : null;
        bool bookActive = spawnPoint?.Find("Book")?.gameObject.activeInHierarchy == true;
        bool pouchActive = spawnPoint?.Find("Pouch")?.gameObject.activeInHierarchy == true;
        ARPlaneManager planes = Find<ARPlaneManager>(SceneManager.GetActiveScene());
        var planeDescriptions = new List<string>();
        if (planes != null)
        {
            foreach (ARPlane plane in planes.trackables)
                planeDescriptions.Add($"{plane.alignment}/{plane.trackingState} at y={plane.transform.position.y:F3} " +
                    $"({plane.size.x:F2}×{plane.size.y:F2} m, {plane.boundary.Length} vertices)");
        }
        Debug.Log($"[Pedestal placement] {coordinator.State}, {ARSession.state}, {pose}, " +
            $"anchor={(anchor != null ? anchor.trackableId.ToString() : "none")}, " +
            $"bypass={spawner.UsedEditorAnchorBypass}, book={bookActive}, pouch={pouchActive}, " +
            $"{view} camera={simulation.transform.position:F3}, camera rotation={simulation.transform.eulerAngles:F3}. " +
            $"Detected planes: {(planeDescriptions.Count == 0 ? "none" : string.Join(", ", planeDescriptions))}.", coordinator);
    }

    [MenuItem("Tools/Pedestal Placement/Test/Sample Pedestal View Angles")]
    private static void SamplePedestalViewAngles()
    {
        SimulationCameraPoseProvider simulation = GetSimulationCamera();
        var coordinator = Require(Find<PedestalPlacementCoordinator>(SceneManager.GetActiveScene()), "placement coordinator");
        Transform pedestal = Require(coordinator.SpawnedPedestal, "spawned pedestal").transform;
        Vector3 savedPosition = simulation.transform.position;
        Quaternion savedRotation = simulation.transform.rotation;
        Vector3 forward = pedestal.forward;
        Vector3 right = pedestal.right;
        Vector3 lookAt = pedestal.position + Vector3.up * 0.35f;
        var views = new (string Name, Vector3 Offset)[]
        {
            ("left view", forward * 1.3f - right * 0.75f + Vector3.up * 1.05f),
            ("right view", forward * 1.3f + right * 0.75f + Vector3.up * 1.05f),
            ("downward view", forward * 0.55f + Vector3.up * 1.6f)
        };
        int index = 0;
        bool positioned = false;
        double next = EditorApplication.timeSinceStartup;
        EditorApplication.update += SampleNextView;

        void SampleNextView()
        {
            if (!EditorApplication.isPlaying || simulation == null || pedestal == null)
            {
                EditorApplication.update -= SampleNextView;
                return;
            }
            if (EditorApplication.timeSinceStartup < next)
                return;

            if (positioned)
                LogRuntimeState(simulation, views[index++].Name);
            if (index == views.Length)
            {
                simulation.transform.SetPositionAndRotation(savedPosition, savedRotation);
                EditorApplication.update -= SampleNextView;
                return;
            }

            Vector3 position = lookAt + views[index].Offset;
            simulation.transform.SetPositionAndRotation(position, Quaternion.LookRotation(lookAt - position, Vector3.up));
            positioned = true;
            next = EditorApplication.timeSinceStartup + 0.65;
        }
    }

    [MenuItem("Tools/Pedestal Placement/Test/Scan Nearby XR Simulation Floor")]
    private static void ScanNearbyFloor()
    {
        SimulationCameraPoseProvider simulation = GetSimulationCamera();
        Vector3 centre = simulation.transform.position;
        Vector3 forward = Vector3.ProjectOnPlane(simulation.transform.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < 0.5f)
            forward = Vector3.forward;
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        double started = EditorApplication.timeSinceStartup;
        double nextStep = started;
        EditorApplication.update += MoveSimulationCamera;

        void MoveSimulationCamera()
        {
            double now = EditorApplication.timeSinceStartup;
            if (!EditorApplication.isPlaying || simulation == null || now - started > 4.0)
            {
                EditorApplication.update -= MoveSimulationCamera;
                return;
            }
            if (now < nextStep)
                return;

            float angle = (float)(now - started) * 1.8f;
            Vector3 position = centre + right * (Mathf.Sin(angle) * 0.4f) + forward * (Mathf.Cos(angle) * 0.28f);
            Vector3 view = Quaternion.AngleAxis(Mathf.Sin(angle) * 23f, Vector3.up) * forward - Vector3.up * 0.72f;
            simulation.transform.SetPositionAndRotation(position, Quaternion.LookRotation(view, Vector3.up));
            nextStep = now + 0.16;
        }
    }

    private static SimulationCameraPoseProvider GetSimulationCamera()
    {
        if (!EditorApplication.isPlaying || SceneManager.GetActiveScene().path != ScenePath)
            throw new InvalidOperationException("Enter Play Mode in Horizontals_Animation to use the XR Simulation test controls.");
        return Require(UnityEngine.Object.FindAnyObjectByType<SimulationCameraPoseProvider>(), "XR Simulation camera");
    }

    private static void ValidateButton(Button button, PedestalPlacementCoordinator coordinator, string method)
    {
        if (button.onClick.GetPersistentEventCount() != 1 || button.onClick.GetPersistentTarget(0) != coordinator
            || button.onClick.GetPersistentMethodName(0) != method)
            throw new InvalidOperationException($"The scene button {button.name} should invoke {method}.");
    }

    private static InputActionAsset CreateUiActions()
    {
        InputActionAsset existing = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ActionsPath);
        if (existing != null)
            return existing;

        if (!AssetDatabase.IsValidFolder(Folder + "/UI"))
            AssetDatabase.CreateFolder(Folder, "UI");
        var asset = ScriptableObject.CreateInstance<InputActionAsset>();
        var map = new InputActionMap("Placement UI");
        InputAction point = map.AddAction("Point", InputActionType.PassThrough, expectedControlLayout: "Vector2");
        point.AddBinding("<Mouse>/position");
        point.AddBinding("<Touchscreen>/touch*/position");
        InputAction click = map.AddAction("Click", InputActionType.PassThrough, expectedControlLayout: "Button");
        click.AddBinding("<Mouse>/leftButton");
        click.AddBinding("<Touchscreen>/touch*/press");
        InputAction navigate = map.AddAction("Navigate", InputActionType.PassThrough, expectedControlLayout: "Vector2");
        navigate.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
            .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
        InputAction submit = map.AddAction("Submit", InputActionType.Button, "<Keyboard>/enter");
        InputAction cancel = map.AddAction("Cancel", InputActionType.Button, "<Keyboard>/escape");
        asset.AddActionMap(map);
        AssetDatabase.CreateAsset(asset, ActionsPath);
        foreach (InputAction action in map.actions)
        {
            InputActionReference reference = InputActionReference.Create(action);
            reference.name = action.name;
            AssetDatabase.AddObjectToAsset(reference, asset);
        }
        AssetDatabase.SaveAssetIfDirty(asset);
        AssetDatabase.ImportAsset(ActionsPath);
        return AssetDatabase.LoadAssetAtPath<InputActionAsset>(ActionsPath);
    }

    private static T Find<T>(Scene scene) where T : Component => scene.GetRootGameObjects()
        .Select(root => root.GetComponentInChildren<T>(true)).FirstOrDefault(component => component != null);

    private static T Require<T>(T asset, string name) where T : UnityEngine.Object
    {
        if (asset == null)
            throw new InvalidOperationException($"Required placement dependency is missing: {name}.");
        return asset;
    }

    private static void SetReferences(Component component, params (string Field, UnityEngine.Object Value)[] bindings)
    {
        SerializedObject data = new SerializedObject(component);
        foreach (var binding in bindings)
            data.FindProperty(binding.Field).objectReferenceValue = binding.Value;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void ValidateReferences(Component component, params string[] fields)
    {
        SerializedObject data = new SerializedObject(component);
        foreach (string field in fields)
            Require(data.FindProperty(field).objectReferenceValue, $"{component.GetType().Name}.{field}");
    }

    private static RectTransform AddRect(string name, Transform parent)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return rect;
    }

    private static RectTransform BottomCard(string name, Transform parent, float height, Sprite rounded)
    {
        RectTransform rect = AddRect(name, parent);
        rect.anchorMin = new Vector2(0.055f, 0f);
        rect.anchorMax = new Vector2(0.945f, 0f);
        rect.offsetMin = new Vector2(0f, 25f);
        rect.offsetMax = new Vector2(0f, 25f + height);
        AddImage(rect.gameObject, rounded, Ivory, false);
        return rect;
    }

    private static Image AddImage(GameObject target, Sprite sprite, Color colour, bool interactive)
    {
        var image = target.AddComponent<Image>();
        image.sprite = sprite;
        image.type = sprite == null ? Image.Type.Simple : Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 0.65f;
        image.color = colour;
        image.raycastTarget = interactive;
        return image;
    }

    private static TMP_Text Label(string name, Transform parent, TMP_FontAsset font, string copy, float size,
        Color colour, TextAlignmentOptions alignment)
    {
        TMP_Text label = AddRect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font;
        label.text = copy;
        label.fontSize = size;
        label.color = colour;
        label.alignment = alignment;
        label.raycastTarget = false;
        return label;
    }

    private static Button AddButton(string name, Transform parent, TMP_FontAsset font, Sprite rounded,
        string title, bool primary)
    {
        RectTransform rect = AddRect(name, parent);
        var button = rect.gameObject.AddComponent<Button>();
        Color fill = primary ? Accent : new Color32(232, 222, 205, 255);
        button.targetGraphic = AddImage(rect.gameObject, rounded, fill, true);
        ColorBlock colours = button.colors;
        colours.highlightedColor = new Color32(242, 240, 236, 255);
        colours.pressedColor = new Color32(213, 211, 205, 255);
        colours.disabledColor = new Color32(193, 186, 174, 170);
        button.colors = colours;
        TMP_Text label = Label("Label", rect, font, title, 24f, primary ? Color.white : Ink, TextAlignmentOptions.Center);
        label.fontStyle = FontStyles.Bold;
        Inset(label.rectTransform, 8f, 2f);
        return button;
    }

    private static void Inset(RectTransform rect, float x, float y)
    {
        rect.offsetMin = new Vector2(x, y);
        rect.offsetMax = new Vector2(-x, -y);
    }

    private static void TopRow(RectTransform rect, float top, float height)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(24f, -top - height);
        rect.offsetMax = new Vector2(-24f, -top);
    }

    private static void ButtonBounds(RectTransform rect, float left, float right, float leftInset, float rightInset)
    {
        rect.anchorMin = new Vector2(left, 1f);
        rect.anchorMax = new Vector2(right, 1f);
        rect.offsetMin = new Vector2(leftInset, -193f);
        rect.offsetMax = new Vector2(-rightInset, -130f);
    }
}
#endif
