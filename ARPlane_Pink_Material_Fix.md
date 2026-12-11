# Fix: ARPlane material rendering pink

**Date:** 2026-12-11
**Unity:** 6000.3.13f1 (Unity 6.3 LTS), URP 17.3.0, AR Foundation 6.5.0
**Scene affected:** `Assets/Scenes/Horizontals_Animation.unity`

## Symptom

Detected AR planes showed up solid pink/magenta. In the Project window, the
`ShadowReceiver` material and the `ShadowReceiver` shader graph preview were both pink.

## How the plane is set up

- `XR Origin (AR Rig)` → `ARPlaneManager` → **Plane Prefab** is overridden in the scene to
  `Assets/MobileARTemplateAssets/Prefabs/ARFeatheredOcclusionPlane.prefab`.
- That prefab's `MeshRenderer` uses two materials:
  1. `MobileARTemplateAssets/Materials/ShadowReceiver.mat` → shader graph
     `Shaders/ShadowReceiver/ShadowReceiver.shadergraph` ← **this was the pink one**
  2. `MobileARTemplateAssets/Materials/OcclusionMaterial.mat` → `AR/Occlusion`
     (compiled fine, not involved)

## What I ruled out

| Check | Result |
|---|---|
| Render pipeline asset assigned (Graphics + all 3 Quality levels) | OK, `URP-Performant` on all of them |
| Build profiles overriding graphics/quality settings | None |
| Missing shader / material GUID references | None, all resolve |
| Android graphics API | Vulkan, works with URP |
| Shader graph JSON / URP target settings | Valid (URP Unlit, Transparent) |
| Runtime scripts swapping plane materials | None (`ARPlaneMeshVisualizerFader` only sets `_PlaneAlpha`) |

## Root cause

The shader graph calls a Custom Function from
`Assets/MobileARTemplateAssets/Shaders/ShadowReceiver/ShadowReceiverShaderFunctions.hlsl`.
That file had a **variable-name typo**:

```hlsl
#if defined(_MAIN_LIGHT_SHADOWS_SCREEN) && !defined(_SURFACE_TYPE_TRANSPARENT)
        float4 shadowCoord = ComputeScreenPos(TransformWorldToHClip(WorldPos));   // declared as "shadowCoord"
#else
        float4 shadowCoords = TransformWorldToShadowCoord(WorldPos);
#endif
        Shadows = MainLightShadow(shadowCoords, ...);                            // used as "shadowCoords"
```

In the first branch, `shadowCoord` is declared but `shadowCoords` is used, so that branch
does not compile ("undeclared identifier").

The bug can look harmless because the graph is Transparent, so its main forward pass
defines `_SURFACE_TYPE_TRANSPARENT` and skips that branch. However, the generated shader
also has **MotionVectors, ShadowCaster, SceneSelectionPass and ScenePickingPass** passes.
These passes do **not** define `_SURFACE_TYPE_TRANSPARENT`, but they still include this
function and compile the `_MAIN_LIGHT_SHADOWS_SCREEN` keyword variant. In those variants the
broken branch is compiled, the shader fails, and Unity falls back to its pink error shader.

(This was confirmed with Shader Graph's *View Generated Shader* output: the ShadowCaster
pass contains the `#include` and the call to `MainLightShadows_float`, plus the
`_MAIN_LIGHT_SHADOWS_SCREEN` multi_compile, and has no `_SURFACE_TYPE_TRANSPARENT` define.)

## The change (the only file edited)

**File:** `Assets/MobileARTemplateAssets/Shaders/ShadowReceiver/ShadowReceiverShaderFunctions.hlsl`
**Line 10**, renamed the variable so both branches declare the same name:

```diff
-                float4 shadowCoord = ComputeScreenPos(TransformWorldToHClip(WorldPos));
+                float4 shadowCoords = ComputeScreenPos(TransformWorldToHClip(WorldPos));
```

- One word changed. No logic changed, and no other code, materials, prefabs, scenes or
  settings were touched.
- The file's CRLF line endings and encoding are preserved.
- `ComputeScreenPos` is still available in URP 17.3 (`ShaderVariablesFunctions.deprecated.hlsl`).
- A backup of the original file was kept outside the project (session scratchpad).

## Editor step performed (no files changed)

Unity re-imported the `.hlsl` automatically, but it did **not** re-import the shader graph
that includes it. To rebuild the cached shader, I ran **right-click → Reimport** on
`ShadowReceiver.shadergraph`. This single asset was re-imported (not *Reimport All*). It
only regenerates data in `Library/` and doesn't modify any source asset.

If you pull this fix on another machine and the plane is still pink, do the same:
right-click `ShadowReceiver.shadergraph` → **Reimport**.

## Verification

After the reimport:
- The `ShadowReceiver` material and shader graph previews render normally (no pink).
- The imported shader now lists its full URP keyword set (`_MAIN_LIGHT_SHADOWS*`,
  fog, instancing, etc.). Before the fix it showed only the 4 stereo keywords and queue 2000,
  which is the error-fallback shader.
- Console: 0 errors, 0 warnings.

Not yet tested on a device. Build to Android and scan a surface to confirm on hardware.

---

# Follow-up (2026-12-12): Hummingbird rendering pink

## Symptom

`Assets/Prefab/HummingBird.prefab` (in `StartScreenScene`) rendered solid pink in the Scene
and Game views.

## How the bird is set up

- The prefab is a variant of `Assets/Models/lowpoly_humming-bird_animated.glb`, imported
  by **glTFast 6.21.0**. The prefab does not override any materials.
- The `.glb` contains 3 plain PBR materials (`Kolibri`, `Eyes`, `Claws`) and uses no glTF
  extensions. glTFast assigns them its URP shader graph
  `Shader Graphs/glTF-pbrMetallicRoughness`, which comes from the package.

## Root cause

The **cached import** of glTFast's `glTF-pbrMetallicRoughness` shader graph was wrong. The
shader graph file supports URP, Built-in and HDRP, but Unity's stored import result only
contained the **Built-in Render Pipeline** version:

- Its compiled code came from `UnityCG.cginc` (a Built-in include).
- The SRP Batcher reported: *"Builtin property found in another cbuffer than UnityPerDraw
  (unity_SpecCube1_HDR)"*.

URP can't use a Built-in-only shader, so every material using it rendered pink.

The earlier ShadowReceiver shader graph showed the same thing: an incomplete cached import
that rendered pink until it was re-imported. The most likely cause is that these graphs were
imported while URP's Shader Graph support wasn't loaded in the Editor (for example on first
open or during a script-compile error). Unity then kept that result in `Library/`.

The `.glb`, the prefab, the materials and the package itself were all correct.

## Fix (no files changed)

In the Project window I selected the three glTFast shader graphs:
- `Packages/com.unity.cloud.gltfast/Runtime/Shader/glTF-pbrMetallicRoughness.shadergraph`
- `.../Shader/URP/glTF-pbrMetallicRoughness-Clearcoat.shadergraph`
- `.../Shader/HDRP/glTF-pbrMetallicRoughnessStackLit.shadergraph`

and ran **right-click → Reimport** (not *Reimport All*).

This only rebuilds Unity's cache in `Library/`. No source code, scene, prefab, material,
model or package file was edited, and no references between objects changed.

## Verification

- The hummingbird now renders with its teal texture in the Scene view.
- The three shader graph previews are grey (normal) instead of pink.
- The Editor log shows the three re-imports finishing with no errors.

Not yet tested in a phone build.

## Important for teammates / other PCs

`Library/` is **not** in git, so each machine has its own cached imports. If the bird (or
any shader-graph material) shows pink on another PC, select the affected shader graph and
right-click → **Reimport**. To re-import every shader graph at once, search `t:Shader` in
the Project window, select the Shader Graph results, and use Reimport. This changes no files.

## Note on other working-tree changes

`ProjectSettings/QualitySettings.asset` (line endings only) and
`Assets/Text Font/Dosis-Medium SDF.asset` changed on disk at 23:57:24, before this hummingbird
work started. That was right after URP's Render Pipeline Converter was run and the project
was saved in the Editor. They are not part of either fix and were left as they are.

## Note on the folder move

`git status` also shows about 744 "deleted" files under `Assets/Horizontals Animation/` and
`Assets/Pedestal Interactive/`. These were **not** caused by this fix. They are a folder move
made in the Unity Editor at 23:26, to `Assets/HorizontalsAR Experience/` (along with
`Firebase`). Every "deleted" path was checked and exists at the new location. Git shows a
move as delete + untracked until both sides are staged together.
