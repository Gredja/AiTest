---
name: test
description: Use when the user says "test", "/test", or wants to run all tests. Runs ALL tests (no category filter, no Allure report). Fast check.
---

# Test Agent for Gredja

Run **all tests** (every category, every service) without Allure report.

## Step 1: Confirm with user (main agent)

Run `./Scripts/with-secrets.ps1 dotnet test --verbosity minimal --filter Category=HealthCheck` as a quick pre-check (the wrapper self-loads Infisical secrets — every new shell process starts with an empty environment). Show:
- Current branch
- Quick pass/fail summary
- Report file: the newest `TestResults/TestRunReport-*.md` (written automatically after every run; path is not printed to console)

Ask for confirmation to proceed.

## Step 2: Spawn subagent (main agent)

Once user confirmed, spawn a `general` subagent with this prompt:

```
You are a test subagent for Gredja. Execute the following steps precisely. Do NOT ask the user anything.

Working dir: {working_dir}

## Steps

1. Safety gate:
   - Run `dotnet format --verify-no-changes`. If fails: run `dotnet format`, then re-verify.

2. Run all tests (two-pass: pass 1 in 8 workers, failed tests rerun sequentially in 1 worker):
   - Run `& ./Scripts/with-secrets.ps1 ./Scripts/test-parallel-rerun.ps1` (from a PowerShell session — the nightly workflow runs test-parallel-rerun.ps1 directly via `shell: pwsh` because CI already has the secrets in its environment; locally the with-secrets wrapper is required — a fresh process has no GITHUB_PAT)
   - Capture the verdict: exit 0 = green (either pass 1 green or all failures recovered on the
     sequential rerun — those are listed with `~` as flaky); exit 1 = persistent failures
     (listed with `x`)
   - Report files: every pass writes `TestResults/TestRunReport-*.md` — with failures the
     NEWEST file is the pass-2 verdict, pass 1 holds the full per-test table and traces

3. Report:
   - Branch name
   - Test results: passed / failed / skipped counts
   - Failed test details (name + error) if any
```

## Step 3: Deliver result (main agent)

Report the subagent's output to the user (including the newest `TestResults/TestRunReport-*.md` path), then run the `/coverage` skill for coverage data — coverage lives ONLY there (the subagent deliberately does not run `test-coverage.ps1`; running it in both places measured the same suite twice).

---

## Rules

- Never skip safety gate
- Every `dotnet test` / secret-touching command runs through `Scripts/with-secrets.ps1` —
  the terminal tool spawns a fresh process per invocation, so a load done earlier in the
  session is already gone (project secrets are memory-only by design, Rules/config.md)
- Show failed test details if any — split into persistent (`x`, exit 1) vs recovered flaky (`~`)
- No Allure report — use /test-report if Allure is needed
- Coverage only via the `/coverage` skill — never inside this skill's subagent
- Every `dotnet test` run automatically produces one report file in `TestResults/`
  (NUnit teardown generator + run-start marker) — no extra flags needed; a two-pass run
  therefore writes TWO files (pass 1 + pass 2)
- The report includes a `## Failed tests` section with full error, stack trace and the
  HTTP action trace of each failed test; raw run logs (actions, per-test results) live
  in `%TEMP%\GredjaTestRun` — `TestResults/` holds only report files

---

## Revision History

| Version | Date | Change | Author |
|---|---|---|---|
| 1.0 | 2026-11-08 | Dropped test-coverage.ps1 from the subagent prompt (coverage measured twice: subagent + /coverage skill) — coverage runs only via /coverage; Rules + Revision History (S4) | MiMo |
| 1.1 | 2026-12-14 | Secret-touching commands routed through `Scripts/with-secrets.ps1` (self-loading wrapper) — each terminal invocation is a fresh process, an earlier in-session load is gone | MiMo |
