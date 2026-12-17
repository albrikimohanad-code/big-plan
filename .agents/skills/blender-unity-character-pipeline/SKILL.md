---
name: blender-unity-character-pipeline
description: >-
  End-to-end technical pipeline connecting Blender (via MCP another-server) and Unity 6 URP
  (via Unity CLI & com.unity.pipeline) for modular AccuRIG characters, clothing separation,
  weight/normal transfer, Shape Keys (BlendShapes), FBX export/import, and live verification.
  Use when sculpting/rigging characters, separating clothes in Blender, transferring weights or
  shape keys, exporting FBX assets to Unity 6, or driving live Unity Editor & Play Mode checks.
---

# Blender <-> Unity 6 Character & Asset Pipeline

Use this runbook whenever work bridges **Blender (5.x via `another-server` MCP)** and **Unity 6 (`6000.5+` via `unity` CLI / Pipeline MCP)**.

---

## 1. Live Connections & Preflight Verification

### Unity 6 (`c:\Users\mohan\Documents\Projects\Unity\big plan`)
- **CLI (Always preferred when shell is available):**
  ```powershell
  unity status --format json
  unity command --project-path "c:\Users\mohan\Documents\Projects\Unity\big plan" --caller plugin --skill unity-pipeline editor status --format json
  unity command --project-path "c:\Users\mohan\Documents\Projects\Unity\big plan" --caller plugin --skill unity-pipeline console status --format json
  ```
- **Play Mode Verification Loop (Never treat screenshot alone as proof):**
  1. Keep Editor ticking while unfocused: `unity command --project-path "c:\Users\mohan\Documents\Projects\Unity\big plan" editor set_auto_tick` and `editor.playmode set_run_in_background`
  2. Start Play Mode: `unity command --project-path "c:\Users\mohan\Documents\Projects\Unity\big plan" editor.playmode start`, then wait `unity status --until-ready --project-path "c:\Users\mohan\Documents\Projects\Unity\big plan" --format json`
  3. Prove frames advance: `unity command --project-path "c:\Users\mohan\Documents\Projects\Unity\big plan" job wait -- --condition '{"member":"UnityEngine.Time.frameCount","op":"changed"}' --timeout 10`
  4. Capture & check console: `capture game_view` + `console get -- --since <cursor> --level error`
  5. Restore state: `editor.playmode stop`, revert `set_run_in_background -- --enabled false`, `set_auto_tick -- --enabled false`.

### Blender (`another-server` MCP & Swarm Bridge)
- **Permission Boundary:** In Antigravity Swarms, live MCP servers (`another-server` and `unity`) are held by the **Coordinator** (or MCP-enabled subagents), NOT worker containers. Swarm workers (like `@blender_artist`) NEVER attempt to call `another-server` directly; instead they author deterministic `.py` scripts (`bpy`, `bmesh`) in `scratch/` and inspect assets, while the Coordinator runs scripts in live Blender via `execute_blender_code` and shares console output + `look` renders back on the board.
1. Call `get_addon_status` once per session to verify version and capabilities.
2. Call `get_scene_info` (valid fields: `location, rotation, scale, size, ground, parent, details, materials, modifiers, animation, hidden, children, topology, weights, settings`).
3. Use `execute_blender_code` (`bpy`, `bmesh`, `mathutils`) for deterministic geometry, rigging, weight transfer, and exports, passing the user's request cleanly.
4. Use `look` to visually inspect shading, silhouettes, seams, and pose alignment.

---

## 2. AccuRIG (`CC_Base_*`) + Modular Clothing Workflow in Blender

When bringing an AccuRIG body (`Armature` with `CC_Base_*` bones) together with separate clothing meshes (`shirt`, `vest`, `pants`, `shoes`, `hat`):

1. **Pose & Transform Normalization:**
   - Ensure body mesh and clothing occupy the exact same rest pose (e.g., match sleeves from A-pose to T-pose or rig alignment *before* binding weights).
   - Apply transforms (`bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)`) on body and clothes before Data Transfer so raycasting and vertex lookups are exact.

2. **Seamless Normals (`Data Transfer` Modifier):**
   - At collar, cuff, and hem seams where split clothes meet skin or another layer, transfer `Normals` (`Custom Normals`) from the base body using `Nearest Vertex` / `Nearest Face Interpolated`, generate layers, and apply.

3. **Bone Weight Transfer & Unity Skin-Weight Budget (`bpy`):**
   - Transfer `VGROUPS` via `bpy.ops.object.data_transfer(data_type='VGROUPS', use_create=True, vert_mapping='NEAREST_FACE_INTERPOLATED', layers_select_src='ALL', layers_select_dst='NAME')`.
   - Parent clothing to the single master `Armature` (keep an `ARMATURE` modifier pointing to it).
   - **Mandatory Unity cleanup:** Normalize all weights (`bpy.ops.object.vertex_group_normalize_all`) and **Limit Total to 4** (`bpy.ops.object.vertex_group_limit_total(limit=4)`) so Unity GPU Skinning stays clean and artefact-free.

4. **Shape Keys / BlendShapes Transfer (`Surface Deform`):**
   - To make modular clothes follow body morph Shape Keys (belly, chest, waist, shoulders) without clipping:
     1. Bind `SURFACE_DEFORM` modifier on clothing targeting the body mesh (`Basis` aligned).
     2. Loop through each body shape key (`value = 1.0`, others `0.0`), `bpy.context.view_layer.update()`, and save via `clothing.shape_key_add(name=key_name, from_mix=True)`.
     3. Delete the `SURFACE_DEFORM` modifier before FBX export (keep only the baked Shape Keys + Armature modifier).
     4. Add subtle outer clearance (`0.002m - 0.005m`) on extreme morphs where skin pokes through.

---

## 3. Blender -> Unity 6 FBX Export & URP Import Contract

### Blender FBX Export (`bpy.ops.export_scene.fbx`)
- `object_types={'ARMATURE', 'MESH'}`
- `apply_scale_options='FBX_SCALE_ALL'`, `axis_forward='-Z'`, `axis_up='Y'`
- `add_leaf_bones=False` (prevents polluting Unity's Humanoid Avatar)
- `use_mesh_modifiers=False` (preserves Shape Keys and leaves `ARMATURE` intact)
- `use_custom_props=False`, `mesh_smooth_type='FACE'`, `use_tspace=True`
- Ensure Shape Keys and Custom Normals export cleanly; inspect output in Unity before editing scene prefabs.

### Unity 6 URP Import & Runtime Standards
- **Model Tab:** `Import BlendShapes = true`, `Normals = Import` (preserves transferred seamless normals), `Blend Shape Normals = Import`, `Tangents = CalculateMikk`.
- **Rig Tab:** `Animation Type = Humanoid` (`Create From This Model`), `Skin Weights = Standard (4 Bones)` or `Custom` matching Blender limit.
- **Modular Runtime (Zero-GC):**
  - Cache integer BlendShape indices and bone transforms on initialization (`Awake` / cache helper).
  - Never allocate via `GetBlendShapeIndex(string)` or `Transform.Find` inside `Update`/`ApplyDNA`.
  - Use a shared master skeleton (`SkinnedMeshRenderer.bones` remapped to the master rig transforms) so clothing pieces never duplicate hierarchies or desync.
  - Keep `updateWhenOffscreen = false` on secondary modular parts once unified bounds are configured, enabling SRP Batcher / URP Lit shared material atlasing where appropriate.

---

## 4. AI-Generated FBX Texture & Material Collision Guard

AI 3D generators (Tripo, Meshy, Rodin, etc.) hardcode identical internal names and relative `.fbm` paths in every exported FBX (e.g. material `Material`, folder `output.fbm/`, textures `texture_pbr_20250901*.png`). Importing a second AI FBX from the same directory into an existing `.blend` causes Blender (`wm.fbx_import` / `import_scene.fbx`) to match the packed `bpy.data.images` filepath (`...\output.fbm\texture_pbr_20250901.png`) already held in memory from the first outfit, silently replacing the new outfit's textures with the old outfit's packed pixels.

### Mandatory Isolation Protocol Before/After Import
1. **Isolate existing packed images before importing a new AI FBX:** rename any `texture_pbr_*` images already in `bpy.data.images` to `<outfit>_albedo.png`, etc., and clear or namespace their `filepath` (preserving packed bytes or unpacking to a dedicated `<outfit>/` folder).
2. **Immediately namespace newly imported assets:** rename incoming `Material` -> `M_<OutfitName>`, mesh `node_0` -> `<OutfitName>`, and all 4 PBR `bpy.data.images` -> `T_<OutfitName>_{Albedo,Normal,Roughness,Metallic}` with unique paths.
3. **Why this also protects Unity 6:** exporting distinct `M_<OutfitName>` and `T_<OutfitName>_*` names prevents Unity's `ModelImporter` name/texture matching from swapping materials across outfits.
