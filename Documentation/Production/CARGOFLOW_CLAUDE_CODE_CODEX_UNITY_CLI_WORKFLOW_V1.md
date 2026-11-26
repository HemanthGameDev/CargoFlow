# Cargo Flow — Claude Code + Codex + Unity CLI Workflow V1

**Updated:** 26 November 2026

## 1. Use the tools for different jobs

| Tool | Responsibility | Policy |
|---|---|---|
| Unity Hub + Unity Editor | Create project, configure scenes/assets, visually inspect and run the game | Human source of truth |
| Unity Editor command line | Repeatable tests, builds and editor scripts | Preferred stable automation path |
| Standalone Unity CLI (`unity`) | Install/manage Unity Editors and modules; additional automation | Experimental; optional, not required for gameplay pipeline |
| Claude Code | Primary implementation agent | One bounded task at a time |
| Codex CLI | Independent read-only reviewer by default | Review diffs/tests; no concurrent writes |
| Git | Checkpoints, safe rollback and history | Commit after every approved milestone |

The new standalone Unity CLI is experimental. Unity documentation says that controlling the Editor through this CLI requires the Unity Pipeline package. For our first project, use Unity Editor's own command-line arguments for test/build automation and keep the standalone CLI optional.

## 2. Project instruction files

Create root files after the project exists and Git is initialised:

### `AGENTS.md` (Codex)
Keep concise. Include:
- project goal and approved gameplay loop;
- exact Unity version and Android target;
- architecture boundaries (pure deterministic logic separate from Unity presentation);
- coding conventions and folder structure;
- commands to run EditMode tests and Android builds;
- asset/licence policy;
- “do not copy Pixel Flow” boundaries;
- current sprint task / acceptance checks;
- require report of actual tests, not assumed tests.

Codex automatically reads `AGENTS.md` project instructions. Keep it short; detailed specifications stay in the game-design and pipeline Markdown files.

### `CLAUDE.md` (Claude Code)
Keep it short and tell Claude to:
- read `AGENTS.md` first;
- read `CARGO_FLOW_GAME_DESIGN_BRIEF_V1.md` and the current sprint task only;
- respect the same architecture, scope and licence rules;
- never modify files outside the task's allowed list without asking;
- run required tests and report exact command/results.

Avoid copying the full design brief, asset research and policy checklist into both root instruction files. Refer to documents by filename.

## 3. Low-token implementation/review cycle

1. Start the primary agent in the project root so it sees the correct Git repo and instruction file.
2. Give one task with a narrow goal, allowed files/folders, acceptance criteria and test command.
3. Ask the agent to inspect relevant files before editing. Do not ask it to re-summarise the entire project.
4. Have it implement only that task, run the specified tests and report changed files plus results.
5. Inspect `git diff --stat` and `git diff`; run the test suite once from the terminal.
6. Commit the completed task.
7. Start the second agent in read-only mode and ask it to review the diff and changed files only. Ask for actionable issues, not a rewritten solution.
8. If review finds a real issue, return one small correction task to the writer, rerun tests, commit.
9. Move to the next milestone only after the current checkpoint passes.

Never run Claude Code and Codex as simultaneous writers on the same Unity scene, prefab, ScriptableObject or script. Unity `.meta` files must remain version controlled. Do not let both agents independently reorganise the project.

## 4. Codex permission profiles

Implementation (workspace-only writes; approvals on request):

```powershell
codex --sandbox workspace-write --ask-for-approval on-request
```

Reviewer (read-only):

```powershell
codex --sandbox read-only --ask-for-approval never
```

For a non-interactive one-shot task use `codex exec` with an explicit workspace-write sandbox, for example:

```powershell
codex exec --sandbox workspace-write --ask-for-approval on-request "Review the Cargo Flow grid implementation task. Do not edit files. Return only blocking issues and missing tests."
```

Do not use `--dangerously-bypass-approvals-and-sandbox` / `--yolo` for ordinary project work.

## 5. Claude Code usage

Use the interactive CLI for implementation tasks. For scripted non-interactive tasks, Claude Code supports `-p` / `--print` and allowed tool restrictions; keep such runs narrow and avoid granting broad filesystem/network privileges. Do not ask Claude to run an unbounded “build the entire game” prompt.

## 6. Unity Editor command line

Find the exact installed Editor path in Unity Hub. Example path is version-specific:

```powershell
$Unity = "C:\Program Files\Unity\Hub\Editor\6000.3.xf1\Editor\Unity.exe"
$Project = "D:\UnityProjects\CargoFlow"
```

Run EditMode tests:

```powershell
$Results = "$Project\Artifacts\Tests\editmode-results.xml"
$Log = "$Project\Artifacts\Logs\editmode.log"
New-Item -ItemType Directory -Force (Split-Path $Results) | Out-Null
New-Item -ItemType Directory -Force (Split-Path $Log) | Out-Null
& $Unity -batchmode -projectPath $Project -runTests -testPlatform EditMode -testResults $Results -logFile $Log
```

Run PlayMode tests by replacing `EditMode` with `PlayMode` and using a separate results file.

**Do not add `-quit` to a test invocation.** Unity 6.3 Test Framework documentation says the Editor's regular `-quit` argument is not supported while tests are running.

Use `-executeMethod Namespace.BuildScript.BuildAndroidAab` for a dedicated static method under an `Editor` folder. That method should configure `BuildPlayerOptions`, build the selected Android Build Profile and return a non-zero Editor exit code on failure. Build scripts can have their own `-quit` flow after the build method completes.

## 7. Task prompt template

```text
TASK: [one system only]

Read AGENTS.md, the current sprint file and only the source files relevant to this task.

GOAL:
[one measurable outcome]

ALLOWED FILES:
[list folders/files]

DO NOT:
- edit unrelated scenes, prefabs or packages;
- change the approved puzzle rules;
- add a third-party package without asking;
- replace existing work or delete files;
- claim tests passed unless you ran them.

ACCEPTANCE CRITERIA:
[short checklist]

VALIDATION:
[exact Unity Test Runner or command-line test command]

FINAL RESPONSE:
- files created/changed;
- design/architecture decisions;
- tests actually executed and results;
- remaining limitations;
- recommended next bounded task.
```

## 8. First agent assignment after Git baseline

Claude Code: implement pure C# grid primitives and deterministic Level 01 simulation core only. No 3D assets, no UI polish, no IAP implementation and no extra levels.

Codex: read-only review of the resulting diff, exact direction/entry-exit rules, cycle detection, deterministic parcel ordering and tests.
