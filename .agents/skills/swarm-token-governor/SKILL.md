---
name: swarm-token-governor
description: >-
  Enforces token-aware multi-model routing, live quota checks, lean swarm briefs,
  and board hygiene for Antigravity sessions in this repository. Use when choosing
  between standalone Gemini Helium, Orchestrator (Neon/Carbon), or /swarm, before
  spawning or failing over swarm workers, or when auditing model pool quotas.
---

# Swarm Token Governor

Use the cheapest capable execution tier and keep every swarm brief, read slice, and board post minimal. Never duplicate a job across workers or use `/swarm` for sequential tasks.

## 1. Verified Model IDs & Quota Pools

Snapshot from live `swarm(action:'models', all:true)` on `2026-12-18` (always re-query before spawning heavy workers; percentages below are point-in-time only):

| Pool | Model IDs | Snapshot Quota (`resets` UTC) | Count |
| :--- | :--- | :--- | :--- |
| **Gemini (shared)** | `gemini-helium-{low,medium,high,xhigh}` | `95%` (`2026-12-18T22:22:44Z`) | 4 |
| **Gemini (shared)** | `gemini-4-hydrogen-{low,medium,high,xhigh}` | `95%` (`2026-12-18T22:22:44Z`) | 4 |
| **Gemini (shared)** | `gemini-4-neon-{low,medium,high,xhigh}` | `95%` (`2026-12-18T22:22:44Z`) | 4 |
| **Gemini (shared)** | `gemini-4-carbon-{low,medium,high}` | `95%` (`2026-12-18T22:22:44Z`) | 3 |
| **Gemini (shared)** | `gemini-pro-orchestrator` (`Orchestrator (Carbon)`), `gemini-pro-orchestrator-neon` (`Orchestrator (Neon)`) | `95%` (`2026-12-18T22:22:44Z`) | 2 |
| **Claude (partner)** | `claude-sonnet-5-5-{low,medium,high}` | `100%` (`2026-12-18T22:35:55Z`) | 3 |
| **Claude (partner)** | `claude-opus-5-5-{low,medium,high}` | `100%` (`2026-12-18T22:35:55Z`) | 3 |

- **`gemini-helium` is the default executor:** per Google's `2026-12-18` release, it uses **40%+ fewer output tokens** than `gemini-4-hydrogen` at default thinking settings. Inside Antigravity it operates with a **512K context window**.
- Models inside the **same pool** share quota; Gemini and Claude partner quotas are **separate pools**.

## 2. Three-Tier Routing Policy

| Tier | Target Share | Mode / Model | When to Use | Swarm? |
| :--- | :--- | :--- | :--- | :--- |
| **Tier 0** | ~70% | `gemini-helium-medium` or `gemini-helium-high` | Single-file edits, queries, targeted bugfixes, tests, docs | **No** |
| **Tier 1** | ~20% | `gemini-pro-orchestrator-neon` or `gemini-pro-orchestrator` (Neon/Carbon -> Helium) | Multi-file features, coordinated refactors, coupled edits | **No** |
| **Tier 2** | ~10% | `/swarm` with coordinator on `gemini-helium-high` | Genuine parallel, independent slices with disjoint files | **Yes (capped)** |

- **Hard Tier 2 cap:** max **3 authors + 1 verifier**. Do not spawn extra workers for sequential work or tiny edits you would finish faster directly.
- Keep default worker model unset (inherits `gemini-helium-high` coordinator) unless a specific one-shot review/design step justifies another model.

### Scenario Quick Reference

| Task Shape | Route | Notes |
| :--- | :--- | :--- |
| Single-script fix, doc update, YAML/GUID lookup, test run | **Tier 0** (`gemini-helium-medium`) | Default path; zero swarm overhead |
| Tough single-module debug or Kernel logic edit | **Tier 0** (`gemini-helium-high`) | Run `RunKernelTests.ps1` directly |
| Multi-file feature or coupled Runtime + Editor refactor | **Tier 1** (`gemini-pro-orchestrator-neon` / `gemini-pro-orchestrator`) | Planner delegates edits to Helium internally |
| One-shot architecture review or risky design critique | **One-shot** (`gemini-4-carbon-*`, `claude-sonnet-5-5-*`, or `claude-opus-5-5-*`) | Compact brief (<=120 lines); no iterative loops |
| 2–3 genuinely independent slices + separate verifier | **Tier 2** (`/swarm`, coordinator `gemini-helium-high`) | Disjoint `OWN:` paths; cap at 3 authors + 1 verifier |

## 3. Live Quota-Aware Rules

1. **Pre-spawn check:** Call `swarm(action:'models', all:true)` and read `quotas.<model>.quota_remaining` and `quota_resets` before adding any heavy worker. **Warning (verified 2026-12-18):** `swarm(action:'models')` can lag or over-report remaining quota for the Claude partner pool (e.g., displaying `100%` when the App's 5-hour bar is already `50%` used). Treat Claude quota conservatively, verify in the App's `Models & Usage` UI before spawning Claude workers, and prefer `gemini-4-neon-high` for audits when Claude headroom is uncertain.
2. **One-shot gate for expensive models:** Restrict `claude-opus-5-5-*`, `claude-sonnet-5-5-*`, and `gemini-4-carbon-*` strictly to **one-shot design or review** on compact briefs (**≤120 lines**). Never assign them iterative edit/compile/test loops or long board chats.
3. **In-place failover (never kill + re-add):** If a worker hits quota exhaustion, capacity limits, or a low-quota warning, switch it while `waiting` to `gemini-helium-high` to preserve its conversation history and state why:
   ```text
   swarm(action:'model', name:'<worker>', model:'gemini-helium-high')
   ```
   (If a model fails in the Claude partner pool while the Gemini pool has headroom, fail over to `gemini-helium-high`; only switch to the Claude pool if Gemini is constrained and the user approves one-shot spend.)
4. **Stop adding when tight:** Prefer finishing sequentially on `gemini-helium-medium/high` instead of spawning parallel workers during low-quota windows.

## 4. Lean Brief Template (≤120 lines)

Paste and fill only the bracketed fields. Do not attach raw file dumps or multi-MB YAML.

```text
@<worker-name>
OWN: <exact file path(s) this worker exclusively edits; read-only if verifier>
DO NOT TOUCH: <protected paths / other workers' files>
ORIENT (no raw giant reads):
  - Check Graphify graph first (`albrikimohanad-code/big-plan`, indexed at `2b4cade` — note local uncommitted edits aren't in the remote graph until pushed).
  - Run `.agents/skills/token-frugal-unity-inspector/scripts/Index-CSharpSymbols.ps1` (or `Inspect-UnityYaml.ps1` for .unity/.prefab/.asset).
  - Read <=150-line slices via `read_file` StartLine/EndLine only.
TASK: <numbered, verifiable deliverables in 3-6 lines>
VERIFY: <exact command or check, e.g. RunKernelTests.ps1 / read-only diff>
DONE: Post `<=12 lines` to @<next-peer-ONLY> starting with `[done] <summary + paths + checks>`.
```

## 5. Board Hygiene & Lifecycle

- **≤12 lines per post:** Facts, paths, counts, blockers, and commands only—no narration or recaps.
- **`@name` is a wakeup doorbell, never a CC:** Tag only the peer(s) who act next (`author -> @verifier`, `verifier -> @author`). Tag `@coordinator` only for the final deliverable, a blocker, or when no next peer exists.
- **No greetings or acks:** Never post `"hello"`, `"ready"`, or `"acknowledged"`; every post costs woken agents context and a turn.
- **Reference by `#seq`:** Cite earlier posts as `#26` instead of re-quoting them.
- **`[done]` protocol:** Start every final result post after `@mention` with `[done]` (e.g., `@gov-verifier [done] ...`).
- **Wait cleanly:** Pass the highest `seq` you actually read to `swarm_wait(since:<seq>)`; never poll the board in a loop.
- **Reclaim helpers:** Kill any helper workers you added with `swarm(action:'kill', name:'<helper>')` once their work is landed and before posting final `[done]`.

## 6. Honest Platform Limits

- **Per-conversation scope:** A swarm exists only inside the current conversation; boards and workers do not persist or coordinate across separate chats.
- **No automatic invocation or model switching:** Skills and rules cannot auto-trigger `/swarm`, auto-switch the main chat's chosen model before a turn, or auto-run `/compact` (slash commands are user-only).
- **Swarm overhead risk:** `/swarm` **burns tokens faster than a single session if misused**—each worker holds its own context window and every wake processes unread board posts.
- **Point-in-time quotas:** This file records a `2026-12-18` snapshot only. Live quota state always comes from `swarm(action:'models', all:true)`.

## 7. Quick Validation Checklist

- Run `swarm(action:'models', all:true)` before spawning any non-Helium worker.
- Confirm task truly requires Tier 2 (`/swarm`) instead of Tier 0 (`gemini-helium-*`) or Tier 1 (`Orchestrator`).
- Confirm disjoint `OWN:` paths, `<=120`-line brief, `<=150`-line read slices, and `<=3 authors + 1 verifier`.
- Confirm worker failover uses `swarm(action:'model')`, never `kill` + re-`add`.
