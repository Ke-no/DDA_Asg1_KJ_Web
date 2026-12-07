using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public static class BookBindingAuthoring
{
    private const string Folder = "Assets/Pedestal Interactive/Book Binding";
    private const string ScenePath = "Assets/Scenes/Horizontals_Animation.unity";
    private const string PrefabPath = Folder + "/Prefabs/BookExperience.prefab";
    private const string ControllerPath = Folder + "/BookOpening.controller";
    private const string PreviewPath = Folder + "/Materials/BookSocketPreview.mat";
    private static readonly string[] PageOrder =
    {
        "Page.003", "Page.004", "Page.005", "Page.007", "Page.006", "Page.002", "Page.001", "Page"
    };

    [MenuItem("Tools/Book Binding/Configure Existing Scene")]
    public static void Configure()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Exit Play Mode before configuring the scene.");

        var scene = EditorSceneManager.GetActiveScene();
        Require(scene.path == ScenePath, "Open Horizontals_Animation before configuring the book.");
        Require(scene.GetRootGameObjects().All(root => root.GetComponent<BookInteractionManager>() == null),
            "The scene already contains BookExperience. Edit the existing prefab and scene references.");

        GameObject model = scene.GetRootGameObjects().Single(root => root.name == "Bynd_Artisan_Book");
        var modelParts = model.GetComponentsInChildren<MeshRenderer>(true);
        Require(modelParts.Length == 12, "The scene's configured book must contain 12 mesh renderers.");
        Material shared = modelParts[0].sharedMaterial;
        Require(shared != null && modelParts.All(renderer =>
                renderer.sharedMaterials.Length == 1 && renderer.sharedMaterial == shared),
            "The configured scene book must share the same existing atlas material.");

        var coordinator = SceneComponent<PedestalPlacementCoordinator>();
        var spawner = SceneComponent<PedestalPlacementSpawner>();
        var spawnData = new SerializedObject(spawner);
        var pedestal = (PedestalController)spawnData.FindProperty("pedestalPrefab").objectReferenceValue;
        var marker = (GameObject)new SerializedObject(pedestal).FindProperty("book").objectReferenceValue;
        var camera = (Camera)spawnData.FindProperty("arCamera").objectReferenceValue;
        var canvasScaler = scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<CanvasScaler>(true)).First();
        string spawnPath = AnimationUtility.CalculateTransformPath(marker.transform, pedestal.transform);

        Transform back = ModelPart(modelParts, "BookCover_Bottom", "BookCover");
        Transform front = ModelPart(modelParts, "FrontCover", "Front");
        Transform spine = ModelPart(modelParts, "Spine");
        Transform strings = ModelPart(modelParts, "Strings");
        Transform[] pages = PageOrder.Select(name => ModelPart(modelParts, name)).ToArray();
        Require(front.parent == spine && spine.parent == back && pages.All(page => page.parent == spine),
            "Unexpected cover or page hierarchy on the existing scene book.");
        Require(!EditorUtility.IsPersistent(model), "Expected the editable scene book, not the source FBX.");

        Material previewMaterial = CreatePreviewMaterial();
        AnimatorController openingController = CreateController();
        var experience = new GameObject("BookExperience");
        var manager = experience.AddComponent<BookInteractionManager>();

        Transform animated = Child("AnimatedBook", experience.transform);
        Bounds whole = CombineBounds(modelParts);
        animated.localPosition = new Vector3(-whole.center.x, .003f - whole.min.y, -whole.center.z);
        model.transform.SetParent(animated, false);
        // The edited scene put stitches under Spine. Keep the same world pose under the common book root.
        strings.SetParent(model.transform, true);

        Transform assembly = Child("AssemblyStage", experience.transform);
        Transform partGroup = Child("GrabbableParts", assembly);
        Transform socketGroup = Child("Sockets", assembly);
        Transform startGroup = Child("StartPositions", assembly);
        BookPartSocket covers = MakePart("Cover", new[] { back, spine, front },
            new Vector3(-.21f, 0f, .045f), partGroup, socketGroup, startGroup, previewMaterial);
        BookPartSocket paper = MakePart("Pages", pages,
            new Vector3(.21f, 0f, .045f), partGroup, socketGroup, startGroup, previewMaterial);
        BookPartSocket binding = MakePart("Strings", new[] { strings },
            new Vector3(.19f, 0f, -.19f), partGroup, socketGroup, startGroup, previewMaterial);

        var hand = Child("BookTouchInteractor", assembly).gameObject.AddComponent<BookTouchInteractor>();
        hand.attachTransform = Child("DragAttach", hand.transform);
        hand.keepSelectedTargetValid = true;
        SetReferences(hand, ("book", manager));

        var animator = animated.gameObject.AddComponent<Animator>();
        animator.runtimeAnimatorController = openingController;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        var relay = animated.gameObject.AddComponent<BookAnimationEvents>();
        SetReferences(relay, ("book", manager));

        var canvasObject = new GameObject("HeritageCanvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(experience.transform, false);
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = canvasScaler.referenceResolution;
        scaler.screenMatchMode = canvasScaler.screenMatchMode;
        scaler.matchWidthOrHeight = canvasScaler.matchWidthOrHeight;

        var coverVisual = covers.Part.transform.Find(front.name).GetComponent<Renderer>();
        SetReferences(manager, ("assemblyStage", assembly.gameObject), ("touchInteractor", hand),
            ("coverSocket", covers), ("pagesSocket", paper), ("stringsSocket", binding),
            ("assemblyFrontCover", coverVisual), ("animatedBook", animated.gameObject),
            ("animatedBookRoot", model.transform), ("frontCover", front), ("spine", spine),
            ("animator", animator), ("heritageCanvas", canvas));
        var managerData = new SerializedObject(manager);
        var order = managerData.FindProperty("orderedPages");
        order.arraySize = pages.Length;
        for (int i = 0; i < pages.Length; i++)
            order.GetArrayElementAtIndex(i).objectReferenceValue = pages[i];
        managerData.ApplyModifiedPropertiesWithoutUndo();
        assembly.gameObject.SetActive(false);
        animated.gameObject.SetActive(false);
        canvasObject.SetActive(false);

        var prefab = PrefabUtility.SaveAsPrefabAsset(experience, PrefabPath);
        Require(prefab != null, "BookExperience prefab could not be saved.");
        UnityEngine.Object.DestroyImmediate(experience);
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        var activeManager = instance.GetComponent<BookInteractionManager>();

        var xr = SceneComponents<XRInteractionManager>().FirstOrDefault();
        if (xr == null)
        {
            // This AR rig provides tracking and raycasts. It has no XRI manager.
            xr = Child("Book XR Interaction Manager", coordinator.transform)
                .gameObject.AddComponent<XRInteractionManager>();
        }
        foreach (var socket in instance.GetComponentsInChildren<BookPartSocket>(true))
        {
            socket.interactionManager = xr;
            socket.Part.interactionManager = xr;
            PrefabUtility.RecordPrefabInstancePropertyModifications(socket);
            PrefabUtility.RecordPrefabInstancePropertyModifications(socket.Part);
        }
        var activeHand = instance.GetComponentInChildren<BookTouchInteractor>(true);
        activeHand.interactionManager = xr;
        PrefabUtility.RecordPrefabInstancePropertyModifications(activeHand);
        SetReferences(activeManager, ("placement", coordinator), ("arCamera", camera));
        var data = new SerializedObject(activeManager);
        data.FindProperty("pedestalBookPath").stringValue = spawnPath;
        data.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.RecordPrefabInstancePropertyModifications(activeManager);
        UnityEventTools.AddPersistentListener(coordinator.OnBookInteractionReady, activeManager.BeginAfterPlacement);
        EditorUtility.SetDirty(coordinator);
        EditorSceneManager.MarkSceneDirty(scene);
        Require(EditorSceneManager.SaveScene(scene), "Could not save the existing Horizontals_Animation scene.");
        AssetDatabase.SaveAssets();
        Selection.activeGameObject = instance;
        Debug.Log("[Book binding] Existing Horizontals_Animation scene configured and saved.", instance);
        VerifyScene();
    }

    [MenuItem("Tools/Book Binding/Verify Scene References")]
    public static void VerifyScene()
    {
        Require(EditorSceneManager.GetActiveScene().path == ScenePath, "Open Horizontals_Animation for verification.");
        var book = SceneComponent<BookInteractionManager>();
        var data = new SerializedObject(book);
        foreach (var field in new[] { "placement", "arCamera", "assemblyStage", "touchInteractor", "coverSocket",
                     "pagesSocket", "stringsSocket", "assemblyFrontCover", "animatedBook", "animatedBookRoot",
                     "frontCover", "spine", "animator", "heritageCanvas" })
            Require(data.FindProperty(field).objectReferenceValue != null, "Missing book reference: " + field);
        var animated = (GameObject)data.FindProperty("animatedBook").objectReferenceValue;
        var canvas = (Canvas)data.FindProperty("heritageCanvas").objectReferenceValue;
        var parts = animated.GetComponentsInChildren<MeshRenderer>(true);
        Require(parts.Length == 12 && parts.Select(part => part.sharedMaterial).Distinct().Count() == 1,
            "Animated meshes must share one material.");
        Require(!animated.activeSelf && !canvas.gameObject.activeSelf && canvas.transform.childCount == 0,
            "Animated book and empty canvas must start inactive.");
        var tabs = book.GetComponentsInChildren<BookPartSocket>(true);
        Require(tabs.Length == 3 && tabs.All(tab => tab.interactionManager != null
                    && tab.Part.interactionManager == tab.interactionManager
                    && tab.Part.GetComponent<Rigidbody>().isKinematic
                    && tab.Part.GetComponent<BoxCollider>() != null), "Incomplete XR socket or grab references.");
        var array = data.FindProperty("orderedPages");
        Require(array.arraySize == PageOrder.Length && PageOrder.Select((name, i) =>
                array.GetArrayElementAtIndex(i).objectReferenceValue.name == name).All(match => match),
            "Incorrect page order.");
        var controller = (AnimatorController)animated.GetComponent<Animator>().runtimeAnimatorController;
        Require(controller.parameters.Any(parameter => parameter.name == "OpenBook"
                    && parameter.type == AnimatorControllerParameterType.Trigger)
                && controller.layers[0].stateMachine.states.Length == 3, "Animator setup incomplete.");
        Require(SceneComponents<EventSystem>().Length == 1, "Unexpected EventSystem count.");
        Require(SceneComponent<PedestalPlacementCoordinator>().OnBookInteractionReady.GetPersistentEventCount() > 0,
            "Missing pedestal activation event.");
        var normal = (TextureImporter)AssetImporter.GetAtPath(Folder + "/Textures/Book_All_Normal.png");
        Require(normal.textureType == TextureImporterType.NormalMap, "The existing atlas normal must be a Normal Map.");
        Debug.Log("[Book binding] Scene references, material, Normal Map import, XR, Animator, page order, and empty Canvas verified.", book);
    }

    private static BookPartSocket MakePart(string name, Transform[] meshes, Vector3 startOffset,
        Transform partGroup, Transform socketGroup, Transform startGroup, Material previewMaterial)
    {
        Bounds bounds = CombineBounds(meshes.Select(mesh => mesh.GetComponent<Renderer>()));
        Transform part = Child(name + "Part", partGroup);
        part.position = bounds.center;
        Transform socket = Child(name + "Socket", socketGroup);
        socket.position = bounds.center;
        Transform start = Child(name + "Start", startGroup);
        start.position = bounds.center + startOffset;

        Transform preview = Child("Preview", socket);
        preview.gameObject.layer = 2; // Ignore Raycast. The meshes have no colliders.
        foreach (Transform mesh in meshes)
        {
            CopyVisual(mesh, part, mesh.GetComponent<MeshRenderer>().sharedMaterial);
            var ghost = CopyVisual(mesh, preview, previewMaterial);
            ghost.gameObject.layer = 2;
            ghost.shadowCastingMode = ShadowCastingMode.Off;
            ghost.receiveShadows = false;
        }
        var grabCollider = part.gameObject.AddComponent<BoxCollider>();
        grabCollider.size = Vector3.Max(bounds.size + Vector3.one * .009f, new Vector3(.035f, .025f, .035f));
        // Only hit testing and socket overlap need the collider. The hand moves the kinematic body.
        grabCollider.isTrigger = true;
        var rb = part.gameObject.AddComponent<Rigidbody>();
        rb.useGravity = false;
        rb.isKinematic = true;
        var grab = part.gameObject.AddComponent<XRGrabInteractable>();
        grab.attachTransform = Child("GrabAttach", part);
        grab.colliders.Add(grabCollider);
        grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
        grab.throwOnDetach = false;
        grab.trackRotation = false;
        grab.trackScale = false;
        grab.retainTransformParent = true;
        grab.useDynamicAttach = false;
        part.position = start.position;

        var volume = socket.gameObject.AddComponent<BoxCollider>();
        volume.isTrigger = true;
        volume.size = name == "Strings" ? new Vector3(.075f, .095f, .12f) : new Vector3(.1f, .095f, .118f);
        var xrSocket = socket.gameObject.AddComponent<BookPartSocket>();
        xrSocket.attachTransform = Child("SocketAttach", socket);
        xrSocket.socketActive = false;
        xrSocket.keepSelectedTargetValid = true;
        xrSocket.showInteractableHoverMeshes = false;
        xrSocket.hoverSocketSnapping = false;
        SetReferences(xrSocket, ("part", grab), ("grabCollider", grabCollider), ("dropZone", volume),
            ("startPose", start), ("preview", preview.gameObject));
        return xrSocket;
    }

    private static MeshRenderer CopyVisual(Transform original, Transform parent, Material material)
    {
        Transform visual = Child(original.name, parent);
        visual.SetPositionAndRotation(original.position, original.rotation);
        visual.localScale = original.lossyScale;
        visual.gameObject.AddComponent<MeshFilter>().sharedMesh = original.GetComponent<MeshFilter>().sharedMesh;
        var renderer = visual.gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        return renderer;
    }

    private static Material CreatePreviewMaterial()
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(PreviewPath);
        if (material != null)
            return material;
        material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        material.SetOverrideTag("RenderType", "Transparent");
        material.renderQueue = (int)RenderQueue.Transparent;
        material.SetFloat("_Surface", 1);
        material.SetFloat("_Blend", 0);
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_ZWrite", 0);
        material.SetColor("_BaseColor", new Color(.17f, .8f, .85f, .40f));
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.SetShaderPassEnabled("ShadowCaster", false);
        AssetDatabase.CreateAsset(material, PreviewPath);
        return material;
    }

    private static AnimatorController CreateController()
    {
        var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (existing != null)
            return existing;
        var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        controller.AddParameter("OpenBook", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("OpeningComplete", AnimatorControllerParameterType.Bool);
        var machine = controller.layers[0].stateMachine;
        var closed = machine.AddState("Idle_Closed");
        var opening = machine.AddState("BookOpening");
        var open = machine.AddState("Idle_Open");
        closed.writeDefaultValues = opening.writeDefaultValues = open.writeDefaultValues = false;
        machine.defaultState = closed;
        AddTransition(closed, opening, "OpenBook");
        AddTransition(opening, open, "OpeningComplete");
        return controller;
    }

    private static void AddTransition(AnimatorState from, AnimatorState to, string parameter)
    {
        var transition = from.AddTransition(to);
        transition.hasExitTime = false;
        transition.duration = 0;
        transition.AddCondition(AnimatorConditionMode.If, 0, parameter);
    }

    private static Bounds CombineBounds(System.Collections.Generic.IEnumerable<Renderer> renderers)
    {
        var items = renderers.ToArray();
        Bounds bounds = items[0].bounds;
        foreach (Renderer item in items.Skip(1))
            bounds.Encapsulate(item.bounds);
        return bounds;
    }

    private static Transform ModelPart(MeshRenderer[] renderers, params string[] names) =>
        renderers.Single(renderer => names.Contains(renderer.name)).transform;

    private static Transform Child(string name, Transform parent)
    {
        var child = new GameObject(name).transform;
        child.SetParent(parent, false);
        return child;
    }

    private static T[] SceneComponents<T>() where T : Component =>
        EditorSceneManager.GetActiveScene().GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();

    private static T SceneComponent<T>() where T : Component => SceneComponents<T>().Single();

    private static void SetReferences(UnityEngine.Object target,
        params (string name, UnityEngine.Object value)[] fields)
    {
        var data = new SerializedObject(target);
        foreach (var field in fields)
            data.FindProperty(field.name).objectReferenceValue = field.value;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
