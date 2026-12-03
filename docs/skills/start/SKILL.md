---
name: start
description: >-
  Bootstrap a Pralaya session by reading AGENTS.md, docs/specs/README.md,
  docs/ARCHITECTURE.md, workspace rules, and either task-matched specs or all
  core specifications (`full`). Use at session start via `/start`.
---

# Pralaya Session Bootstrap (`/start`)

Load authoritative project context before reading code or proposing changes.
Read each target file in full (batch parallel reads; never micro-chunk).

## Argument Modes

Inspect `$ARGUMENTS` (or any text following `/start`):

- **Empty** (`/start`): Run **Step 1 (Always Read)**, summarize what is active, and ask what task to work on.
- **`full`** (`/start full`): Run **Step 1** + **Step 3 (Full Core Sweep)**.
- **Task or area** (`/start <task or area>`): Run **Step 1** + **Step 2 (Route by Task/Area)**, summarize the binding constraints, then proceed with `<task>`.

---

## Step 1: Always Read (Core Baseline)

1. **`AGENTS.md`** — Read the whole file (`1–end`), including Section 5 (`docs/notes/` pause status) and Core Engineering Invariants.
2. **`docs/specs/README.md`** — Core technical specs index.
3. **`docs/ARCHITECTURE.md`** — Layer separation (`Pralaya.Core` ← `Pralaya.Engine` ← `Platforms/DesktopVK`) & build/run commands.

---

## Step 2: Route by Task / Area (Skip Unrelated Specs)

Load only what matches the request:

| Area / Keywords | Files to Read |
|---|---|
| **Any C# / HLSL / Python Code** (`code`, `refactor`, `feature`, `bug`) | `docs/specs/code-craftsmanship.md`, `.editorconfig` |
| **Game Design / Core Systems** (`ai`, `fsm`, `skeleton`, `livery`, `terrain`, `modular`, `ui`, `menu`) | `docs/specs/game-design-spec.md` |
| **Engine / Vulkan / Shaders / Content** (`vulkan`, `desktopvk`, `shader`, `fx`, `content`, `spritefont`) | `docs/notes/engine/001-arsitektur-core-dan-vulkan.md`, `Content/Builder/Builder.cs` |
| **Tests** (`test`, `unit`, `xunit`, `core`) | `.agent/rules/test-architecture.md` |

---

## Step 3: Full Core Sweep (`/start full`)

Read all **Step 1** files plus:

1. **Specs & Craftsmanship:** `docs/specs/game-design-spec.md`, `docs/specs/code-craftsmanship.md`.
2. **Rules & Formatting:** `.agent/rules/test-architecture.md`, `.editorconfig`, `.vscode/settings.json`.
3. **Engine & Content Baseline:** `docs/notes/engine/001-arsitektur-core-dan-vulkan.md`, `Content/Builder/Builder.cs`.

---

## Non-Negotiable Guardrails

- **Language:** Reply to the user in natural **Bahasa Indonesia**; keep code, identifiers, file paths, and CLI commands in **English**, with concise Indonesian learning comments (`// ...`) in code per `AGENTS.md`.
- **Trust order:** `code > AGENTS.md > README.md > docs/notes/ > docs/`.
- **`docs/notes/` Pause Gate:** Do NOT auto-create or update `docs/notes/` files unless the `[PAUSED]` block in `AGENTS.md` §5 is removed or the user explicitly requests it.
- **Code discovery:** Prefer `codebase-memory-mcp` (`search_graph`, `trace_path`, `get_code_snippet`, `get_architecture`) when indexed, falling back to `rg`/grep for `.fx`, `.spritefont`, `.csproj`, or markdown files.
- **Output:** Give a concise bullet summary of the files loaded and key constraints that apply, then continue with the user's request or await instructions.
