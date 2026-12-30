---
name: audit
description: 'Use when the user says "audit", "/audit", "аудит", "проверь структуру", "/structure-audit", "нейминг структуры", "рефакторинг"/"refactor" for whole-codebase work, or wants code improved against Rules/*.md. One skill, two stages: (1) audit the entire codebase against Rules/*.md (categories A–F + structure) and produce a detailed fix plan — a human-readable table with explanations and statuses, saving it to .mimocode/plans/audit-fixes-YYYY-MM-DD.md — fixes are NOT applied immediately, they happen later on the user''s signal; (2) apply the approved plan in gated batches (build/format/HealthCheck/touched suites after each batch, one /commit per batch, structural moves with docs sync) and update plan statuses. Deeper than /review: /audit = full two-stage run with a plan file; /review = quick single-run report, no plan file, no fixes. NOT for uncommitted-changes review (/review-commit) or PR reviews (/review-pr).'
---

# Skill: Full Code Audit & Refactor

Two stages, explicitly separated in time:

1. **Diagnosis (this invocation):** audit the whole codebase against `Rules/*.md` → detailed
   fix plan with explanations and statuses → present the table → STOP. **The audit NEVER fixes
   anything in the same run** — plan only; fixes happen in a separate, later invocation
   (Stage 2) on an explicit user signal.
2. **Treatment (later, on the user's signal — same or another session):** read the plan file,
   apply pending items in gated batches through `/commit`, update statuses, close the plan.

The plan file is the cross-session state: it must contain everything a future session needs.

---

## Stage 1 — Audit

### Step 1: Load rules (main agent)

Read ALL files in `Rules/` **in full** — these are the user's authoritative rules and the
primary audit source. Two check layers always run, never one without the other:

1. **User's rules layer** — every `Rules/*.md` is read before scanning; every finding that
   comes from a rule cites the exact file (and section when the rule has headings).
2. **Agent's own checks layer** — correctness bugs, race conditions, error-handling smells,
   data-loss risks, API-misuse and anything else the written rules do not cover — reported
   with `agent-check (<one-line why>)` in place of the rule reference.

A finding may come from either layer; an audit that only re-lists rule violations or only
uses the agent's judgment is incomplete.

**Coverage precondition — check BEFORE spawning:** the categories that judge runtime
behaviour (E1, E2, Z, and the behavioural half of W) are only as good as the suite's ability
to run. Confirm the relevant suites are green first — at minimum `GitHubUi` for the UI rules.
If a suite is red for environmental reasons (expired storageState, missing secrets, dead
sandbox), write `coverage: limited — <suite> not runnable` into the plan header instead of
implying a full audit. The 2026-12-19 run shipped while GitHubUi was red and therefore missed
five real UI defects (status badge rename, live tab counts, navigation race, onboarding
popover intercept, exact-name tab match) that only surfaced after the refresh.

### Step 2: Collect files (main agent)

```powershell
Get-ChildItem -Recurse -Include "*.cs" | Where-Object { $_.FullName -notmatch "\\obj\\" } | Select-Object -ExpandProperty FullName
```

**Exclusions (never touched in later fixes either):** `documentation/Katas/` (training,
read-only), `bin/`, `obj/`, `.mimocode/node_modules/`, generated files.

### Step 2b: Roslyn analyzer pass (main agent) — always runs with Steps 1–2

The repo ships an always-on Roslyn layer (`Roslynator.Analyzers` in `Directory.Build.props`,
curated set in `.editorconfig`):

```powershell
dotnet build --verbosity normal --no-incremental   # collect every `warning RCS*/IDE*`
dotnet format analyzers --verify-no-changes        # exit != 0 → analyzer violations exist
```

- Every diagnostic becomes a normal audit finding in the plan: exact `File:Line`, `Rule` column
  = the diagnostic id (`RCS1213` etc.) plus which `Rules/*.md` clause it enforces; the
  remediation column follows the id's code-fix.
- Zero diagnostics → report a clean analyzer pass in the report (one line).
- A curated-set gap (a rule class the set should cover but does not) is itself a finding
  (suggestion to add `dotnet_diagnostic.<id>` to `.editorconfig` — Stage 2, with approval).

### Step 2c: Mutation sensitivity pass (main agent) — runs with Steps 1–2

`Rules/test-practices.md` → "Mutation sensitivity check" made executable (hard rule,
user 2026-12-28). Offline only — never the live suites:

```powershell
dotnet tool restore   # pinned dotnet-stryker from .config/dotnet-tools.json
Set-Location Api
dotnet tool run dotnet-stryker -- -p Core.csproj -m "**/Helpers/**/*.cs" `
  --test-case-filter "Category=Core" -r Markdown -O "$env:TEMP\gredja-audit-stryker"
```

- Every **Survived** mutant that changes BEHAVIOR (logic, condition, LINQ method, removed
  assert) and every **NoCoverage** on an executable helper line becomes a normal plan row:
  `Rule` = `test-practices.md → Mutation sensitivity check`, remediation = "add/extend the
  offline `Category=Core` test that kills this mutant".
- Survived mutants in diagnostic text only (because-messages, Inconclusive wording) —
  recorded in the report as accepted noise, NOT plan rows.
- Tool/report problems (manifest missing, run fails) are reported as one line — the audit
  continues; never install a floating global tool to work around it.

### Step 3: Audit by category (main agent + parallel `general` subagents)

Group findings by category; each subagent reads its own `Rules/*.md` files IN FULL first
(user's rules layer), then scans ALL `.cs` (grep-driven whole-repo coverage is fine, sampling
is not), additionally applying its own correctness/concurrency/security judgment
(agent's checks layer — report those with `agent-check (why)` in the Rule column).

#### Category A: Naming & Types (general subagent)
`Rules/code.md`: PascalCase/camelCase/_camelCase; no abbreviations; Boolean prefix
Is/Has/Can/Should; file-scoped namespaces; one class per file; `var`; lambda params singular nouns.

#### Category B: Code Style (general subagent)
`Rules/code-style.md`: specific exceptions, no exception flow control; `Any()` over
`Count() > 0`; `FirstOrDefault(pred)`; interpolation/StringBuilder/`IsNullOrEmpty`; magic
strings (2+ same-meaning → const); null safety (`is not null`, no `null!`); pattern matching.

#### Category C: Code Principles (general subagent)
`Rules/code-principles.md`: guard clauses; expression-bodied single-expression members; no
magic numbers; no nested ternaries; braces; blank line before return; SOLID points as written.

#### Category D: Models & Config (general subagent)
`Rules/models.md` + `Rules/config.md`: ModelResponse/ModelRequest suffixes; nullable rules;
plain containers; JSON names only via `JsonFields`; endpoints only in `Core/Config/*Endpoints.cs`
(no hardcoded URLs in tests).

#### Category E1: Tests & Assertions (general subagent)
`Rules/assertions.md` + `Rules/test-practices.md` + `Rules/categories.md`: FluentAssertions
only; isolation + register-then-assert + teardown-last; category boundaries; `[Description]`
↔ OB sections; non-existent ID pattern; `ShouldHaveError` where OB documents the message;
guarantee-data and read-after-write patterns; seed/negative-floor methodology.

#### Category E2: UI & Localization testing (general subagent)
`Rules/ui-testing.md` + `Rules/localization-testing.md`: locators live only on Page/Form
(helpers receive `ILocator`); live-snapshot rule for new locators; waits wait for the OUTCOME
of an action, never only the URL; storageState auth + device-trust injection; UI write → API
cleanup; language-agnostic locators, expected values in fixtures, no per-language branching,
no writes to the demo site.

#### Category F: Comments (general subagent)
`Rules/comments.md`: zero-default decision procedure; regex comments mandatory; no
WHAT-comments/AAA/dividers; no TODO/FIXME in committed code; provenance notes belong to OB
(measured-dated WHY comments are sanctioned — do not flag them).

#### Category R: Structure & placement (general subagent — absorbed `/structure-audit`)
Placement only — naming of CODE symbols is Category A's job. Inventory first:
```powershell
foreach ($proj in @('Api','Core','E2E','Ui','AllureAdapter')) {
  Get-ChildItem $proj -Recurse -File -Include *.cs,*.csproj |
    Where-Object { $_.FullName -notmatch '\\(bin|obj)\\' } |
    ForEach-Object { $_.FullName.Replace("$PWD\$proj\", '') }
}
Get-ChildItem -Directory | Where-Object { $_.Name -notmatch '^\.' }
Get-ChildItem -File | ForEach-Object Name
# plus .mimocode/skills/, Scripts/, documentation/, Rules/; tracked root (git ls-files) vs ignored (git check-ignore)
```
Then check for EVERY folder/file:
- **Does the name equal the content?** (`Helpers/` must hold helpers only; plural consistency
  `Tests/` vs `Test/`; `Pages/` = page classes only; duplicated path segments like `Ui/Helper/UiHelper/`)
- Namespace ↔ folder and file name ↔ type name (one class per file)
- Layer violations (models with logic, tests inside Core, infra mixed with fixtures)
- Root hygiene: tracked junk/caches/logs/docs-in-disguise (git ls-files vs check-ignore)
- Dead/empty folders (`.gitkeep`-only); files with no consumers (grep usage before claiming)
- Future-proof placement per `Rules/code.md` → File Layout

Structure findings go into the same fix plan with move/rename proposals (verdicts:
`RENAME` / `MOVE` / `SPLIT` / `DELETE` / `UNTRACK`); the actual moves are executed in Stage 2
as their own batch — one move per flow + docs sync + gates (Step 5).

#### Category S: Security & log hygiene (general subagent)
Secrets must never be born or printed: hardcoded tokens/passwords/keys in code or tracked
configs; `Authorization`/`Token`/cookie values leaking into log lines (request/response body
logging, exception messages, `Console`/Serilog output); `.env`-like files tracked by git;
secrets interpolated into `[Description]`/test data; test logs under `%TEMP%`/`TestResults`
that would contain credentials if a test fails. PII (e-mail addresses and other
personally identifiable data) is the same leak class: unredacted e-mails in Serilog/`Console`
output, exception messages, reports or `[Description]`/test data — reports already redact via
`RedactPii`, so a raw e-mail reaching a log line is a finding, not a style note. Evidence:
`grep` the token prefixes
(`ghp_`, `github_pat_`, `Bearer `) and known env names (`GITHUB_PAT`, `GITHUB_UI_*`, passwords)
outside sanctioned config readers.

#### Category Y: Async & concurrency (general subagent)
Blocking over async (`.Result`, `.Wait()`, `.WaitAndRetry`-style sync waits on Tasks);
`async void` methods (except event handlers the framework requires); discarded/`_`-elided
Tasks with side effects (fire-and-forget); shared mutable static state without synchronization
(dictionary/list mutated from parallel tests, non-thread-safe `StringBuilder`/file writes across
tests); `lock` bodies doing I/O for the whole operation.

#### Category Z: Determinism & rerunnability (general subagent)
Culture/timezone dependence (`DateTime.Now` vs injectable clock in asserts, `ToString()`
without invariant culture in comparisons, calendar/date asserts without fixed input);
test-order dependence (shared static counters, mutate-then-read global fixtures); re-run
state (what survives a failed cleanup, what the next run assumes fresh); fixed sleeps without
measured WHY; reliance on external services beyond the sanctioned sandbox.

#### Category W: Document sync — code ↔ docs (general subagent)
The document-sync rule made executable: config endpoints ↔ `*ObservableBehaviour.md`;
`[Description]` ↔ existing OB sections (UI-N/E2E-N); behavior that Rules/* prescribe ↔ what
the code actually does (stale rule wording vs live behavior — e.g. counter formats that
changed); OB claims with `verified {date}` older than the code that contradicts them.

#### Category U: Dead code & unused members (general subagent)
Private fields/methods/constants with zero callers (grep each candidate — no guessing);
unused test helpers and page-object methods; orphaned endpoints/models no test touches;
stale `#if`/conditional branches. **Before reporting anything as dead: grep `Rules/*.md` —
a rule-documented utility is API, not dead code** (`RandomIntExclusive` lesson).

### Execution map — who does what (fill this in the report)

| Check | Owner |
|---|---|
| A–D, E1, E2, F, R, S, Y, Z, W, U | one subagent per category (parallel, `general` — it must be able to WRITE its part file) — writes `part-<Category>.md` + `DONE`, replies one line |
| Roslyn analyzer pass (Step 2b: build RCS/IDE inventory + `dotnet format analyzers`) | main agent — always-on tooling layer feeding plan rows |
| Wait for all 13 part files → write the plan file | ONE `general` collector subagent (Step 4) — polls the FOLDER (never the sibling actors), copies rows verbatim, replies one line |
| Spawn everything, poll the collector, row-count reconciliation, spot-check, presentation | main agent — never blocks on the 13 categories; polls the collector's `status`, acts on a stuck category only after the collector names it |
| Fixes (Stage 2) | main agent, batches → gates → `/commit` |

Each subagent tags its rows with the category — the main agent rolls them into plan batches
by owning area (Core/Api/Ui/adapters/infrastructure).

Each subagent returns a table:
```
| Severity | File:Line | Rule | Current | Suggested |
```
`Rule` = `Rules/<file>.md` (+ section) for user-rule findings, or `agent-check (<why>)` for
the agent's own findings — both layers are always checked (Step 1).
Severity: `major` (rule violation, bug risk) | `minor` (style, suboptimal) | `style` (cosmetic).

**Delivery — file-based fan-in (contract):** the table goes to disk, NOT into the chat.
Before the first spawn, clear `%TEMP%\gredja-audit\` (stale `part-*.md` from an earlier run
must never be mistaken for this run's data). Each subagent writes **exactly one file** —
`%TEMP%\gredja-audit\part-<Category>.md` (create/overwrite) whose LAST line must be exactly
`DONE`. Nothing else may be written there: the roll-up reads only `part-*.md`, and the
collector reports any unexpected file in its final line (observed 2026-12-19: category F
wrote two stray `.txt` files alongside its part file).
Until that marker is present the collector (which polls the folder) treats the file as still
being written and must not read it; a marker such as `DONE.` with punctuation does NOT count.
Only after the file is complete the subagent replies with a single line:
`part-<Category> done` — never the table itself (the main context must not be flooded by
13 full tables; files also survive compaction/session restart). Main does not pace itself by
those replies — it polls the collector instead (Step 4).
After Step 4 has verified the plan against the parts, delete `%TEMP%\gredja-audit\`
(the plan file is the durable artifact from then on).

**Standard exclusions for subagents:** `AllureTestResultBuilder` dictionary keys (Allure JSON
spec); `[Category("...")]` values are enum-like; fallback values (`"Tests"`, `"Unknown"`) stay
inline; test data literals inside tests are expected.

### Step 4: Detailed fix plan — the deliverable of Stage 1 (collector subagent + main agent)

**No fixes in this stage — none at all.** The audit produces ONLY a plan.

**Who waits for whom.** The collector watches the **files**, never the sibling actors — a
subagent cannot see its brothers (`spawn` / `wait` / `status` / `cancel` belong to primary
only, M3+). Main does not wait on the 13 categories either: it spawns everything, then polls
the collector. The 13 reply one line each and those replies are ignored for pacing purposes.

**Spawn order (Step 3 tail, main):** clear `%TEMP%\gredja-audit\` → spawn the 13 category
subagents → **immediately spawn the collector too**, without waiting for a single
`part-<Category> done`. The collector starts polling in parallel with the categories.

**Collector brief (ONE `general` subagent — brief = contract):**

1. In ONE bash call, poll `%TEMP%\gredja-audit\` every ~15 s until the folder holds all 13
   expected files (`part-A.md`, `part-B.md`, `part-C.md`, `part-D.md`, `part-E1.md`,
   `part-E2.md`, `part-F.md`, `part-R.md`, `part-S.md`, `part-Y.md`, `part-Z.md`,
   `part-W.md`, `part-U.md`) **and each of them ends with a line that is exactly `DONE`** (no
   period, no trailing text). A file that exists but has no `DONE` tail is still being written
   — keep waiting. **Hard deadline 45 min**: the waiting cost is yours to bear and main stays
   free, so never shorten it for speed — the 2026-12-19 run needed three attempts (12 min and
   18 min both came back `partial`) before one category had finished reading its rules.
2. Deadline reached with fewer than 13 ready → **do not roll up a partial set**: reply
   `partial: <K> of 13 ready, missing: <letters>` and stop. Never read a file without `DONE`.
3. All 13 ready → read EVERY part file in full. Report in your final line any file in the
   folder that is not one of the 13 expected names (a category wrote extra output).
4. Create/overwrite `.mimocode/plans/audit-fixes-<YYYY-MM-DD>.md` exactly as specified under
   "The plan file must contain" below — **inline that whole specification into the brief**;
   the subagent is never sent to read this skill file (what is not in the brief does not
   exist for it).
5. **Copy rows with content verbatim:** one part row = one plan row. No merging, no dropping,
   no rewording of `Sev` / `File:Line` / `Rule`; explanations are carried over as written;
   every status starts at `pending`. The ONE permitted change is markdown escaping: write
   `|` inside a cell as `\|` so the table stays renderable (a cell containing a regex
   alternation like `(?:a|b)` otherwise shifts every later column) — escaping is formatting,
   not content, and is not a breach of "verbatim".
6. Reply with EXACTLY one line and nothing else — no `Status` / `Summary` wrapper:
   `plan written: <path> (N rows, K of 13 categories)` — or the `partial: ...` line from 2.

**Main while the collector runs:** poll it with `status` roughly once a minute (non-blocking);
main stays free for other work between polls. Never block on the 13 categories directly, never
blind-repeat `wait`.

**Stuck category (main only):** the collector's `partial:` line names what is missing → main
then runs `status` → `send` wrap-up → `cancel` on that actor and either re-spawns it or falls
back to rolling up itself. The collector has no authority over siblings and must not try.

**Verification (main — the collector is a messenger, not an authority):**

```powershell
# Row count that survives a part file missing its separator row (observed 2026-12-19:
# part-Z.md had a header but no separator, so "pipes - 2 per file" undercounted by one and
# reported a false mismatch). Subtract the separator only when one is actually present.
function Get-DataRowCount([string]$path) {
    $pipe = @(Get-Content $path | Where-Object { $_ -match '^\|' })
    $hasSeparator = @($pipe | Where-Object { $_ -match '^\|(\s*-+\s*\|)+\s*$' }).Count -gt 0
    $pipe.Count - 1 - [int]$hasSeparator      # every table has a header; separator sits under it
}

$parts = Get-ChildItem "$env:TEMP\gredja-audit\part-*.md"
$partRows = ($parts | ForEach-Object { Get-DataRowCount $_.FullName } | Measure-Object -Sum).Sum
$planRows = Get-DataRowCount <plan path>
$partRows -eq $planRows                       # must be True, and equal the collector's N

# Every File:Line cell must resolve — a subagent once cited the wrong document
# (row 119 pointed at GitHubObservableBehaviour.md, the text lives in GitHubUiObservableBehaviour.md)
$refs = Select-String -Path <plan path> -Pattern '^\|\s*\d+\s*\|[^|]*\|\s*([^|]+?)\s*\|' |
    ForEach-Object { $_.Matches[0].Groups[1].Value }
$missing = $refs | ForEach-Object { ($_ -split ':')[0].Trim() } | Sort-Object -Unique |
    Where-Object { $_ -and -not (Test-Path -LiteralPath $_) }
$missing.Count                                # must be 0

# Column count per row: an unescaped | inside a cell shifts every later column
$table = @(Get-Content <plan path> | Where-Object { $_ -match '^\|' })
$expected = ([regex]::Matches($table[0], '(?<!\\)\|')).Count
@($table | Where-Object { ([regex]::Matches($_, '(?<!\\)\|')).Count -ne $expected }).Count   # must be 0
```

All three checks green → read the plan file ONCE (main needs it to present), spot-check 2–3
rows against their part files (all columns, `Rule` included), then go to the presentation
below. Take `N` from the collector's `plan written: <path> (N rows, ...)` line — subagents
tend to wrap it in a Status/Summary block, so extract that line, never parse the whole reply.

Any check red, plan file missing, a `partial:` reply, or a collector that never answered
(timeout → `status` → `send` wrap-up → `cancel`) → **fallback: main rolls up itself** — reads
each ready part in full and writes the plan. The collector is an optimisation, never a single
point of failure.

Delete `%TEMP%\gredja-audit\` once the plan is verified (the plan file is the durable artifact
from then on).

The plan file must contain:

1. Header: date, scope (files reviewed), totals (X major / Y minor / Z style), source branch.
2. **Batches (fixed fix order):** group items into fix batches ordered from
   independent/safe to broad: comments-purge → Core → Api → E2E → Ui → adapters →
   structure-moves (if any). Each batch = one commit-worth of coherent change.
3. **Per-item table** (this is what the user reads — explanations in human language):
   ```
   | # | Sev | File:Line | Rule | What is wrong (plain words) | What I will do / Why SKIP | Batch | Status |
   ```
   `Rule` is mandatory (Step 1 / Step 2b both promise it): `Rules/<file>.md` (+ section) for
   user-rule findings, `agent-check (<why>)` for the agent's own findings, the diagnostic id
   (`RCS1213`) plus clause for analyzer findings.
   Status vocabulary: `pending` → `in progress` → `done` / `skipped (reason)`.
   **Exactly ONE markdown table in the whole file** — header and totals are prose, batches are
   a list; a second table would break the row-count check in Verification.
4. **SKIP:** findings deliberately not fixed keep their row in the per-item table with
   `Status = skipped (reason)` and the concrete reason (accepted debt, churn worse than the
   smell, rule scope nuance) in the "What I will do / Why SKIP" column — surfaced to the user,
   never silently dropped.
5. Optional: structural/refactor-phase notes (moves need `Move-Item` → namespaces/usings →
   docs sync `FILE_STRUCTURE.md`, `AGENTS.md`, `Rules/*`, `backups/SETUP.md` in the same flow).
6. Rules found mid-audit that don't exist yet → write into `Rules/*.md` + mirror in `AGENTS.md`
   BEFORE they are treated as binding (workflow rule).

**Present the plan as a table in chat** (batch summary + counts + top findings in plain words),
link the file, ask the desired scope (all / major only / specific numbers) and remind that
fixing happens in a later, separate invocation (Stage 2). Then STOP — zero code edits.

---

## Stage 2 — Fix (separate invocation, on the user's signal)

Trigger: user says "чини по плану аудита", "fix audit findings", etc. Read the plan file —
statuses are the persistent state.

### Step 5: Apply fixes in gated batches (main agent)

1. For each batch (in plan order): apply only `pending` items marked for the approved scope.
2. **Gates after EVERY batch** — never skip:
   ```bash
   dotnet build --verbosity quiet
   dotnet format --verify-no-changes
   dotnet format analyzers --verify-no-changes
   dotnet test --verbosity minimal --filter Category=HealthCheck
   # plus suites the batch touched:
   #   Api/GitHub → --filter "Category=GitHub&Category!=GitHubUi&Category!=GitHubE2E"
   #   Ui         → --filter Category=GitHubUi
   #   E2E        → --filter Category=GitHubE2E
   ```
   Red gate → fix or revert the batch's last change; never proceed on red.
3. **Commit per batch ONLY through the `/commit` skill** (message approval, all-rules review,
   backups/education sync, `Scripts/normalize-eol.ps1`, push). Never `git commit` directly.
   EOL: `.cs/.ps1/.yml → CRLF`, `.md → LF`; `git add` must show zero "LF will be replaced" warnings.
4. Structural moves: one move per flow + docs sync in the same flow + gates, still `/commit`.
5. After each batch: update the plan file statuses (`done` / `skipped`) — the file is the
   cross-session source of truth.
6. One phase at a time; never start the next batch with a dirty tree or red gates.
7. If a rule discovered mid-fix needs writing → `Rules/*.md` + `AGENTS.md` mirror BEFORE the commit.

Optional final step (only if the user asks): push branch → PR → wait for CI gate via a
**background watcher subagent** (never a blocking sleep-poll in the main thread) → merge when green.

### Step 6: Report & close

```
# Audit Fixes Complete

| Batch | Fixed | Skipped (reason) |
|-------|-------|------------------|
| Comments | N | ... |
| ... | | |

**Gates:** build clean · format pass · analyzers pass · HealthCheck X/X · touched suites: <numbers>
**Commits:** <batch hashes>
**Plan file:** deleted (all batches closed) / open items remain: <statuses>
```

Delete the plan file when every item is `done`/`skipped`; keep it (with statuses) while anything
is open. Also delete any completed structural-refactor plan files from `.mimocode/plans/` when
their done-criteria are met.

---

## Rules (HARD)

- Audit ALL .cs files, not a sample; line references must be exact (`file:line`)
- **Both check layers always run**: the user's `Rules/*.md` (read in full, findings cite the
  rule) PLUS the agent's own checks (correctness/concurrency/security judgment beyond the
  written rules, findings cite `agent-check (why)`) — never one layer without the other
- Stage 1 NEVER fixes — not even on a casual "давай сразу" — the deliverable is the plan-table
  only; fixing is always a separate Stage-2 invocation on an explicit user signal
- No fixes without the user's approved scope — an approved plan file counts as that approval
  for its listed items; later sessions re-confirm scope before mass-fixing
- Gates after every batch: `build` + `format --verify-no-changes` + `analyzers --verify-no-changes` + `HealthCheck` + touched suites
- Commit per batch ONLY through `/commit`; if a fix breaks the build — revert and report
- SKIP items need an explicit reason in the plan — no silent drops
- New rules → `Rules/*.md` + `AGENTS.md` mirror before committing them
- PR/CI waits → background watcher subagent, never a blocking loop
- Findings travel as files (`part-<Category>.md` ending in `DONE`), never as full tables in
  chat; a file without the `DONE` marker is unreadable for the roll-up
- The roll-up runs in a collector subagent that **polls the folder for the 13 `DONE` markers,
  never the sibling actors**; main spawns it together with the categories and then polls its
  `status` — main never blocks on the 13. **Main reconciles part↔plan row counts and
  spot-checks before presenting** — mismatch, missing plan file, a `partial:` reply or
  collector failure means main rolls up itself, and the collector copies rows verbatim (it is
  a messenger, not an authority, and has no `spawn`/`cancel` over anyone)
- Exclusions never touched: `documentation/Katas/`, `bin/`, `obj/`, `.mimocode/node_modules/`, generated
- Group related fixes per batch for efficient application; batch = one coherent commit

---

## Revision History

| Version | Date | Change | Author |
|---|---|---|---|
| 1.5 | 2026-12-21 | Category S gains **PII as an explicit leak class** (unredacted e-mails in logs/reports/`[Description]` — same severity as secrets; `RedactPii` is the sanctioned mechanism, raw e-mail in a log line is a finding) — M6 practice gap 2026-12-21 | MiMo |
| 1.4 | 2026-12-20 | Process defects found on the 2026-12-19 run: category **E split into E1** (tests/assertions) **+ E2** (UI/localization) → 13 categories; collector deadline 12 min → **45 min** ("the waiting cost is the collector's, main stays free"); Verification rewritten to tolerate a part file without a separator row and adds two new checks — every `File:Line` resolves to a real file, every table row carries the header's column count (catches an unescaped `|`); copy rule now permits `\|` escaping as *formatting*; one-file-per-category contract + collector reports stray files; Step 1 gains a **coverage precondition** (suites green, else the plan header says `coverage: limited`); stale `explore` labels corrected to `general` | MiMo |
| 1.3 | 2026-12-19 | Collector owns the wait (agreed design): it polls `%TEMP%\gredja-audit\` in one bash loop until all 12 files end with exactly `DONE`, or replies `partial: <K> of 12, missing: <letters>`; main spawns it together with the categories and only polls its `status` — main never blocks on the 12, a stuck category is `status`→`send`→`cancel`ed by main after the collector names it. Category subagents corrected `explore` → `general` (explore cannot write); `DONE.` with punctuation explicitly rejected | MiMo |
| 1.2 | 2026-12-19 | Collector roll-up: Step 4 delegates reading the `part-*.md` files and writing the plan file to ONE `general` subagent (rows copied verbatim, one table per file, reply = one line); main reconciles part↔plan row counts + spot-checks, falls back to rolling up itself on mismatch/timeout — main context keeps ~10–25k tokens of tables out of the roll-up. Smoke test (12 synthetic parts, 2 runs) also surfaced a pre-existing gap: the plan table had no `Rule` column although Step 1/Step 2b promise it — column added | MiMo |
| 1.1 | 2026-12-16 | File-based fan-in: each category subagent writes `part-<Category>.md` with a trailing `DONE` marker and replies one line; Step 4 roll-up reads files (tail-1 check) — main context no longer absorbs 12 full tables, findings survive compaction | MiMo |
| 1.0 | 2026-11-08 | S7: fixed broken Execution map table (duplicate separator row). S8: description contrasts /audit vs /review (two-stage plan file vs quick report). Revision History added | MiMo |
