---
trigger: model_decision
description: >-
  Model routing, /swarm worker capping, quota failover, and token discipline rules. Activate when choosing models, spawning /swarm workers, handling quota/capacity limits, or managing long/heavy-model sessions.
---

# Model & Token Discipline

Follow the workspace engineering invariants in `AGENTS.md` and consult `.agents/skills/swarm-token-governor/SKILL.md` for full swarm token-governance procedures.

## 3-Tier Model Routing
- **Helium (default):** Routine edits, searches, targeted reads, small fixes, verification runs, and standard `/swarm` workers.
- **Orchestrator (mid-tier):** Multi-file refactors, cross-subsystem integration, planning, and structured code reviews.
- **Heavy models (`Opus` / `Carbon` / `Neon`):** One-shot only for high-complexity architecture, hard debugging, or final adjudication—never as standing or multi-turn default workers.

## `/swarm` Caps & Hygiene
- Cap swarms at **3 authors + 1 verifier**; add helpers only for genuinely parallel, disjoint slices.
- Keep board posts concise (results, not acknowledgements) and never CC `@coordinator` on peer-to-peer handoffs.
- Kill finished helpers before wrapping up, and park with `swarm_wait` instead of polling.

## Quota Failover
- On quota exhaustion, capacity limits, or `[quota]` warnings, switch a `waiting` worker (or yourself) in place using `swarm(action: "model", name: ..., model: ...)` and state why.
- Never `kill` and re-`add` a worker just to change models—that discards its conversation context.

## Context & Read Budget
- Avoid raw reads of large Unity YAML (`.unity`, `.prefab`, `.asset` >100 KB); use `.agents/skills/token-frugal-unity-inspector/scripts/Inspect-UnityYaml.ps1` or `Select-String` first, then read <=150 lines.
- Enforced automatically by `.agents/hooks.json` (`token-guard.ps1`), which blocks unbounded large YAML reads and emits a one-time reminder on heavy models past invocation 10 or 250 KB transcripts.
