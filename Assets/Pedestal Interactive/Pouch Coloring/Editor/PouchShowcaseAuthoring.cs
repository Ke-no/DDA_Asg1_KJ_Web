using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class PouchShowcaseAuthoring
{
    private const string ScenePath = "Assets/Scenes/Horizontals_Animation.unity";
    private const string PouchFolder = "Assets/Pedestal Interactive/Pouch Coloring/";
    private const string ControllerPath = PouchFolder + "PouchCompletion.controller";
    private const string ShowcaseClipPath = PouchFolder + "PouchShowcase.anim";
    private const string ColoringPrefabPath = PouchFolder + "Prefabs/PouchColoringUI.prefab";
    private const string PressSoundPath = "Assets/Sound Effects/UIPressSFX.mp3";

    [MenuItem("Tools/Pouch Showcase/Configure Existing Scene")]
    public static void Configure()
    {
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        AnimatorController controller = ConfigureAnimator();
        ConfigureScene(scene);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Pouch showcase] Existing scene, pouch controller, redemption UI, audio and input are configured.");
        Verify(controller, scene);
    }

    [MenuItem("Tools/Pouch Showcase/Verify Existing Scene")]
    public static void VerifyOpenScene()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
            throw new InvalidOperationException("Open Horizontals_Animation before verifying the pouch showcase.");
        Verify(AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath), scene);
    }

    private static AnimatorController ConfigureAnimator()
    {
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ShowcaseClipPath);
        if (clip == null)
        {
            clip = CreateShowcaseClip();
            AssetDatabase.CreateAsset(clip, ShowcaseClipPath);
        }

        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        AnimatorState completion = FindState(machine, "PouchCompletion");
        AnimatorState showcase = FindState(machine, "PouchShowcase");
        if (showcase == null)
        {
            showcase = machine.AddState("PouchShowcase", new Vector3(720f, 50f, 0f));
            showcase.motion = clip;
            showcase.writeDefaultValues = false;
            EditorUtility.SetDirty(controller);
        }
        else if (showcase.motion == null)
        {
            showcase.motion = clip;
            EditorUtility.SetDirty(controller);
        }

        if (!controller.parameters.Any(parameter => parameter.name == "PlayShowcase"))
        {
            controller.AddParameter("PlayShowcase", AnimatorControllerParameterType.Trigger);
            EditorUtility.SetDirty(controller);
        }
        Require(controller.parameters.Any(parameter => parameter.name == "PlayShowcase"
            && parameter.type == AnimatorControllerParameterType.Trigger), "PlayShowcase must be a Trigger.");

        if (!completion.transitions.Any(transition => transition.destinationState == showcase))
        {
            AnimatorStateTransition transition = completion.AddTransition(showcase);
            transition.hasExitTime = false;
            transition.hasFixedDuration = true;
            transition.duration = 0f;
            transition.offset = 0f;
            transition.AddCondition(AnimatorConditionMode.If, 0f, "PlayShowcase");
            EditorUtility.SetDirty(controller);
        }
        return controller;
    }

    private static AnimationClip CreateShowcaseClip()
    {
        const float slotHeight = 0.03183993f;
        var clip = new AnimationClip { name = "PouchShowcase", frameRate = 30f };
        var floatKeys = new AnimationCurve(
            new Keyframe(0f, slotHeight),
            new Keyframe(2f, slotHeight + 0.018f),
            new Keyframe(4f, slotHeight));
        for (int index = 0; index < floatKeys.length; index++)
            floatKeys.SmoothTangents(index, 0f);

        var rotateKeys = new AnimationCurve(
            new Keyframe(0f, 0f, 90f, 90f),
            new Keyframe(1f, 90f, 90f, 90f),
            new Keyframe(2f, 180f, 90f, 90f),
            new Keyframe(3f, 270f, 90f, 90f),
            new Keyframe(4f, 360f, 90f, 90f));

        AnimationUtility.SetEditorCurve(clip,
            EditorCurveBinding.FloatCurve(string.Empty, typeof(Transform), "localPosition.y"), floatKeys);
        AnimationUtility.SetEditorCurve(clip,
            EditorCurveBinding.FloatCurve(string.Empty, typeof(Transform), "localEulerAnglesRaw.y"), rotateKeys);
        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = true;
        settings.loopBlend = true;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        return clip;
    }

    private static void ConfigureScene(Scene scene)
    {
        GameObject endObject = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Canvas>(true))
            .Select(canvas => canvas.gameObject).FirstOrDefault(canvas => canvas.name == "Return To Homepage");
        Require(endObject != null, "Could not find the existing Return To Homepage Canvas.");
        Canvas canvasComponent = endObject.GetComponent<Canvas>();
        CanvasGroup fadeOverlay = endObject.GetComponent<CanvasGroup>();
        HorizontalsExperienceEnd end = endObject.GetComponent<HorizontalsExperienceEnd>();
        Transform blackScreenTransform = endObject.transform.Find("Black Screen");
        Require(canvasComponent != null && fadeOverlay != null && end != null && blackScreenTransform != null,
            "The existing homepage Canvas, fade, or black screen is incomplete.");

        CanvasScaler scaler = endObject.GetComponent<CanvasScaler>();
        if (scaler == null)
            scaler = endObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(720f, 1280f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.35f;
        blackScreenTransform.SetAsLastSibling();
        blackScreenTransform.gameObject.SetActive(false);
        fadeOverlay.alpha = 0f;
        fadeOverlay.interactable = false;
        fadeOverlay.blocksRaycasts = false;

        PedestalPlacementSafeArea safeArea = endObject.GetComponentInChildren<PedestalPlacementSafeArea>(true);
        Transform safeRoot;
        if (safeArea == null)
        {
            GameObject safeObject = new("SafeArea", typeof(RectTransform));
            safeObject.transform.SetParent(endObject.transform, false);
            Stretch(safeObject.GetComponent<RectTransform>());
            safeObject.AddComponent<PedestalPlacementSafeArea>();
            safeRoot = safeObject.transform;
        }
        else
        {
            safeRoot = safeArea.transform;
        }
        safeRoot.SetAsFirstSibling();

        PouchRedemptionUI redemption = safeRoot.Find("PouchRedemptionPanel")?.GetComponent<PouchRedemptionUI>();
        if (redemption == null)
            redemption = CreateRedemptionPanel(safeRoot, endObject);

        ExperienceAimInput aimInput = FindComponent<ExperienceAimInput>(scene);
        AudioSource uiAudio = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<AudioSource>(true))
            .FirstOrDefault(source => source.gameObject.name == "UI Audio");
        Require(aimInput != null && uiAudio != null, "Could not find the existing scene aim input and UI Audio source.");
        Require(AssetDatabase.GetAssetPath(uiAudio.clip) == PressSoundPath,
            "The scene UI Audio source must retain UIPressSFX.mp3.");

        var endData = new SerializedObject(end);
        endData.FindProperty("blackScreen").objectReferenceValue = blackScreenTransform.gameObject;
        endData.FindProperty("redemptionUI").objectReferenceValue = redemption;
        endData.FindProperty("aimInput").objectReferenceValue = aimInput;
        endData.ApplyModifiedPropertiesWithoutUndo();

        var redemptionData = new SerializedObject(redemption);
        redemptionData.FindProperty("panelGroup").objectReferenceValue = redemption.GetComponent<CanvasGroup>();
        redemptionData.FindProperty("experienceEnd").objectReferenceValue = end;
        redemptionData.FindProperty("uiAudio").objectReferenceValue = uiAudio;
        redemptionData.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(scene);
    }

    private static PouchRedemptionUI CreateRedemptionPanel(Transform safeRoot, GameObject endObject)
    {
        TMP_FontAsset font = FindFont();
        Sprite roundedSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        Color ink = new(0.20f, 0.17f, 0.13f, 1f);
        Color brown = new(0.34f, 0.25f, 0.18f, 1f);

        RectTransform panel = Rect("PouchRedemptionPanel", safeRoot);
        panel.anchorMin = Vector2.zero;
        panel.anchorMax = new Vector2(1f, 0.44f);
        panel.pivot = Vector2.zero;
        panel.offsetMin = Vector2.zero;
        panel.offsetMax = Vector2.zero;
        Image background = panel.gameObject.AddComponent<Image>();
        background.sprite = roundedSprite;
        background.type = Image.Type.Sliced;
        background.color = new Color(0.96f, 0.94f, 0.88f, 0.97f);
        var group = panel.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;

        TextMeshProUGUI instruction = CreateText("Instruction", panel, font,
            "Scan the barcode to claim your badge", 31f, ink, FontStyles.Bold);
        Anchored(instruction.rectTransform, new Vector2(0.04f, 0.78f), new Vector2(0.96f, 0.96f));

        RectTransform barcode = Rect("DummyBarcode", panel);
        Anchored(barcode, new Vector2(0.15f, 0.40f), new Vector2(0.85f, 0.69f));
        Image barcodeBackground = barcode.gameObject.AddComponent<Image>();
        barcodeBackground.sprite = roundedSprite;
        barcodeBackground.type = Image.Type.Sliced;
        barcodeBackground.color = Color.white;
        barcodeBackground.raycastTarget = false;

        RectTransform bars = Rect("Bars", barcode);
        bars.anchorMin = new Vector2(0.045f, 0.18f);
        bars.anchorMax = new Vector2(0.955f, 0.82f);
        bars.offsetMin = Vector2.zero;
        bars.offsetMax = Vector2.zero;
        const string pattern = "101011001011101001011001101011100101100101110010101100101";
        for (int index = 0; index < pattern.Length; index++)
        {
            if (pattern[index] != '1')
                continue;
            RectTransform bar = Rect("Bar", bars);
            float min = index / (float)pattern.Length;
            float max = (index + 1f) / pattern.Length;
            bar.anchorMin = new Vector2(min, 0f);
            bar.anchorMax = new Vector2(max, 1f);
            bar.offsetMin = Vector2.zero;
            bar.offsetMax = Vector2.zero;
            Image barImage = bar.gameObject.AddComponent<Image>();
            barImage.color = Color.black;
            barImage.raycastTarget = false;
        }

        RectTransform buttonRect = Rect("IHaveScannedButton", panel);
        Anchored(buttonRect, new Vector2(0.12f, 0.10f), new Vector2(0.88f, 0.29f));
        Image buttonImage = buttonRect.gameObject.AddComponent<Image>();
        buttonImage.sprite = roundedSprite;
        buttonImage.type = Image.Type.Sliced;
        buttonImage.color = brown;
        var button = buttonRect.gameObject.AddComponent<Button>();
        button.targetGraphic = buttonImage;
        var colors = button.colors;
        colors.normalColor = brown;
        colors.highlightedColor = new Color(0.40f, 0.30f, 0.22f, 1f);
        colors.pressedColor = new Color(0.26f, 0.19f, 0.13f, 1f);
        colors.disabledColor = new Color(0.34f, 0.25f, 0.18f, 0.48f);
        button.colors = colors;
        TextMeshProUGUI buttonLabel = CreateText("Label", buttonRect, font,
            "I have scanned", 30f, Color.white, FontStyles.Bold);
        Stretch(buttonLabel.rectTransform);
        buttonLabel.raycastTarget = false;

        PouchRedemptionUI redemption = panel.gameObject.AddComponent<PouchRedemptionUI>();
        var data = new SerializedObject(redemption);
        data.FindProperty("panelGroup").objectReferenceValue = group;
        data.FindProperty("scannedButton").objectReferenceValue = button;
        data.FindProperty("experienceEnd").objectReferenceValue = endObject.GetComponent<HorizontalsExperienceEnd>();
        data.FindProperty("uiAudio").objectReferenceValue = FindComponent<AudioSource>(endObject.scene,
            source => source.gameObject.name == "UI Audio");
        data.ApplyModifiedPropertiesWithoutUndo();
        return redemption;
    }

    private static void Verify(AnimatorController controller, Scene scene)
    {
        Require(controller != null, "PouchCompletion.controller is missing.");
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        AnimatorState completion = FindState(machine, "PouchCompletion");
        AnimatorState showcase = FindState(machine, "PouchShowcase");
        Require(showcase != null && showcase.motion is AnimationClip clip && clip.name == "PouchShowcase",
            "The PouchShowcase state has no editable placeholder clip.");
        Require(AnimationUtility.GetAnimationClipSettings((AnimationClip)showcase.motion).loopTime,
            "PouchShowcase must loop until the visitor collects the badge.");
        Require(completion.transitions.Any(transition => transition.destinationState == showcase
            && transition.conditions.Any(condition => condition.parameter == "PlayShowcase")),
            "PouchCompletion is missing its event-triggered showcase transition.");
        AnimationClip originalCompletion = AssetDatabase.LoadAssetAtPath<AnimationClip>(PouchFolder + "PouchCompletion.anim");
        Require(originalCompletion.events.Count(animationEvent => animationEvent.functionName == "OnPouchAnimationComplete") == 1,
            "The original pouch completion clip must keep exactly one end event.");

        GameObject endObject = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Canvas>(true))
            .Select(item => item.gameObject).First(item => item.name == "Return To Homepage");
        HorizontalsExperienceEnd end = endObject.GetComponent<HorizontalsExperienceEnd>();
        PouchRedemptionUI ui = end.GetComponentInChildren<PouchRedemptionUI>(true);
        ExperienceAimInput input = FindComponent<ExperienceAimInput>(scene);
        CanvasGroup group = ui != null ? ui.PanelGroup : null;
        Require(end != null && ui != null && group != null && endObject.GetComponent<Canvas>() != null,
            "The existing transition Canvas does not contain the configured redemption UI.");
        Require(group.alpha == 0f && !group.interactable && !group.blocksRaycasts,
            "The redemption panel must start invisible and non-interactable.");
        Require(ui.ScannedButton.GetComponentInChildren<TMP_Text>(true).text == "I have scanned",
            "The collection button label changed.");
        Require(ui.GetComponentInChildren<TMP_Text>(true).text == "Scan the barcode to claim your badge",
            "The barcode instruction changed.");
        Require(input != null && endObject.GetComponent<GraphicRaycaster>() != null,
            "The scene aim input or existing Canvas raycaster is missing.");
        Require(ui.GetComponent<Canvas>() == null && ui.GetComponentInParent<Canvas>() == endObject.GetComponent<Canvas>(),
            "Redemption UI must reuse the existing homepage Canvas.");
        Debug.Log("[Pouch showcase] Animator event, loop clip, single Canvas, button wiring, initial fade and input references verified.");
    }

    private static AnimatorState FindState(AnimatorStateMachine machine, string name) =>
        machine.states.Select(child => child.state).FirstOrDefault(state => state.name == name);

    private static T FindComponent<T>(Scene scene) where T : Component => FindComponent<T>(scene, _ => true);

    private static T FindComponent<T>(Scene scene, Func<T, bool> predicate) where T : Component =>
        scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).FirstOrDefault(predicate);

    private static TMP_FontAsset FindFont()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ColoringPrefabPath);
        TMP_FontAsset font = prefab.GetComponentInChildren<TMP_Text>(true)?.font;
        return font != null ? font : TMP_Settings.defaultFontAsset;
    }

    private static TextMeshProUGUI CreateText(string name, Transform parent, TMP_FontAsset font,
        string value, float size, Color color, FontStyles style)
    {
        RectTransform rect = Rect(name, parent);
        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.font = font;
        text.text = value;
        text.fontSize = size;
        text.fontStyle = style;
        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        text.enableAutoSizing = true;
        text.fontSizeMin = 22f;
        text.fontSizeMax = size;
        text.raycastTarget = false;
        return text;
    }

    private static RectTransform Rect(string name, Transform parent)
    {
        var gameObject = new GameObject(name, typeof(RectTransform));
        gameObject.transform.SetParent(parent, false);
        return gameObject.GetComponent<RectTransform>();
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void Anchored(RectTransform rect, Vector2 minimum, Vector2 maximum)
    {
        rect.anchorMin = minimum;
        rect.anchorMax = maximum;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException("[Pouch showcase] " + message);
    }
}
