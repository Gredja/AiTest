# Rules: Git

## Remote

- Repo: https://github.com/Gredja/AiTest.git
- Branch: `main`

## Branches

- **Hard rule (user, 2026-11-02): before making ANY change to the codebase, check which branch
  you are on (`git branch --show-current`). All edits go to `features/...` branches; `main`
  receives changes only via merge — never edit files while on `main`.**
- `main` — stable branch, do not touch directly
- `main` is protected (2026-10-16): PR required (0 approvals) + required check `gate` with
  strict up-to-date, no force pushes/deletions; `enforce_admins` is off — the admin can bypass
  in a real emergency
- All changes go into `features/...` branches
- Format: `features/<topic>`
- **After every merge (user rule, 2026-11-04): delete the merged branch — remote AND local
  (`git branch -d`, never `-D`) — and fast-forward local `main` (`git switch main && git pull --ff-only`).
  No confirmation or reminder needed; never leave a merged branch behind as a "manual action".**

## Commits

- **Always commit through the `/commit` skill** — hand-rolled `git add`/`git commit` is
  forbidden (hard rule, 2026-10-16): the skill enforces the format + HealthCheck +
  affected-suite gates (run the suites the diff can break — mapping in the skill, 2026-12-21),
  the all-rules review, the backups/FILE_STRUCTURE sync and `Scripts/normalize-eol.ps1`
- Only on user request
- English language
- Format: **action + object** (e.g. "Add git rules", "Fix product tests")
- Ask the user for the commit message (propose one based on style)

## Pull Requests

PRs from `features/...` into `main` — only after review and approval.

## CI (GitHub Actions)

- `.github/workflows/pr-checks.yml` — required PR gate on `main`: `format` runs on every PR;
  live `HealthCheck` only for same-repo branches (fork PRs get an explicit stub — secrets are
  unavailable to forks, and a missing required check would pend forever and block merges)
- `.github/workflows/nightly-tests.yml` — informational API + E2E + MoodleDemo suite
  (`--filter "Category!=GitHubUi"`): cron `17 3 * * *` UTC (off the hour — GitHub delays/drops
  top-of-hour schedules) + `workflow_dispatch`; Playwright Chromium is installed via
  `Scripts/install-playwright.ps1 -WithDeps` after Build (MoodleDemo UI needs the browser; GitHub
  UI stays excluded); two-pass via `Scripts/test-parallel-rerun.ps1` (`shell: pwsh` on
  `ubuntu-latest` + setup-dotnet; no container): pass 1 in 8 fixture workers, failed tests
  rerun sequentially (1 worker); only persistent failures fail the run (flaky races self-heal,
  drift stays red); a pass-2 exit without Failed trx results is reported as an
  infrastructure/filter error, never as recovered; clean clone gets CI `testsettings.json` with
  `Headless: true` generated from the example before build; cron auto-disables after 60 days of
  repo inactivity (public repos)
- **GitHub UI excluded (2026-10-15, user decision):** GitHub device verification (email OTP)
  fires on the `gredjapl` web login from CI runner IPs, so the in-run `LoginSignInTests`
  storageState refresh can never complete — nightly runs `Category!=GitHubUi`, GitHub UI stays
  local-only (alternatives storageState-secret / OTP automation rejected); MoodleDemo UI is
  included and needs the Playwright install step
- Nightly red is a drift/flake report for the owner — it never blocks merges; the live suite is
  NEVER a required check (rate-limit exhaustion and external-API instability are the documented
  Top-3 risks — `documentation/GitHubTestingStructure.md`)
- **Workflow YAML gotcha:** GitHub's parser rejects a `: ` (colon-space) inside an unquoted
  `run:` scalar — the workflow silently falls back to the filename as its name and
  `workflow_dispatch` returns 422 "does not have 'workflow_dispatch' trigger". Any command
  containing `: ` (curl headers, sed patterns) must use the block scalar `run: |`
- Repo secrets — Actions rejects the `GITHUB_` prefix in secret names, so the names are
  `TEST_PAT`, `UI_EMAIL`, `UI_PASSWORD`, `UI_PAT`, `SLACK_BOT_TOKEN`; the workflows map
  only `TEST_PAT` → `GITHUB_PAT` and `SLACK_BOT_TOKEN` → `SLACK_BOT_TOKEN` in their `env:`
  blocks (`UI_*` secrets exist for manual/UI use — no workflow consumes them) — values live
  only in GitHub settings, never in the repo (locally the MCP server gets
  its token from the Infisical load at spawn; the MCP default channel is the tracked
  `Scripts/mcp-slack/config.json`)
- Run notifications: every workflow ends with a `Slack notification` step (`if: always()`,
  `Scripts/slack-notify-run.ps1`) that posts the run verdict — **nightly → `#githubnightly-full-run`,
  PR checks → `#commit-pr`** (channel literals in each workflow's `env:`, not secrets; the bot's
  MCP messages — commits/merges — go to `#commit-pr` via `config.json` defaultChannel; nothing
  posts to `#general`) — nightly includes
  the per-category stats parsed from `TestRunReport-*.md`; without secrets (fork PRs) the step
  warns and exits 0, and a failed post never fails the run
- Artifacts: test report + allure 7 days (GitHub UI traces are not uploaded — that suite is
  local-only)

## Secrets

- Tokens stored in environment variables only (process memory on dev machines, loaded from Infisical with `Scripts/sync-secrets.ps1` — nothing persisted locally; repo secrets in CI) — the repo holds no `.env`
- Never commit `.env`, `.credentials`, or any token
- Never put tokens in commit messages

## Repository hygiene

- The repo root holds ONLY project artifacts (configs, `AGENTS.md`, `README.md`, solution).
  Tool outputs, caches, logs, and foreign projects MUST NOT live in the root.
- `documentation/Katas/` is training material — never modify, move, refactor or include it
  in audits; read-only reference (2026-10-16)
- Generated tool output goes to a gitignored folder or `%TEMP%` — never hand-placed in the tree.
- When introducing a tool that writes files, add its ignore entries in the SAME commit.
- After scripted/bulk edits run `git add -A` and verify ZERO line-ending warnings —
  respect `.gitattributes` (.cs/.csproj → CRLF, .md → LF).
