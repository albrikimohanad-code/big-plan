---
name: token-frugal-unity-inspector
description: >-
  Inspects large Unity scenes (.unity), prefabs (.prefab), ScriptableObject assets (.asset),
  GUID-to-asset mappings, and C# symbol indices in compact (<10 line) summaries using streaming
  PowerShell helpers instead of loading multi-megabyte YAML or large Kernel files into context.
  Use when orienting in a scene/prefab/asset, resolving Unity GUIDs, finding missing scripts,
  or locating C# symbols in WorldFoundation.Kernel/Runtime/Editor.
---

# Token-Frugal Unity Inspector

Never call `read_file` on whole `.unity` scenes (e.g., `Sandyan.unity` ~49.7 MB, `WorldFoundation.unity` ~17k lines), `.prefab` files, or multi-thousand-line Kernel files (`SurvivalSimulation.cs`, `SurvivalSocial.cs`, `SurvivalSocialDecisions.cs`). Use these read-only PowerShell helpers first, then read only the exact 20–80 line slice needed.

> **Workspace note:** `rg`, `ctags`, `uv`, `node`, and `npx` are not on PATH; all helpers below are pure Windows PowerShell 5.1 (`Select-String` / `[System.IO.File]::ReadLines`). For live Editor hierarchy/audit queries when Unity is running, prefer `C:\Users\mohan\AppData\Local\Unity\bin\unity.exe` CLI (see `using-unity`).

---

## 1. Scene, Prefab, & Asset YAML Summary (<10 lines)

Run [Inspect-UnityYaml.ps1](./scripts/Inspect-UnityYaml.ps1) in `summary` mode (default) before reading any `.unity`, `.prefab`, or `.asset`:

```powershell
powershell -ExecutionPolicy Bypass -File ".agents\skills\token-frugal-unity-inspector\scripts\Inspect-UnityYaml.ps1" -Path "Assets\_Project\Foundation\WorldFoundation.unity"
```

### Modes
- **`-Mode summary`** (default): Size, line count, block counts (`GameObject`, `Transform`, `RectTransform`, `PrefabInstance`, `MonoBehaviour`, `MissingScript`, `PackageScript`), top scripts, top prefabs, and top root/object names (or top-level serialized fields for `.asset`).
- **`-Mode scripts`**: Full table of `MonoBehaviour` script counts, first line numbers, GUIDs, and resolved `.cs` paths.
- **`-Mode prefabs`**: Full table of `PrefabInstance` source counts and `.prefab` paths.
- **`-Mode objects`**: Deduplicated `GameObject` name counts (`Name(xN)`).
- **`-Mode search -Pattern "<regex>" -MaxResults 25`**: Prints `L<line> [<blockTag> '<m_Name>']: <lineText>` so you can run a targeted `read_file` on just that block.

---

## 2. GUID <-> Asset / Script Resolution

Run [Resolve-UnityGuid.ps1](./scripts/Resolve-UnityGuid.ps1) to resolve GUIDs across `Assets/` and `Packages/` without opening `.meta` files manually:

```powershell
# Resolve one or more GUIDs
powershell -ExecutionPolicy Bypass -File ".agents\skills\token-frugal-unity-inspector\scripts\Resolve-UnityGuid.ps1" -Guid "8ec165384149f7d45ad7ddde49130d1f"

# Reverse lookup: get GUID for an asset or script
powershell -ExecutionPolicy Bypass -File ".agents\skills\token-frugal-unity-inspector\scripts\Resolve-UnityGuid.ps1" -AssetPath "Assets\_Project\Foundation\WorldDefinition.asset"

# Resolve all unique GUIDs inside a YAML file
powershell -ExecutionPolicy Bypass -File ".agents\skills\token-frugal-unity-inspector\scripts\Resolve-UnityGuid.ps1" -FromYaml "Assets\_Project\Prefabs\Authoring\Prefab_PlayerCharacter.prefab" -MaxResults 30
```

---

## 3. Targeted C# Symbol Indexing

Before opening large `.cs` files (`SurvivalSimulation.cs`, `SurvivalSocial.cs`, `SocialJournalHud.cs`), index type/method line numbers with [Index-CSharpSymbols.ps1](./scripts/Index-CSharpSymbols.ps1):

```powershell
powershell -ExecutionPolicy Bypass -File ".agents\skills\token-frugal-unity-inspector\scripts\Index-CSharpSymbols.ps1" -Path "Assets\_Project\Foundation\Kernel\SurvivalSimulation.cs" -Pattern "Transit|Quest" -MaxResults 30
```

- Use `-Kind types` or `-Kind methods` to narrow results, then call `read_file` with `StartLine` / `EndLine` around the exact returned line number.

---

## Validation

- Confirm command exits with code `0` and output stays compact (summary <= 10 lines).
- Cross-check architecture summaries first via `Documentation/Architecture/13_Architecture_Summary.md` and `07_Script_Reference.md` before scanning individual scripts.
