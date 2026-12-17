# Antigravity Execution & Skill Routing

Follow all project engineering invariants in `AGENTS.md` (not duplicated here).

## Unity 6 Tooling & Token Discipline
- **Unity CLI over Unity MCP:** Prefer `C:\Users\mohan\AppData\Local\Unity\bin\unity.exe command <group> <action> --project-path "c:\Users\mohan\Documents\Projects\Unity\big plan" --format json` (`scene`, `gameobject`, `component`, `prefab`, `asset`, `script`, `test`, `console`, `diagnostics run_audit`) over installing Unity MCP servers (saves 40–180 MCP tool schemas/turn). Note `unity.exe` is NOT on default `PATH`.
- **Unity 6 / URP / uGUI guidance:** Read the installed `using-unity` skill (`references/unity-cli/unity-cli.md`, `references/unity-pipeline/unity-pipeline.md`, `references/create-ui/create-ui.md`, `references/validate-urp-render-graph-renderer-feature/validate-urp-render-graph-renderer-feature.md`, `references/generate-editor-search-query/generate-editor-search-query.md`) rather than guessing Unity 6 APIs.
- **Windows PowerShell 5.1 constraints:** Use `;` (never `&&`/`||`). Available: `dotnet`, `python`, `unity.exe`, `Select-String`, `[System.IO.StreamReader]`. Unavailable on `PATH`: `rg`, `ctags`, `uv`, `node`, `npx`.

## Workspace Skills (`.agents/skills/`)
Activate the relevant `SKILL.md` and run its read-only PowerShell scripts instead of raw `read_file` on large files:
- **Large YAML / GUID / C# symbol lookup:** `.agents/skills/token-frugal-unity-inspector/SKILL.md`
  - `scripts/Inspect-UnityYaml.ps1` (compact summary of `.unity`/`.prefab`/`.asset` without loading multi-MB YAML)
  - `scripts/Resolve-UnityGuid.ps1` (GUID <-> asset path resolution)
  - `scripts/Index-CSharpSymbols.ps1` (targeted C# type/method line index)
- **Dead code & orphan asset purge:** `.agents/skills/unity-dead-code-purge/SKILL.md`
  - `scripts/Find-UnityOrphanAssets.ps1` (GUID reference scan across scenes/prefabs/assets/build settings/`link.xml`)
  - `scripts/Find-WorkspaceClutter.ps1` (`.bak`, `.tmp`, orphaned root `*.csproj` vs `big plan.slnx`, stale temp dirs)
  - `scripts/Audit-CSharpZeroCallers.ps1` (zero-caller C# symbol audit + `unity.exe command diagnostics run_audit` checklist)
- **Kernel simulation & verification runbook:** `.agents/skills/world-foundation-kernel-ops/SKILL.md` (Kernel/Runtime boundary, `RunKernelTests.ps1`, `link.xml` + `SurvivalSnapshot`, `homogeneousCohort`, `NavigationGrid.Copy()`, LOD parity)
- **Blender <-> Unity character pipeline:** `.agents/skills/blender-unity-character-pipeline/SKILL.md`
