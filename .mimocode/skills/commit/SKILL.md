---
name: commit
description: Use when the user says "commit", "/commit", or wants to commit changes. Creates a commit with safety checks (format + HealthCheck tests) and pushes. If HealthCheck tests fail, commit is blocked.
---

# Commit — Gredja

All steps executed directly by the main agent. No subagent.

## Step 1: Status check

Run `git status` and `git diff --stat`. Show:
- Current branch
- Changed files (staged + unstaged)
- Untracked files

If working tree is clean — report and stop.

**Branch guard (hard rule):** if `git branch --show-current` returns `main` — STOP, do not
commit. Changes go only to `features/<topic>` (Rules/git.md → Branches): report the
violation, propose `git switch -c features/<topic>` (uncommitted changes move with the
switch automatically), and wait for the user. The only commit that legitimately lands on
`main` locally is a merge commit created by the /merge skill — this skill never runs for it.

## Step 2: Gather commit message

If the user provided a commit message — use it.

Otherwise, analyze the staged changes and propose a message: **action + object** (e.g. "Add product API tests", "Fix model nullable properties").

Show proposed message and ask for approval.

## Step 3: Safety gate — format check

```
dotnet format --verify-no-changes
```

If fails: run `dotnet format`, then re-verify. If still fails — report and STOP.

## Step 4: Code review

Run `git diff` to see all unstaged changes.

Read the rule files **in full** — `Rules/*.md` is the single source of truth and this skill
deliberately does NOT restate their text (a restatement drifts the moment a rule file is
edited; same principle /review already follows). Read from files, never from memory or from
the AGENTS.md digest:

- **Always:** `code.md`, `code-style.md`, `code-principles.md`, `models.md`, `assertions.md`,
  `test-practices.md`, `comments.md`, `config.md`, `categories.md`, `git.md`, `workflow.md`
- **Only for Ui/localization changes** (`Ui/**`, moodledemo, Playwright pages/tests):
  additionally `ui-testing.md`, `localization-testing.md`

Review each changed file against the rules that apply to its subject — match by file kind
(models → `models.md` + `config.md`; tests → `assertions.md` + `test-practices.md` +
`categories.md`; everything → `code.md` + `comments.md`; every single file → `git.md` for
secrets/branch hygiene). If a rule's wording matters, open the Rules file instead of quoting
it from the current context.

If blocking issues found: report them and STOP. Do not commit.

If only suggestions/nits: report them but proceed.

## Step 5: Tests — HealthCheck + affected suites

```
./Scripts/with-secrets.ps1 dotnet test --verbosity minimal --filter Category=HealthCheck
```

The wrapper self-loads Infisical secrets when absent — each terminal invocation is a fresh
process, so a load done earlier in the session is already gone (project secrets are
memory-only by design, Rules/config.md).

If ANY tests fail: report the failures and STOP. Do not commit.

**Affected-suite run (additional gate, user 2026-12-21):** after HealthCheck passes, map the
diff to the test suites it could break and run exactly those through the same `with-secrets`
wrapper (category or FQN filter). Judgement is part of the review — the mapping below is an
orienter, not an exhaustive table:

- `Ui/Moodledemo/**` touched (tests, pages, fixtures, the helpers they consume) → `--filter Category=MoodleDemo`
- `Ui/github/**` touched → `--filter Category=GitHubUi` (local-only suite; needs `.auth/` state)
- Api/E2E test files touched → the touched fixtures at minimum (`--filter "FullyQualifiedName~{Fixture}"`); shared infrastructure (`Core/Helpers`, `Core/Config`, generators) → the service category or the fixtures that consume it, chosen by blast radius
- docs/skills/rules-only diff → skip this gate and say so in the report (no code under test)

A failure in an affected suite blocks the commit exactly like HealthCheck. Name the suites
you ran (or why none apply) in the Step 8 report.

## Step 6: Sync backups

Check if any of the following were changed in this commit:
- `.mimocode/mimocode.jsonc` → update `backups/mimocode-project.jsonc`
- `Rules/*.md` affecting test generation → update `backups/SETUP.md` (guidance sections)
- **ALWAYS check `backups/SETUP.md`** — update if any of these changed:
  - Skills (`*.mimocode/skills/`)
  - Rules (`Rules/*.md`)
  - Project structure (new directories, moved files)
  - Observable Behaviour documents
  - Config files (endpoints, env vars)
  - AGENTS.md or README.md
- Structural changes (new files, moved files, deleted files) → update `documentation/FILE_STRUCTURE.md`
- **ALWAYS check `education/TESTING_PLAYBOOK.md`** — the portable, project-agnostic testing methodology (carried to other projects/agents). If the change touched test rules, generation skills, gate scripts, category semantics, wait/cleanup policy, locator tooling, or OB/test templates — fold the delta into the playbook in the same commit, keeping it project-agnostic (project facts stay in project docs)
- **Fact verification for `backups/SETUP.md`**: when you edit (or add) a SETUP section, verify every factual claim in THAT section against the code — env var names (read `TestConfig.cs`, don't guess: `GITHUB_PAT`, not `GITHUB_TOKEN`), commands, file paths, URLs, tool flags. Syncing a line without checking what it asserts is not a sync — a wrong claim that "went through the sync" is worse than a stale one.
- **Eval gate for test-gen skills**: if the diff touches `.mimocode/skills/api-test-gen/`, `e2e-test-gen/`, or `ui-test-gen/` — the commit is BLOCKED until the report contains an eval run: a status table from `documentation/SkillEval/<skill>.md` (cases with pass/fail + date) and one line on what changed in behavior. No eval table → STOP, run the eval first (`documentation/SkillEval/README.md`), then commit.
- **Skill structure gate**: if the diff touches `.mimocode/skills/**` — run `dotnet run --project Scripts/Tools -- validate-skill <folder>` once per changed skill folder (vendored linter ported to C#; no extra runtimes needed). Exit code 1 (any ERROR) blocks the commit until the ERRORs are fixed; WARNINGs are review prompts and do not block. This gate is independent of the eval gate above — structure vs behaviour.

If nothing changed — skip. If something changed — update the corresponding backup file.

## Step 7: Stage, commit, push

```
powershell -File Scripts/normalize-eol.ps1   # LF worktree files → CRLF, silences git EOL warnings
git add -A
git diff --cached --stat
git commit -m "{message}"
```

`git add -A` must produce NO "LF will be replaced by CRLF" warnings — if it does, run the
normalizer and confirm `git status` stays empty of unintended changes (normalization is
worktree-only; it never alters committed blobs).

If branch is `main` — do NOT push. Report that push was skipped.
Otherwise: `git push -u origin HEAD`

**Slack notification (after a successful push):** call the `slack-local` MCP tool
`post_message` with text `✅ commit <sha>: <commit message>` — omit `channel` (the server
takes the default channel from `Scripts/mcp-slack/config.json`). If the tool is unavailable or the post fails, note it
in Step 8 — a failed notification never blocks the commit.

## Step 8: Report

Build the report as **structured JSON first** — it is the durable record (no nuance may be
lost in translation); the user-facing table is only a view of it.

1. Write the JSON to `TestResults/CommitReport-<yyyyMMdd-HHmmss>.json` (the folder is
   gitignored and already covered by the 7-day age cleanup in `ArtifactRetention`).
2. Print the same data to the user as a table in execution order, and name the JSON file
   path in the report.

JSON schema — all fields required; free text stays a string/array, never collapsed into an enum:

```json
{
  "timestamp": "2026-11-10T12:34:56Z",
  "branch": "features/<topic>",
  "message": "commit message",
  "format": "pass | fixed+pass | failed",
  "review": { "blocking": ["finding"], "nits": ["finding"] },
  "tests": { "name": "HealthCheck", "passed": 66, "failed": 0 },
  "backup_sync": { "status": "synced | skipped", "reason": "why" },
  "files_changed": 3,
  "commit": "<sha>",
  "push": "pushed | skipped: <reason>",
  "slack": "sent | failed: <reason>"
}
```

Table columns, in execution order: Branch | Commit message | Format | Review | Tests |
Backup sync | Files / Commit | Push | Slack.

---

## Rules

- Never skip safety gate (format check + HealthCheck tests)
- HealthCheck runs through `Scripts/with-secrets.ps1` — never call bare `dotnet test`, a fresh process has no `GITHUB_PAT`
- HealthCheck tests must pass — if any fail, STOP. Do not commit.
- Never skip code review
- Never commit without user approval (gathered in Step 1-2)
- Never commit on `main` — Step 1 branch guard stops and proposes `features/<topic>` (merges are the /merge skill's job, not this one's)
- Never push to `main` without explicit confirmation
- Commits: English only, format: action + object
- Never commit tokens or secrets (the repo holds no `.env`)
- Always sync backups/ before commit if relevant files changed
- Sync is change-driven AND fact-driven: touching a backups/SETUP.md line obliges you to verify that line's claim against the code
- Review against `Rules/*.md` files, never against a restated checklist — no rule text is copied into this skill (single source of truth)

---

## Revision History

| Version | Date | Change | Author |
|---|---|---|---|
| 1.0 | 2026-11-08 | Step 4: restated rule checklist replaced with full Rules/*.md reading (11 always + ui/localization for Ui changes; git.md/workflow.md/config.md/categories.md added — was 7 of 13); single-source-of-truth principle (S2) + Revision History added | MiMo |
| 1.1 | 2026-11-10 | Step 8: report reworked — structured JSON written to `TestResults/CommitReport-*.json` (durable record, full schema with free-text fields) + user-facing table as a view of it | MiMo |
| 1.2 | 2026-11-18 | Step 6: **skill structure gate** added — `python Scripts/validate-skill.py` (vendored) must PASS on every changed `.mimocode/skills/**` folder; independent of the test-gen eval gate | MiMo |
| 1.3 | 2026-11-23 | Step 6 structure gate command ported to C# — `dotnet run --project Scripts/Tools -- validate-skill` (python prerequisite dropped; output/exit-code contract unchanged, parity-verified) | MiMo |
| 1.4 | 2026-12-14 | Step 5 HealthCheck routed through `Scripts/with-secrets.ps1` (self-loading wrapper) — each terminal invocation is a fresh process, an earlier in-session load is gone | MiMo |
| 1.5 | 2026-12-21 | Step 5 gains the **affected-suite gate**: after HealthCheck, map the diff to the suites it can break and run them (category/FQN filter); docs-only diffs skip explicitly; suites named in the Step 8 report — user decision 2026-12-21 | MiMo |
