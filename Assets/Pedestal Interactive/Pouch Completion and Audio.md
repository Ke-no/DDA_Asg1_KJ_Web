# ITD × DDA · Pouch completion, audio and homepage return

## Completion flow

In `Assets/Scenes/Horizontals_Animation.unity`, colour Big, Medium and Small, then choose **Confirm**. `PouchColoringController` locks colouring, hides its overlay, triggers the assembly Animator and invokes the original `OnPouchInteractionCompleted` event at confirmation time. The shared aiming controller hides the reticle when colouring closes.

The existing pouch model stays on the pedestal. Its body renderers hold the visitor's three colours through their material property blocks. The Animator is on the same root, so it can animate children without swapping the model or touching the colour properties.

At the end of the clip, the Animation Event calls `PouchAnimationEvents.OnPouchAnimationComplete()`. The receiver accepts it only while the completion animation is active and sends its own **On Pouch Animation Completed** UnityEvent once. The Pouch scene instance binds this event to **Return To Homepage → HorizontalsExperienceEnd.OnPouchAnimationFinished**.

## Authoring the final animation

1. In the Project window, open `Assets/Pedestal Interactive/Pouch Coloring/Prefabs/Pouches.prefab` in Prefab Mode. Select the **Pouches root**, which has both **Animator** and **Pouch Animation Events**. The scene instance is named **Pouch**.
2. Open **Window → Animation → Animation**. Select the existing **PouchCompletion** clip. Its 0.8-second placeholder contains only the end event. It has no transform or material animation curves.
3. Use **Add Property** or record Transform changes for the required pouch children. The hierarchy includes Big, Medium and Small with their zippers, strings and metal loops, plus Carabiner and its gate. Keep the assembly root's slot pose and the leather material colour properties out of the clip.
4. Move the existing Animation Event to the new final frame. Select **OnPouchAnimationComplete** as the function and keep one end marker. Save the clip and prefab. Test in Play Mode after colouring all three and pressing Confirm.

`Pouch Coloring/PouchCompletion.controller` starts in **Idle** with no assigned motion. **PlayCompletion** is a trigger for an immediate transition into **PouchCompletion**. The clip is non-looping, there is no outgoing transition, and the Animator holds its final sampled pose. If you temporarily turn off automatic return, you can inspect the finished pose in Play Mode.

## Scene and prefab hierarchy

```text
Horizontals_Animation
├── PedestalPlacementSystem
│   └── UI Audio [UIPressSFX]
└── Return To Homepage [Canvas, CanvasGroup, HorizontalsExperienceEnd]
    └── Black Screen [stretch to fill]

HorizontalsTrackedContent
└── HorizontalsHeroAnimation / SpawnGlow / Hero Spatial Audio

PedestalRoot
└── Audio / Placement Confirmed, Rise, Lower, Book To Pouches

BookExperience
├── Audio / Book Ready, Part Snap, Book Opening
└── HeritageCanvas / Heritage Music

PouchColoringUI
└── Audio / Colour Picked, Colour Placed

Pouches [PouchPedestalLink, Animator, PouchAnimationEvents]
└── Existing Big, Medium, Small and Carabiner branches
```

## Audio assignments

Clips are the existing files in `Assets/Sound Effects/`. All sources have **Play On Awake** off and pitch **1.0**. Only **Heritage Music** loops. All sources except the orb are initially 2D. Select a source to adjust its clip, volume, pitch, spatial blend or distance curve. Disable its AudioSource component to silence that cue. Click the assigned clip in the Project window to preview the original audio. Existing clip import settings are used.

| Clip | AudioSource | Volume | Imported length | Playback point |
| --- | --- | ---: | ---: | --- |
| `BookBindingChime.mp3` | Book Ready | 0.50 | 2.136 s | `BookInteractionManager.InitializeAt` after the assembly becomes visible. |
| `BookBindingSnap.mp3` | Part Snap | 0.62 | 0.157 s | `BookPartSocket.TryDrop` after XRI accepts and the part takes the snap pose. All three sockets share it. |
| `BookHistory.mp3` | Heritage Music | 0.32 | 64.488 s | `BookHeritageUI.Show`. It continues across pages and fades with `FadeOut` before closing. |
| `BookOpening.MP3` | Book Opening | 0.56 | 3.814 s | `SwitchToAnimatedBook` with the **OpenBook** trigger. Any tail stops when the opening clip completes. |
| `ColourPicked.mp3` | Colour Picked | 0.60 | 1.800 s | `PouchColoringController.BeginTransfer` after a painting colour becomes held. |
| `HorizontalsAnimSFX.MP3` | Hero Spatial Audio | 0.72 | 16.536 s | `HorizontalsHeroAnimation.StartOrbSound` as the glowing orb appears. |
| `PedestalConfirm.mp3` | Placement Confirmed | 0.52 | 1.032 s | `PedestalPlacementCoordinator.ConfirmPlacement` after successful anchor confirmation. |
| `PedestalLower.mp3` | Lower | 0.55 | 5.064 s | `PedestalController.LowerRoutine` for a standalone lower or as a fallback for the swap. |
| `PedestalRise.mp3` | Rise | 0.55 | 5.568 s | `PedestalController.RaiseRoutine` for the initial or standalone rise, or as a fallback for the swap. |
| `PedestalRiseLower.mp3` | Book To Pouches | 0.57 | 9.048 s | `PedestalController.TransitionRoutine`, beginning with the descent and continuing across the swap and second rise. |
| `PouchColourPlace.mp3` | Colour Placed | 0.63 | 1.992 s | `PouchColoringController.EndTransfer` after a valid target's colour actually changes. |
| `UIPressSFX.mp3` | UI Audio | 0.32 | 0.744 s | Accepted Move, Done Moving, Previous, Next, Exit, Reset and pouch Confirm actions. |

Pedestal movement is still **3.5 seconds down**, **4 seconds up**. Movement audio fades over the last 0.25 seconds of its motion and then stops. The combined cue replaces both standalone cues for the full swap. Disabling it or clearing its clip enables the standalone fallback. Pedestal position confirmation uses its own cue. The generic UI cue is called inside the accepted UI handlers, so blocked presses and disabled buttons stay silent.

### Hero spatial audio

The orb appears **2.75 m** behind the initial camera pose. The emitter starts at that orb position, then detaches into the same scene during playback so camera or image-tracking motion cannot drag it around. It returns under **SpawnGlow** after the hero fade. The hero's existing **17-second** motion and **1.5-second** visual fade are preserved. The current clip ends naturally before the fade at pitch 1.0. A remaining tail at another pitch fades with the hero.

**Hero Spatial Audio** uses spatial blend **1.0**, volume **0.72**, pitch **1**, Doppler **0**, spread **15°**, minimum distance **1.5 m** and maximum distance **10 m**. The custom rolloff's target gains are **1.00** through 1.5 m, **0.92** at 2.75 m, **0.70** at 5 m, **0.42** at 7.5 m and **0.00** at 10 m. The scene uses the existing listener on the AR camera.

## Homepage transition

**Return To Homepage** owns a screen-space Canvas at sorting order **5000**, with a stretch-to-fill black image. Its CanvasGroup is transparent and does not block input during play. **Return To Home Automatically** starts enabled. After the end event, `ReturnToHome()` checks the destination and fades over **0.85 seconds** of unscaled time. It blocks UI input and fades sounds owned by this scene that are still playing. Then it calls `SceneManager.LoadSceneAsync` in Single mode for **Assets/Scenes/StartScreenScene.unity**.

To hold the finished pose, disable **Return To Home Automatically** on the scene's **Return To Homepage** object. The clip event still fires. An Inspector binding may call its public **ReturnToHome()** after animation completion. Duplicate requests are ignored. A missing destination leaves the finished experience visible and emits a Console warning. A failed load start reverses the fade and restores audio levels.

The current scene list already enables the AR scene and the homepage. There is no Build Settings setup for this snapshot.

## Validation

- Unity 6000.3.13f1 compiled the changes and verified the scene bindings. The running AR scene had one active AudioListener, on the AR camera.
- XR Simulation detected the painting, started its hero animation with an injected touch, kept the orb emitter fixed as the simulated camera moved, and restored the background. Play Mode verified standalone pedestal cues, the real simulated anchor, dedicated confirmation and book-ready cues, accepted snap playback, heritage music and its fade, and exclusive playback of the combined book-to-pouch cue.
- The run checked silent previews, UI-touch exclusion, cancelled transfers, successful pickup and application, and Reset. It confirmed the three actual renderer colour overrides stayed intact during the completion clip. The clip event fired once, the fade blocked input, and the existing StartScreenScene loaded while the AR scene unloaded. A deliberately unavailable destination left the screen visible.
- The existing Book Binding Play Mode smoke test also passed assembly reset, ordered snaps, all four heritage pages, opening and closing clip events, and the pedestal swap.
- Playback was verified through Unity source state and clip bindings. Physical-device behaviour and subjective listening quality were outside this test.
