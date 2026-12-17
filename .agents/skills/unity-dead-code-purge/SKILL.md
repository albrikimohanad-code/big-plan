---
name: unity-dead-code-purge
description: >-
  Audits and safely removes dead C# files, zero-caller methods/types, orphan Unity assets
  (.prefab, .unity, .asset, .mat, .shader), stale .bak/.tmp/root .csproj clutter, and
  scene-routing mismatches via deterministic GUID and symbol checks. Use when cleaning up
  a subsystem, auditing unused assets/scripts, or enforcing zero-bloat during refactors.
---

# Unity Dead-Code & Orphan-Asset Purge

Use these **read-only** PowerShell audit scripts before proposing or executing any deletion. Never delete files under `Assets/`, `ProjectSettings/`, or root `.csproj` files without completing the verification checklist below and confirming scope with the user.

---

## 1. Detect Workspace Clutter (`.csproj`, `.bak`, `.tmp`, Empty Dirs)

Run [Find-WorkspaceClutter.ps1](./scripts/Find-WorkspaceClutter.ps1):

```powershell
powershell -ExecutionPolicy Bypass -File ".agents\skills\unity-dead-code-purge\scripts\Find-WorkspaceClutter.ps1"
```

Flags:
- Root `*.csproj` files not listed in `big plan.slnx` (active solution only has `WorldFoundation.Kernel`, `WorldFoundation.Runtime`, `WorldFoundation.Editor`).
- `*.bak`, `*.tmp`, `*.tmp.prefab`, `*.orig` files (plus matching `.meta`) outside `Library/` and `Temp/`.
- Empty directories under `Assets/` (note: keep `Assets/Resources` only if intentional; empty folders still carry `.meta` clutter if tracked).
- Leftover non-standard temp/template folders (`SchedulingTests/`, `Assets/HDRPDefaultResources`, `Assets/TerrainSampleAssets`).

---

## 2. Scan Orphan Assets & Unreferenced Scripts (`.meta` GUID Scan)

Run [Find-UnityOrphanAssets.ps1](./scripts/Find-UnityOrphanAssets.ps1) to cross-check every `.meta` GUID under `ScopeFolder` against all `.unity`, `.prefab`, `.asset`, `.mat`, `.controller`, `.overrideController`, `.anim`, `.asmdef`, `.inputactions`, `.terrainlayer`, `ProjectSettings/EditorBuildSettings.asset`, and `ProjectSettings/GraphicsSettings.asset`, plus check scene-routing parity between `EditorBuildSettings.asset` and `WorldDefinition.asset` / `VillageSceneDefinition`:

```powershell
# Non-script assets only (fast)
powershell -ExecutionPolicy Bypass -File ".agents\skills\unity-dead-code-purge\scripts\Find-UnityOrphanAssets.ps1" -ScopeFolder "Assets\_Project"

# Include .cs files (checks both YAML GUID refs and C# type mentions across Assets/ + Tests/)
powershell -ExecutionPolicy Bypass -File ".agents\skills\unity-dead-code-purge\scripts\Find-UnityOrphanAssets.ps1" -ScopeFolder "Assets\_Project\Foundation" -IncludeScripts
```

---

## 3. Audit Zero-Caller C# Types & Methods

Run [Audit-CSharpZeroCallers.ps1](./scripts/Audit-CSharpZeroCallers.ps1) to find `public`/`internal` (or `-IncludePrivate`) types and methods with `<= 1` identifier mention across `Assets/_Project/Foundation` + `Tests/Foundation` and zero `UnityEvent` `m_MethodName` bindings:

```powershell
powershell -ExecutionPolicy Bypass -File ".agents\skills\unity-dead-code-purge\scripts\Audit-CSharpZeroCallers.ps1" -Target "Assets\_Project\Foundation\Kernel" -MaxResults 50
```

When Unity Editor is running, also run Unity 6's native Project Auditor for semantic C#/asset diagnostics:
```powershell
& "C:\Users\mohan\AppData\Local\Unity\bin\unity.exe" command --project-path "c:\Users\mohan\Documents\Projects\Unity\big plan" diagnostics run_audit --format json
```

---

## 4. Mandatory Safe-Deletion Checklist (Before Deleting Anything)

1. **GUID Cross-Check:** Confirm the target `.meta` GUID is absent from all `.unity`, `.prefab`, `.asset` (`WorldDefinition.asset`, `SurvivalExperiment.asset`, `ModularWardrobeCatalog.asset`, `DialogueLexicon.asset`), `.mat`, `.asmdef`, and `ProjectSettings/EditorBuildSettings.asset`.
2. **String / Reflection / `Resources` Check:** Run `Select-String` across `Assets/` and `Tests/` for the filename/type name (`Resources.Load`, `SceneManager.LoadScene`, `GetType`, `link.xml`, `EditorPrefs`, `Shader.Find`).
3. **Scene Routing Parity:** For `.unity` scenes, verify both `ProjectSettings/EditorBuildSettings.asset` and `WorldDefinition.asset` / `VillageSceneDefinition` assets (`Assets/_Project/Foundation/Villages/*.asset`).
4. **Always Delete Paired `.meta`:** When removing any file or empty folder inside `Assets/`, delete its `.meta` file too so Unity does not regenerate dangling metadata or orphan warnings.
5. **Post-Purge Verification Gate:**
   - Run `powershell -ExecutionPolicy Bypass -File "Tests\Foundation\RunKernelTests.ps1"`.
   - If Unity Editor is open, check `unity.exe` `console get -- --level error` after asset refresh/compile.
