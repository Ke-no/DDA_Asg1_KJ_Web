# Horizontals I AR pedestal placement

## A. Implementation overview

The original `Assets/Scenes/Horizontals_Animation.unity` contains a scene-local placement system, a separate portrait-capable canvas, and an Input System EventSystem. The existing painting detection, tap prompt, hero flight and fade still run from their original assets. The placement coordinator waits until the scene's dimmer renderer is disabled, then searches for a tracked floor near 1.3 m in front of the visitor.

The system instantiates the existing pedestal once with its front edge parallel to the painting and raises it using its existing controller. The visitor can confirm the initial spot or choose **Move Pedestal** and drag over the floor from anywhere outside interactive UI. Confirmation locks the gesture and creates an AR anchor. The same upright heading, pedestal and anchor support the book-to-pouch transition. Book and Pouch remain empty placeholders.

## B. Complete file change inventory

Paths below use `P = Assets/Pedestal Interactive/Pedestal Placement`. This inventory describes the original placement implementation. The orientation update is recorded in [Painting-Aligned Pedestal Orientation](#painting-aligned-pedestal-orientation).

| File | Change | Purpose and dependencies |
| --- | --- | --- |
| `Assets/Scenes/Horizontals_Animation.unity` | Modified | Adds the three scene roots described in §C. References the existing AR managers, dimmer, pedestal prefab, Inter font and the new UI action asset. |
| `Assets/Pedestal Interactive/Pedestal Placement.meta` | Created by Unity | Stable identity for the new implementation folder. |
| `P/Scripts.meta`, `P/Editor.meta`, `P/UI.meta`, `P/Documentation.meta` | Created by Unity | Stable identities for the implementation subfolders. |
| `P/Scripts/PedestalPlacementCoordinator.cs` and `.cs.meta` | Created | Lifecycle, state transitions, UI and existing hero/pedestal event integration. Depends on AR Foundation, TMP, uGUI, the existing hero/dimmer/controller and the new spawner. |
| `P/Scripts/PedestalPlacementSpawner.cs` and `.cs.meta` | Created | Floor search, single preview, drag, validation and anchor lifecycle. Depends on AR Foundation 6.5, Input System, uGUI and the existing pedestal. |
| `P/Scripts/PedestalPlacementSafeArea.cs` and `.cs.meta` | Created | Updates a RectTransform for display cutouts and screen-size changes. Depends on Unity screen metrics. |
| `P/Editor/PedestalPlacementSceneAuthoring.cs` and `.cs.meta` | Originally created here, now under `P/Editor AIGenerated/` | Unity Editor menu commands to author this scene and validate the wiring. Depends on UnityEditor, the runtime scripts, TMP, uGUI and Input System. It only configures the designated scene and refuses to overwrite unsaved scene edits. |
| `P/UI/PedestalPlacementUIActions.asset` and `.asset.meta` | Created by Unity | A scene-specific InputActionAsset with five InputActionReference subassets. Supplies mouse/touch pointer input and keyboard UI navigation without changing the XRI action asset. |
| `P/Documentation/PEDESTAL_PLACEMENT_IMPLEMENTATION.md` and `.md.meta` | Created | This implementation and validation record. |

No existing authored file was deleted or moved by this implementation. The baseline was the on-disk project immediately before authoring, at Git `daf78e5d35460ed38c2811a8936e9ee3f352a3a9` with an empty porcelain status. The previously observed file relocations and the backup were already part of that baseline commit. Unity editor logs, assemblies and cache/import artifacts are generated data. Unity also regenerated the tracked `DDA_Asg1_KJ_Web.slnx` solution to add one `Assembly-CSharp-Editor.csproj` entry for the new Editor code. That is an IDE-generated change outside the authored asset inventory.

## C. Scene hierarchy and wiring

Before:

```text
Horizontals_Animation
├── ARSession
├── Directional Light
└── XR Origin (AR Rig)
    └── Camera Offset
        ├── Main Camera
        │   └── BackgroundDimmer
        └── Screen Space Ray Interactor
            ├── Rotate Input
            ├── Select Input
            └── Scale Distance Delta Input
```

After, the same three original roots are retained and these roots are added:

```text
Horizontals_Animation
├── ARSession
├── Directional Light
├── XR Origin (AR Rig)
│   └── Camera Offset
│       ├── Main Camera
│       │   └── BackgroundDimmer
│       └── Screen Space Ray Interactor
│           ├── Rotate Input
│           ├── Select Input
│           └── Scale Distance Delta Input
├── PedestalPlacementSystem
├── PedestalPlacementUI
│   └── SafeArea
│       ├── ScanFloorPrompt
│       │   └── PromptText
│       └── PlacementPanel
│           ├── PlacementTitle
│           ├── PlacementDescription
│           ├── MovePedestalButton
│           │   └── Label
│           ├── ConfirmPositionButton
│           │   └── Label
│           ├── MoveInstructions
│           └── PlacementStatus
└── EventSystem
```

- `PedestalPlacementSystem` has a default Transform, `PedestalPlacementSpawner` and `PedestalPlacementCoordinator`. The spawner references the existing ARSession, main camera, plane manager, raycast manager, anchor manager, and the controller on `Prefabs/PedestalRoot.prefab`. Its UI raycaster and EventSystem references point to the new scene objects.
- The coordinator references the existing ARTrackedImageManager, `Main Camera/BackgroundDimmer` MeshRenderer, the new spawner, both button components, both panel objects, the scan prompt's TMP label, move instructions, and placement status TMP label.
- `PedestalPlacementUI` has RectTransform, Screen Space Overlay Canvas at sort order 20, CanvasScaler, and GraphicRaycaster. The scaler uses `720 × 1280`, Scale With Screen Size, and match value `0.35`. The `SafeArea` child has the script of the same purpose. The two cards span anchors X `0.055–0.945` and sit 25 reference pixels above the safe-area bottom. The scan card is 84 pixels high and the placement card is 302 pixels high.
- Cards have Image and CanvasRenderer. Labels have TextMeshProUGUI and CanvasRenderer and reference `Assets/MobileARTemplateAssets/UI/Fonts/Inter-Regular_SDF.asset`. Each button has Button, Image, CanvasRenderer and a separate TMP label child. Within the placement card, title begins 24 px from the top, description 71 px, the two buttons span 130–193 px, instructions begin at 207 px and status at 240 px. Horizontal text insets are 24 px.
- The two persistent Button OnClick connections are `MovePedestalButton → PedestalPlacementCoordinator.EnableMoveMode()` and `ConfirmPositionButton → PedestalPlacementCoordinator.ConfirmPlacement()`. Decorative Images and texts have Raycast Target off. Button Images have it on.
- The EventSystem has a default Transform and `InputSystemUIInputModule`. Point binds mouse position and touchscreen touch positions. Click binds mouse left-button and touchscreen touch press. Navigate, Submit and Cancel have keyboard bindings. The original hero uses its existing input.
- Scan prompt, placement panel, move instructions and placement status start inactive. The Canvas and EventSystem roots stay active. The coordinator's three public-facing UnityEvents start with empty persistent call lists. The hero and pedestal connections are runtime listeners, described below.
- Existing AR managers, original root transforms, materials and prefab sources are reused. One scene-only override sets `XRRayInteractor.m_EnableUIInteraction = 0` on `XR Origin (AR Rig)/Camera Offset/Screen Space Ray Interactor`. During testing the interactor installed `XRUIInputModule` and disabled the new `InputSystemUIInputModule`. The override retains the interactor's other behavior and leaves the shared rig prefab intact. The hero's tap still uses its existing collider ray. The authored scene contains no preview instance. In Play Mode the runtime preview is instantiated once and, upon successful real confirmation, becomes a child of the returned `ARAnchor`.

## D. Scripts, fields and execution

### PedestalPlacementCoordinator

Owns the progression, the existing animation event listeners and the UI. Its serialized scene references are `trackedImageManager`, `dimmerRenderer` and `spawner`. UI references are `scanFloorPrompt`, `scanPromptText`, `placementPanel`, `movePedestalButton`, `confirmPositionButton`, `moveInstructions` and `placementStatus`. Timing fields are `floorRetryInterval = 0.3` seconds and `brightnessTimeout = 5` seconds per attempt.

`OnEnable`, `OnTrackedImagesChanged`, `ScanExistingTrackables` and `BindHero` establish one listener per tracked identity and recover from content that becomes available after the first event. `WaitForBrightness` gates entry into `FindingFloor`. `Update` periodically tries spawning and attaches the three pedestal listeners before the initial raise call. `OnPedestalRaised`, `OnPedestalLowered` and `OnItemSwapped` advance the relevant animation phases. `RefreshUi` updates the controls for the current state and refreshes button availability when AR tracking changes.

Public actions are `EnableMoveMode()`, `ConfirmPlacement()`, and `CompleteBookInteraction()`. Runtime properties are `State`, `SpawnedPedestal`, `IsPlacementConfirmed`, `CanInteractWithBook` and `CanInteractWithPouch`. The serialized events `onPlacementConfirmed`, `onBookInteractionReady`, and `onPouchInteractionReady` are also accessible via `OnPlacementConfirmed`, `OnBookInteractionReady`, and `OnPouchInteractionReady`. The ContextMenu's Editor-only **Request Pedestal Spawn (Skip Hero)** action starts only from `WaitingForHero` in Play Mode. It skips the hero and brightness waits, and either uses the cached painting heading or prompts for detection before searching for the floor. The other ContextMenu actions use the normal runtime guards.

### PedestalPlacementSpawner

Owns spatial placement. Serialized references are `arSession`, `arCamera`, `planeManager`, `raycastManager`, `anchorManager`, `pedestalPrefab`, `placementRaycaster` and `eventSystem`. The settings are listed in §H. The public API includes `TrySpawnPreview(Quaternion paintingRotation)`, `SetMoveMode(bool)`, `ConfirmAsync()`, `ReleasePlacement()`, and the `Pedestal`, `ConfirmedAnchor`, `PlacementRotation`, `IsConfirmed`, `CanTrackFloor`, and `UsedEditorAnchorBypass` properties. The spawner owns the single preview, remembers its locked rotation, tracked plane and original floor height, and has no public UnityEvents.

`IsFloorCandidate` filters planes and checks the footprint. `UpdateDrag`, `BeginGesture` and `MoveToScreenPoint` own one touch or Editor mouse press. `IsPreviewStillValid` resolves the last plane and validates the held pose before committing. After anchoring, `LateUpdate` maintains the cached painting heading on the pedestal root. `RemoveOwnedAnchor` removes the instance's own returned anchor, including an obsolete result after teardown. The anchor call stays single-flight while pending, even if the preview is invalidated.

### PedestalPlacementSafeArea

Requires RectTransform. No Inspector fields, public API or events. It reads `Screen.safeArea` and screen dimensions and updates the SafeArea anchors only when they change.

### PedestalPlacementSceneAuthoring

Editor-only setup and scene-wiring check. **Tools → Pedestal Placement → Configure Current Scene** uses Unity GameObject, asset and scene APIs. **Validate Scene Wiring** checks essential Inspector references, both button listeners, the five input actions, the EventSystem count and ownership of UI input. The **Test** submenu can aim the running XR Simulation camera at the painting or floor, sweep the camera to scan nearby floor, sample the pedestal from either side and from above, and report the coordinator state, preview ID and pose, orientation errors, anchor ID, item states and detected plane sizes. These commands only adjust or inspect the running simulation. The UI itself is saved in the scene and does not depend on the editor script in a player.

## E. Hero integration

The coordinator subscribes to `ARTrackedImageManager.trackablesChanged`. It matches `referenceImage.name == "Horizontals"`, caches the image heading when tracking is valid, looks for `HorizontalsHeroAnimation` in the instantiated hierarchy including inactive children, and adds a runtime `onAnimationFinished` listener. The callback retains the matching image record. Existing trackables are checked on enable. Added/updated trackables are checked as they arrive, and a 0.25-second check while waiting handles delayed content. Removed and invalidated listeners are detached, as are all listeners once completion is accepted or the coordinator is disabled.

The accepted hero event enters `WaitingForBrightness` and yields a frame, allowing the existing direct `envDimmer.Restore()` call to execute. The primary readiness signal is the assigned MeshRenderer becoming disabled. On timeout the coordinator logs a warning and retries the existing dimmer's `Restore()` once. If that also fails, placement remains paused with explicit restart feedback. This keeps a failed brightness restoration from silently starting a competing sequence.

## F. Dynamic floor placement

The camera's forward vector is projected onto the horizontal plane to choose where to search. A near-vertical look retains the previous usable search direction. Before a search direction exists, the system waits for a usable look direction. The desired point is 1.3 m forward by default. Downward world-space `PlaneWithinPolygon` raycasts test the desired point and nearby alternatives. The hit supplies world height. The system waits for ARSession tracking, active managers and a running plane subsystem. The rotation at instantiation comes from the cached painting heading.

Candidates require a tracked, unmerged `HorizontalUp` plane, sufficient dimensions, and a real polygon boundary. Classification `Floor` receives a scoring preference. Explicit non-floor classifications are rejected. Unclassified hits are filtered by camera-to-surface height and geometry, with lower hits favoured among the nearby samples. A clearance circle of radius 0.28 m encloses the approximately 37 cm square at any yaw. The centre must lie inside the polygon and each polygon edge must clear that circle. If no candidate passes, a visible scan prompt remains while the system retries every 0.3 seconds. No preview or anchor is created on a miss.

## G. Dragging, confirmation and anchoring

Move enables one fresh press outside actionable UI. It captures one touch slot and ID, or left mouse in the Editor. Right mouse is reserved for XR Simulation navigation. Presses on the Move/Confirm controls cannot start a drag. Extra fingers are ignored during a captured gesture. Release, loss of active session tracking, confirmation and state changes clear the pointer.

Once the pointer exceeds the threshold, a screen-space `PlaneWithinPolygon` raycast finds a floor hit. Only the root position changes. The preview stays upright and keeps its scale, yaw and last valid position when a candidate is rejected. The dragged surface must be within 0.2 m of the initially selected floor height and the full footprint must still fit. The ray targets the floor from the pointer, so the stone model can start off-screen.

Confirm immediately ends dragging, disables buttons, and validates the held plane and pose again. The pose must also remain within 6 cm of the current plane height at confirmation. The spawner calls `ARAnchorManager.TryAddAnchorAsync(pose)` with the held position and the locked painting rotation. A successful request parents the same preview under the returned anchor while retaining its world pose. The pedestal root keeps its locked world rotation while its position follows the anchor. The book gate opens afterward. A rejected or failed request leaves the preview standing, restores the controls and allows another drag or confirm. No new anchor is requested for the pouch. During scene teardown obsolete results are discarded and owned anchors are removed.

## H. Inspector settings

| Component and setting | Default | Effect |
| --- | --- | --- |
| Spawner `spawnDistance` | 1.3 m | Preferred horizontal distance from the camera. |
| `searchStep` | 0.35 m | Spacing between the preferred downward ray and nearby alternatives. |
| `minimumCameraHeight` / `maximumCameraHeight` | 0.65 / 2.2 m | Plausible initial drop below the camera. This filter applies to the search, not to established preview dragging. Increase the upper bound only if a supported visitor height requires it. |
| `minimumPlaneDimension` | 0.8 m | Minimum of both detected plane dimensions before footprint testing. |
| `footprintRadius` | 0.28 m | Clearance used to fit the entire square base at any yaw. |
| `floorHeightTolerance` | 0.2 m | Maximum vertical difference from the initially chosen floor for subsequent placement. |
| `dragThresholdPixels` | 12 px | Movement required before the first drag raycast. |
| `bypassAnchorInEditor` | Off | Editor-only diagnostic. Confirmation keeps the preview at its world pose and opens the activity gate without an anchor provider call. The field and bypass code are excluded from players. |
| Coordinator `floorRetryInterval` | 0.3 s | Delay between initial floor searches. |
| `brightnessTimeout` | 5 s | The first timeout retries the assigned dimmer. The second timeout displays restart guidance. |

The attached prefab retains descent `0.75 m`, rise `4 s`, lower `3.5 s`, and its existing curve. Animation uses the prefab controller's scaled time. Assigning different scene dependencies should be done only when they replace equivalent roles.

## I. UI modification guide

Edit text on the placement title, description, instructions and button Label TMP components. Retain the existing references and button listeners. Restyle the scan prompt and status components in the Inspector. Their runtime text comes from `DefaultScanPrompt` and `RefreshUi()` in the coordinator. Change font and text colour on TMP labels, and backgrounds on the relevant Image components. The initial palette uses ivory, dark `#252C28`, muted `#524B40` and warm `#A46143`. Use the scene objects' RectTransforms to move the controls while retaining them inside `SafeArea`. Keep decorative graphics' Raycast Target off and the button face target on. The built-in sliced sprite provides the panel and button corners.

## J. Future book and pouch integration

Assign the coordinator from the scene to a future activity controller. Subscribe while the controller is enabled and detach on disable. If activation occurs late, read the current gate once after subscribing.

```csharp
void OnEnable()
{
    placement.OnBookInteractionReady.AddListener(ShowBookControls);
    if (placement.CanInteractWithBook)
        ShowBookControls();
}

void OnDisable()
{
    placement.OnBookInteractionReady.RemoveListener(ShowBookControls);
}

public void ContinueFromBook()
{
    if (placement.CanInteractWithBook)
        placement.CompleteBookInteraction();
}
```

`CompleteBookInteraction()` closes the book gate, enters `TransitioningToPouch`, and calls `PedestalController.TransitionToPouch()`. The lower and swap events are observed before the final rise event opens `CanInteractWithPouch` and invokes `OnPouchInteractionReady`. The pouch controller can use the same subscription pattern with that event and property. Only enable activity gestures while the corresponding gate is true. Future activity content, visuals and colour-transfer input can be developed independently of the placement phase.

## K. Testing guide

1. Open `Assets/Scenes/Horizontals_Animation.unity` with the configured XR Simulation environment. Use **Tools → Pedestal Placement → Validate Scene Wiring** in Edit Mode if you change references.
2. Enter Play Mode and scan the painting. **Tools → Pedestal Placement → Test → Aim XR Simulation at Painting** can aim the simulated camera. On `PedestalPlacementSystem`, open the coordinator's component menu and select **Test → Request Pedestal Spawn (Skip Hero)** for the standalone path. If you invoke it before detection, follow the prompt to scan the painting first. Then scan an open floor area. Right mouse plus WASD navigates. The placement controls should wait for the four-second raise.
3. Click **Move Pedestal**, release it, then drag with left mouse across a visible floor patch. Try starting away from the model, before and after moving the camera so the stone is out of frame. Drag through a wall, a table or an unscanned region to check that the last placement is retained.
4. Click **Confirm Position**. Leave **Bypass Anchor In Editor** off when testing real simulated anchor creation. The stored pedestal should become a child of the returned anchor and the UI should disappear. If using the separate bypass, verify the explicit bypass log and expect a world-space preview with no anchor parent.
5. In Play Mode use **Test → Complete Book Interaction (Transition To Pouch)** on the coordinator. Check that the same root lowers, Book goes inactive, Pouch becomes active, and the pivot rises after the swap.
6. For the full path, exit Play Mode and re-enter it. Find the simulated painting, click the existing prompt, wait through both fades, and confirm that the new scan/raise stage follows. The separate environment pedestal is at approximately `(-2.004, 0, 0)`. Follow the coordinator's spawned reference or the anchor child.
7. For later mobile validation, create a separate platform test Build Profile with a scene-list override containing the working scene. The global scene list does not include it. Verify camera permissions, floor detection including surfaces without semantic labels, touch and safe-area UI, anchor tracking after moving the phone, and distinct book/pouch states on both ARCore and ARKit hardware.
8. Use **Sample Pedestal View Angles** after the preview appears or after anchoring. The command reports the actual rotation, locked rotation, angular error and tilt from the left, right and above before restoring the simulated camera. Use **Report Runtime State** immediately before and after dragging, confirmation and the pouch transition to compare instance ID, position, rotation and anchor.

## L. Actual validation results for the original placement implementation

| Check | Observed result |
| --- | --- |
| Static review | Checked the scripts against the installed package APIs, including AR Foundation 6.5's raycast overloads, async anchor result and owned-anchor removal. Duplicate requests, tracking loss, invalid hits, anchor failure and stale async results have explicit guards. |
| Compilation | Unity 6000.3.13f1 compiled the runtime and Editor assemblies successfully. The compiled debug symbols matched the four final C# source files. |
| Saved scene wiring | **Validate Scene Wiring** passed. The scene has one EventSystem, assigned essential references, valid Move and Confirm listeners, and a module with all five input action references. The final scene diff added 66 serialized objects and components. It changed only the root list and the `XRRayInteractor` UI override among the original serialized records. |
| Standalone floor search in XR Simulation | The coordinator's skip-hero command displayed the scan prompt and stayed in `FindingFloor` with no preview or anchor while the stationary simulation had no suitable detected floor. |
| Full hero and spawn in XR Simulation | The simulated image tracked, the existing tap prompt responded to Editor mouse input, and the hero strips and fade played. The floor search came from `WaitForBrightness` after the room light returned. Scanning found a tracked 2.80 × 2.10 m horizontal surface at Y = 0.016 m. One preview rose and reached `AwaitingPlacement` with the controls visible, Book active, Pouch inactive, and no anchor. A separate 0.50 × 0.20 m plane was also present. |
| Repositioning in XR Simulation | The Move button entered `MovingPedestal` without shifting the preview. A subsequent left-mouse gesture from the floor moved preview instance `-87742` from `(-1.758, 0.016, 0.512)` to `(-1.770, 0.016, 0.361)`. Other attempted gestures left the pose held. They were not instrumented to distinguish a missed gesture from a rejected raycast. |
| Confirmation in XR Simulation | The Editor **Confirm Placement** command called the same method as the wired UI button. It created simulated anchor `456FDB2F672AE48B-464A462090813988` with bypass off, hid the controls and opened the Book gate. The same instance kept the chosen world position. Repeating the command after success left that anchor in use. In a separate mouse UI test, the **Confirm Position** button rejected a preview position that no longer passed the floor check, showed the retry message and kept the preview. **Move Pedestal** was available again. The successful simulated anchor was verified through the Editor command, and the invalid-floor retry state through the on-screen button. |
| Pouch transition in XR Simulation | **Complete Book Interaction** reached `PouchInteraction` after the existing lower/swap/raise sequence. Book was inactive and Pouch active. Reported position, pedestal instance and anchor ID were identical to the confirmed Book state. |
| File preservation | SHA-256 comparison against 1,651 files under `Assets`, `Packages` and `ProjectSettings` found only the authorized working scene changed among the original authored files, with no removals. The backup scene digest is `946ed519f18d26631be4131d1343784e4198d5c21faae1a82fb6a52e996d8a0f`. |

The first Play Mode run exposed duplicate UI input modules. The existing ray interactor installed an `XRUIInputModule` at runtime and Unity disabled the `InputSystemUIInputModule`. The scene-only override in §C resolved it in subsequent runs. The initial simulation aiming utility also failed to find the hidden runtime marker. Its lookup now enumerates loaded runtime scene roots, and the painting test used the revised command. Unity reported an immutable-package warning for `SimulationLitGray.mat` and transient Inspector exceptions during reload. Those messages also occurred before placement authoring. The later simulation run progressed through all recorded states.

The fully out-of-frame drag test was inconclusive. After moving the camera away, automated mouse drags did not bring the preview back into view. Successful repositioning from an open floor patch was observed in the full hero run. Physical ARCore and ARKit devices, actual touchscreen input, provider-level anchor failure and recovery, and temporary tracking interruption were not exercised. The Editor-only anchor bypass was left off throughout the simulated anchoring test.

## M. Known limitations and remaining work

- On providers without semantic classifications, geometry and height only estimate whether a horizontal surface is the floor. A large low table can still resemble a floor. The app waits for scan data when the floor is small or fragmented.
- Anchors are session-local. Their pose may refine with tracking, and long interruptions may reduce stability. There is no persistent or cloud anchor workflow.
- The selected XR Simulation environment already contains a separate pedestal. It is part of the simulated environment and remains shared. The placement code keeps a direct reference to its own preview.
- The moving local depth plane covers 2 × 2 m. It can extend beyond the detected surface and mask virtual content behind it. The footprint filter checks the model footprint. It does not clip the occlusion plane.
- The final book and pouch visual models, book binding, informational pages and pouch colour-customisation are future work. The existing placeholder activation states are the handoff.
- Chosen defaults include 0.35 m probe spacing, a 0.28 m clearance radius, a 12 px drag threshold, and prompt recovery after a five-second brightness timeout. These are configurable where listed. Placement moves directly to valid ray hits to keep it responsive.

## N. Reverting the implementation

Open `Assets/Scenes/Horizontals_Animation_Backup.unity` to use the pre-placement experience. To remove the feature from the working scene, delete its three added roots in Edit Mode. On **Screen Space Ray Interactor**, revert only the **Enable Interaction with UI GameObjects** prefab property override using the Inspector, then save the working scene. Check that no scene still references the new components or UI action asset before removing the **Pedestal Placement** folder through the Project window. The original pedestal prefab, decorative model, controller and stub retain their original files. Preserve the backup and its metadata.

## O. Modification-boundary verification for the original placement implementation

The before/after comparison covers authored files under `Assets`, `Packages` and `ProjectSettings`. See §L for the verification result and §B for the full inventory. The only intentionally changed pre-existing authored file is `Assets/Scenes/Horizontals_Animation.unity`. The folder's sibling `.meta` is Unity's authored metadata for the new implementation directory.

## Painting-Aligned Pedestal Orientation

The original `FaceCamera()` calculated the direction from the pedestal to the current AR camera. It supplied yaw both when the preview was instantiated and when the anchor was requested, so viewing the pedestal from another angle before confirming could turn it away from the painting's normal.

The AR tracked image lies on its local XZ plane. Its local **+Y** points out from the printed face. XR Simulation passes the marker's pose directly into `XRTrackedImage` and uses its `transform.up` as the surface normal when determining whether the front of the image is in view. The `WhiteOverlay` uses a built-in Plane mesh. Its prefab rotation maps the Plane's local +Y into the hero parent's +X, which the hero parent maps into the tracked root's +Y. Its 1 cm offset also points in that direction. The known outward sign comes from the printed face convention. The camera has no role in resolving yaw or its sign. [Unity XR Simulation image setup](https://docs.unity.cn/Packages/com.unity.xr.arfoundation%406.5/manual/xr-simulation/simulation-environments.html) · [ARCore AugmentedImage pose](https://developers.google.com/ar/reference/java/com/google/ar/core/AugmentedImage#getCenterPose())

While the matching `Horizontals` trackable is in `Tracking`, the coordinator projects `image.transform.up` onto the horizontal world plane. It ignores nearly vertical normals, whose horizontal direction would be unstable, and constructs a rotation with world `Vector3.up`. The pedestal prefab's root +Z is the forward axis. The last valid rotation is cached per trackable. Hero completion locks the cache belonging to the image whose animation finished. Limited or lost image tracking cannot replace that value. If the hero had no usable pose, the brightness restore finishes and the scan prompt asks for a valid painting pose. **Request Pedestal Spawn (Skip Hero)** uses an already detected pose or shows the same instruction, then proceeds to floor search once aligned.

The spawner instantiates the existing root with the cached rotation and the floor hit's position. Dragging still updates the root position only. The anchor request uses the same locked rotation, and `SetParent(anchor.transform, true)` preserves the preview's world pose. In `LateUpdate` the anchored root holds its world rotation while its world position follows the tracked anchor. This compensates for rotation refinements on the visible pedestal while leaving the provider-owned anchor transform alone. The pivot and both items inherit the pedestal heading throughout their original animation sequence. There are no new Inspector fields or references, and the serialized working scene requires no change.

### Files and methods

Paths use `P = Assets/Pedestal Interactive/Pedestal Placement`.

| File | Orientation changes |
| --- | --- |
| `P/Scripts/PedestalPlacementCoordinator.cs` | Adds `TrackedPainting` and `CachePaintingRotation()`. Updates `OnEnable()`, `Update()`, `ScanExistingTrackables()`, `BindHero()`, `RemoveHeroListener()`, `ClearHeroListeners()`, `OnHeroFinished()`, `BeginFloorSearch()`, `RefreshUi()` and `TestSpawn()` to acquire, lock, retain or wait for the painting heading. |
| `P/Scripts/PedestalPlacementSpawner.cs` | Removes `FaceCamera()`. Updates `TrySpawnPreview(Quaternion)` and `ConfirmAsync()` to use the same stored rotation. Adds `LateUpdate()` to maintain world rotation after anchoring and `PlacementRotation` for diagnostics. `MoveToScreenPoint()` already changed only position. |
| `P/Editor AIGenerated/PedestalPlacementSceneAuthoring.cs` | Extends `ReportRuntimeState()` through `LogRuntimeState()` with actual and target Euler angles, angular error, tilt and the camera pose. Adds `SamplePedestalViewAngles()` and its `SampleNextView` callback. The whole file is guarded with `UNITY_EDITOR` because its current directory is outside Unity's special `Editor` folder. The scene configuration command uses its existing references. |
| `P/Documentation/PEDESTAL_PLACEMENT_IMPLEMENTATION.md` | Updates the existing placement guide and records this fix and its validation. |

### Validation of the orientation update

Unity 6000.3.13f1 compiled the modified scripts. **Validate Scene Wiring** passed with the existing AR manager references, pedestal prefab, UI actions, buttons and single EventSystem.

| XR Simulation stage | Pedestal evidence |
| --- | --- |
| Painting detection, hero animation and automatic spawn | Detected the painting, activated the existing tap prompt and saw the strips animate. The floor search followed brightness restoration. The preview spawned at `(-2.312, 0.016, 0.365)` on a detected horizontal plane. Instance `-99702` had world Euler angles `(0°, 90°, 0°)`, `0.000°` of error from the tracked painting heading, and `0.000°` of tilt. |
| View from the left, right and above | Camera yaw ranged from `240.018°` to `299.982°`, with a downward sample at `71.030°` of camera pitch. Pedestal position, world rotation, and `0.000°` of heading error and tilt held at every sample. |
| Skip Hero before detection | Displayed the instruction to scan Horizontals. After the simulation detected the painting and floor, the preview spawned without tapping the hero prompt. Its world rotation and tilt matched the full sequence. |
| Skip Hero with an existing image pose | A separate run detected the painting first and used the cached rotation to begin floor search immediately when the command was selected. |
| Drag raycasts and floor movement | A temporary Editor diagnostic called the production drag raycast with screen positions. The preview translated through five valid positions on the tracked floor, from `(-2.040, 0.016, 0.542)` to `(-1.936, 0.016, 0.326)`. Every sample held `0.000°` heading error, `0.000°` tilt and zero change in scale. A separate left-mouse drag in the Game view moved the preview again, to `(-2.110, 0.016, 0.040)`, with the same heading and tilt. Several earlier mouse gestures and synthetic-input gestures left the preview at its last pose. |
| Confirmation from an angled view | The on-screen **Confirm Position** button created simulated anchor `4BBC1F6171AB038B-AEDAB391DA084A8A` with the bypass off. The viewer was about `16.5°` to the side of the painting normal measured from the pedestal. The same preview kept its position and `(0°, 90°, 0°)` world rotation and opened the Book gate. |
| Simulated anchor rotation refinement | In a separate anchored run, a temporary Editor diagnostic changed the anchor rotation by `15.525°`. The visible pedestal held its position, `0.000°` heading error and `0.000°` tilt. The diagnostic restored the original anchor pose. This was a forced rotation in Play Mode. |
| Pouch transition and anchored views | After the existing lower/swap/raise sequence, Book was inactive and Pouch was active. From the left, right and above, the same instance and anchor retained the confirmed position, world rotation and `0.000°` of heading error and tilt. |

The baseline comparison covers 1,669 files under `Assets`, `Packages`, `ProjectSettings` and at the root solution path. The active scene and its backup matched their original hashes. The hero, pedestal prefab/controller, simulation environment, packages and settings also matched. During the initial inspection the Editor utility and its metadata moved to `Editor AIGenerated`, the old documentation files disappeared from the project and the generated `.slnx` changed. The fix uses the current utility location and restores the requested guide from the identical saved Markdown. Both the moved Editor metadata and the restored documentation metadata match their baseline hashes. The temporary diagnostic script and its metadata were removed before the final compile and wiring check.

### Decisions and limits

The implementation holds the last fully tracked horizontal direction from before placement. Looking away or reacquiring the painting leaves that value locked. An inaccurate initial image pose can still yield an inaccurate heading. The visible pedestal ignores anchor rotation refinements by design. Position still follows the anchor's tracked pose, and the lock is local to the current AR session. Physical ARCore and ARKit devices and touchscreen input were outside this Editor test run.
