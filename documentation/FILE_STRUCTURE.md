# File Structure — Gredja

> Auto-maintained. Update after any structural change.

## Root

```
Gredja/
├── README.md                     # project overview (rendered by GitHub as the homepage)
├── AGENTS.md
├── Gredja.slnx
├── Directory.Build.props          # VSTestLogger/temp workspace + Roslynator.Analyzers (all projects)
├── .runsettings                  # VS Test Explorer: parallel sources → one report per run (CLI ignores it)
├── allureConfig.json
├── testsettings.json               # not tracked — local overrides (falls back to the example)
├── testsettings.example.json       # tracked template — build/tests work from a clean clone
├── global.json                     # pinned SDK (11.0.100, rollForward: latestFeature)
├── .editorconfig                   # IDE0005/0007/0161 + curated Roslynator (RCS*) set — dotnet format enforces Rules/code.md
├── .gitattributes                # line ending normalization
├── .gitignore
├── .graphifyignore
├── .infisical.yaml                # Infisical project link (project id — non-secret; consumed by Scripts/sync-secrets.ps1)
├── .config/
│   └── dotnet-tools.json          # local dotnet tool manifest — dotnet-stryker pinned (mutation sensitivity checks, Rules/test-practices.md)
├── .github/
│   └── workflows/              # CI: pr-checks.yml (required PR-gate) + nightly-tests.yml (cron, main only)
├── .auth/                       # not tracked — Playwright storageState
├── .playwright-cli/             # not tracked — local CLI cache
├── allure-report/                # not tracked — local HTML report output (allure-report.ps1)
├── allure-results/              # not tracked
├── research/                    # not tracked — deep-research workspaces (gitignored); one-off, archived
├── output/                      # not tracked — created on demand for one-off generator/CLI dumps (safe to clean)
├── TestResults/                 # not tracked — TestRunReport-*.md + CommitReport-*.json + ui-artifacts/ + coverage outputs (age-cleaned by ArtifactRetention; raw logs in %TEMP%\GredjaTestRun)
├── .mimocode/
│   ├── .gitignore
│   ├── mimocode.jsonc
│   ├── hooks/                    # not tracked
│   │   └── safety-commit.ts       # not tracked
│   ├── node_modules/             # not tracked
│   ├── package.json              # not tracked
│   ├── package-lock.json         # not tracked
│   ├── reviews/                  # not tracked
│   ├── plans/                    # not tracked
│   ├── scripts/
│   │   └── gh-pr-create.ps1
│   └── skills/
│       ├── api-checklist/SKILL.md # coverage checklist for one endpoint (table + gaps; no test code)
│       ├── api-test-gen/SKILL.md
│       ├── api-test-gen/references/  # plan-gate, report-contract, test-template, history (anti-dilution split)
│       ├── coverage/SKILL.md
│       ├── e2e-test-gen/SKILL.md
│       ├── audit/SKILL.md
│       ├── commit/SKILL.md
│       ├── gredja-rules/SKILL.md
│       ├── review/SKILL.md
│       ├── review-commit/SKILL.md
│       ├── review-pr/SKILL.md
│       ├── test/SKILL.md
│       ├── test-report/SKILL.md
│       ├── ui-test-gen/SKILL.md
│       ├── merge/SKILL.md
│       ├── nightly-check/SKILL.md
│       └── update-docs/SKILL.md
├── Scripts/
│   ├── allure-report.ps1
│   ├── install-playwright.ps1    # playwright install chromium (+ deps)
│   ├── moodledemo-discover-langs.ps1  # regenerate moodledemo expected-langs.json from the live language switcher
│   ├── mcp-slack/
│   │   └── config.json            # tracked non-secret Slack config: defaultChannel (MCP) + watchChannel/servePort/pollSeconds/botUser (slack-inbox); server code = Tools/ServeSlack.cs, Tools/SlackApi.cs, Tools/SlackInbox.cs
│   ├── normalize-eol.ps1         # worktree LF→CRLF per .gitattributes — run before `git add -A`
│   ├── read-github-pat.ps1       # the single token-read + never-print contract (used by skills)
│   ├── slack-notify-run.ps1      # GitHub Actions → Slack run report (summary + per-category stats from TestRunReport)
│   ├── sync-secrets.ps1          # pull project secrets from Infisical → current process env only (no setx/registry/files); output = key names only, never values
│   ├── with-secrets.ps1          # self-loading wrapper: runs sync-secrets when a required key is absent, then runs the given command — every terminal invocation is a fresh process, so secret-touching commands go through it
│   ├── start-slack-inbox.ps1     # idempotent: sync-secrets → mimo serve (servePort) → auto-mode slack-inbox; wired to the logon task "Gredja Slack Inbox"
│   ├── spawn-serve-slack.ps1     # MCP spawn target: fresh %TEMP% build dir (running instance locks its outputs) → dotnet Tools.dll serve-slack; stdout = protocol only
│   ├── coverage.runsettings      # coverlet IncludeTestAssembly — only for test-coverage.ps1 (not auto-applied)
│   ├── test-coverage.ps1
│   ├── test-parallel-rerun.ps1   # two-pass: 8 workers → failed tests rerun in 1 (used by /test and nightly)
│   ├── Tools/                      # C# tool console project (dotnet run --project Scripts/Tools — no extra runtimes)
│   │   ├── Tools.csproj             # + Microsoft.Playwright (already a solution dependency)
│   │   ├── Program.cs              # verb dispatch (validate-skill, locator-dump, serve-slack, slack-inbox)
│   │   ├── SkillValidator.cs       # skill folder linter — skill structure gate in /commit (frontmatter/naming/links)
│   │   ├── LocatorDump.cs          # locator-dump browser/CDP driver (navigation, clicks, output) — the locator-extraction tool, hard rule
│   │   ├── LocatorDumpAxReader.cs  # accessibility-tree read/format (role, name, static text) called by the driver
│   │   ├── LocatorDumpException.cs # failure type for locator-dump CLI errors
│   │   ├── LocatorDumpOptions.cs   # locator-dump CLI: flags, defaults, usage text
│   │   ├── ServeSlack.cs           # local Slack MCP server over stdio (post_message, list_channels, get_channel_history; SLACK_BOT_TOKEN from the environment)
│   │   ├── SlackApi.cs             # shared Slack Web API wire constants (BaseUrl, AuthorizationScheme, JsonMediaType) for ServeSlack/SlackInbox
│   │   └── SlackInbox.cs           # long-running poller: watched channel → human messages injected into a live session (mimo serve POST /session/{id}/message; sessionID arg optional — auto-resolves the newest main session via GET /session; auto-acks delivery in the channel when autoAck=true)
│   └── validate-skill-report.ps1 # machine-validates a gen-skill JSON report (keys, counter sum, gate↔commit-message link) — contract rule in api/e2e/ui-test-gen
├── education/
│   └── TESTING_PLAYBOOK.md       # portable project-agnostic testing playbook (EN) — methodology deltas folded at every commit
└── backups/
    ├── SETUP.md
    ├── SETUP-CHECKLIST.md          # fast-track: 10-step onboarding checklist (RU, links to SETUP.md)
    └── mimocode-project.jsonc
```

## Core/

```
Core/
├── Core.csproj
├── Attributes/
│   ├── PositiveIdAttribute.cs
│   ├── RequiredFieldAttribute.cs
│   └── ValueRangeAttribute.cs
├── Config/
│   ├── GitHubEndpoints.cs
│   ├── GitHubErrors.cs            # documented error message constants (verified vs live API)
│   ├── GitHubHeaders.cs            # X-RateLimit-* header names (shared Api/E2E)
│   ├── GitHubUiEndpoints.cs        # browser routes for Ui.TestRepo (UI page-objects)
│   ├── JsonPlaceholderEndpoints.cs
│   ├── MoodledemoEndpoints.cs
│   ├── WikimediaEndpoints.cs        # test instances API: actions, module params, data rows
│   ├── WikimediaUiEndpoints.cs      # browser routes for test.wikipedia/test.wikidata
│   └── TestConfig.cs
├── Generators/
│   ├── DataGenerator.cs            # RandomString/RandomIntExclusive + RandomTitle/RandomBody prefixes
│   ├── GitHub/                     # request-model factories — the only place *ModelRequest is constructed
│   │   ├── CollaboratorGenerator.cs
│   │   ├── CommentGenerator.cs
│   │   ├── GitObjectGenerator.cs   # blob/tree/commit scratch-pipeline shapes
│   │   ├── GitRefGenerator.cs
│   │   ├── IssueGenerator.cs       # create/patch/close/reopen/with-state commands
│   │   ├── PullRequestGenerator.cs
│   │   └── ReleaseGenerator.cs
│   └── JsonPlaceholder/
│       ├── PostGenerator.cs
│       └── TodoGenerator.cs
├── Helpers/
│   ├── Assertions/
│   │   └── AssertHelper.cs        # ShouldHaveValidContract, ShouldHaveValidFields, etc.
│   ├── Data/
│   │   └── TestDataConstants.cs    # shared test-data lengths/values — one meaning, one declaration
│   ├── GitHub/
│   │   ├── GitHubCleanupHelper.cs # shared cleanup core (Api/E2E delegation + Ui composition)
│   │   ├── GitHubParamHelper.cs
│   │   └── GitHubTestBase.cs          # API/E2E test base — shared with E2E → Core/Helpers/<Service>/ (Rules/code.md → File Layout)
│   ├── Http/
│   │   ├── GitHubRequestHelper.cs
│   │   ├── JsonPlaceholderRequestHelper.cs
│   │   ├── WikidataRequestHelper.cs # ctor: UseWikidata() client selection
│   │   ├── WikimediaRequestHelper.cs # shared PostForm + 429 backoff (5→15→30→60s) + 2s test pacing
│   │   ├── WikipediaRequestHelper.cs # ctor: UseWikipedia() client selection
│   │   └── RequestHelper.cs
│   ├── Params/
│   │   ├── ParamHelper.cs         # shared IdParam + UrlSegment/Query primitives for param helpers
│   │   ├── ParamType.cs           # transport kind of a param
│   │   └── RequestDictionaryModel.cs # raw Dictionary<string, object> wire payload
│   └── Waiting/
│       ├── WaitDiagnosticsHelper.cs # shared wait-failure message tail (elapsed/attempts/status)
│       ├── WaitHelper.cs          # generic async WaitUntilAsync polling
│       └── WaitResult.cs          # IsSuccess/Elapsed/Attempts/LastValue
├── Logging/
│   ├── ActionLogHandler.cs        # DelegatingHandler: logs every HTTP request/response
│   ├── ActionLogger.cs            # Serilog bootstrap → %TEMP%\GredjaTestRun\actions-*.log
│   ├── ActionLogParser.cs         # picks failed-test actions for the report
│   ├── LogText.cs                 # shared "Warning: " prefix for informational log lines
│   ├── OutcomeMarker.cs           # shared "-" unknown fixture/category sentinel
│   ├── SharedFile.cs              # read-with-ShareWrite helpers
│   ├── TestNameEnricher.cs        # adds NUnit test name to every log line
│   ├── TestOutcome.cs             # own test result (name/status/duration/error)
│   ├── TestOutcomeAttribute.cs    # assembly-level ITestAction → test-results-*.log
│   ├── TestOutcomeReader.cs       # reads test-results-*.log of the current run
│   ├── TestOutcomeFields.cs       # shared JSON property names of the outcome log line
│   ├── TestOutcomeWriter.cs       # appends one JSON line per finished test
│   ├── TestStatusNames.cs         # shared wire status strings (passed/skipped/failed)
│   ├── TestRunWorkspace.cs        # temp workspace %TEMP%\GredjaTestRun (raw logs)
├── Reporting/
│   ├── TestRunReportGenerator.cs  # writes TestResults/TestRunReport-*.md (teardown)
│   ├── ArtifactRetention.cs       # 7-day age cleanup: allure-results, TestResults, .mimocode/reviews, %TEMP%\gredja-audit
│   ├── TestSourceCategoryReader.cs # fixture/category parsed from test sources
│   └── TestRunRow.cs
├── Models/
│   ├── Generic/
│   │   ├── ErrorMessageModelResponse.cs
│   │   ├── IdModel.cs
│   │   ├── JsonFields.cs
│   │   ├── PageSummaryModel.cs
│   │   ├── ShaModel.cs
│   │   └── UserOwnedModel.cs
│   ├── JsonPlaceholder/
│   │   ├── Requests/
│   │   │   ├── PostModelRequest.cs
│   │   │   └── TodoModelRequest.cs
│   │   ├── Responses/
│   │   │   ├── AlbumModelResponse.cs
│   │   │   ├── CommentModelResponse.cs
│   │   │   ├── PhotoModelResponse.cs
│   │   │   ├── PostModelResponse.cs
│   │   │   ├── TodoModelResponse.cs
│   │   │   └── UserModelResponse.cs
│   │   ├── Address.cs
│   │   ├── Company.cs
│   │   ├── Geo.cs
│   │   └── JsonFields.cs
│   ├── GitHub/
│   │   ├── Requests/
│   │   │   ├── CreateCollaboratorModelRequest.cs
│   │   │   ├── CreateCommentModelRequest.cs
│   │   │   ├── CreateGitBlobModelRequest.cs
│   │   │   ├── CreateGitCommitModelRequest.cs
│   │   │   ├── CreateGitRefModelRequest.cs
│   │   │   ├── CreateGitTreeModelRequest.cs
│   │   │   ├── CreateIssueModelRequest.cs
│   │   │   ├── CreatePullRequestModelRequest.cs
│   │   │   ├── CreateReleaseModelRequest.cs
│   │   │   ├── UpdateIssueModelRequest.cs
│   │   │   ├── UpdatePullRequestModelRequest.cs
│   │   │   └── UpdateStateTitleModelRequest.cs   # shared base PATCH State+Title
│   │   ├── Responses/
│   │   │   ├── BranchModelResponse.cs
│   │   │   ├── CollaboratorModelResponse.cs
│   │   │   ├── CommentModelResponse.cs
│   │   │   ├── CommitModelResponse.cs
│   │   │   ├── ContributorModelResponse.cs
│   │   │   ├── GitCommitModelResponse.cs
│   │   │   ├── GitRefModelResponse.cs
│   │   │   ├── GitShaModelResponse.cs
│   │   │   ├── InvitationModelResponse.cs
│   │   │   ├── IssueModelResponse.cs
│   │   │   ├── PermissionModelResponse.cs
│   │   │   ├── PullRequestCommitModelResponse.cs
│   │   │   ├── PullRequestFileModelResponse.cs
│   │   │   ├── PullRequestMergeModelResponse.cs
│   │   │   ├── PullRequestModelResponse.cs
│   │   │   ├── RateLimitModelResponse.cs
│   │   │   ├── ReleaseModelResponse.cs
│   │   │   ├── RepositoryModelResponse.cs
│   │   │   ├── SearchModelResponse.cs
│   │   │   ├── TagModelResponse.cs
│   │   │   ├── TopicsModelResponse.cs
│   │   │   └── UserModelResponse.cs
│   │   ├── BranchCommit.cs
│   │   ├── CollaboratorPermissions.cs
│   │   ├── CommitAuthor.cs
│   │   ├── CommitInfo.cs
│   │   ├── GitCommitTree.cs
│   │   ├── GitRefObject.cs
│   │   ├── GitTreeEntry.cs
│   │   ├── IssuePullRequest.cs
│   │   ├── JsonFields.cs
│   │   ├── Label.cs
│   │   ├── PullRequestBranch.cs
│   │   ├── RateLimitResources.cs
│   │   └── RateLimitSection.cs
│   ├── Wikimedia/
│   │   ├── Responses/               # 23 *ModelResponse envelopes (siteinfo, revisions, search, entities, opensearch, …)
│   │   ├── OpensearchResponseConverter.cs # root-array [term,titles,descs,urls] → class converter
│   │   ├── JsonFields.cs            # every MediaWiki/Wikibase wire name + API param name
│   │   └── nested/supporting models # WikiPage, ApiError, WikiEntity, SiteinfoQuery, … (48 files, no suffix)

```

## Api/

```
Api/
├── Api.csproj
├── AllureGlobalSetup.cs
├── AssemblyInfo.cs               # [assembly: Parallelizable(Fixtures)] — parallelism knob lives in .runsettings
├── CoreHelpers/
│   └── Tests/                     # offline unit tests (no live API, Category=Core)
│       ├── AssertHelperErrorTests.cs
│       ├── AssertHelperFieldsTests.cs
│       ├── AssertHelperMatchTests.cs
│       ├── AssertHelperShaBudgetTests.cs
│       ├── GitHubCleanupHelperTests.cs
│       ├── GitHubParamHelperTests.cs
│       ├── GitHubTestBaseTests.cs
│       ├── RequestHelperTests.cs
│       └── WaitHelperTests.cs
├── JsonPlaceholder/
│   ├── Helpers/
│   │   ├── Data/
│   │   │   └── JsonPlaceholderTestData.cs
│   │   ├── JsonPlaceholderCleanupHelper.cs # warning-only post/todo delete (CleanupPostAsync/CleanupTodoAsync)
│   │   └── JsonPlaceholderParamHelper.cs
│   └── Tests/
│       ├── Albums/
│       │   ├── GetAllAlbumsTests.cs
│       │   ├── GetAlbumByIdTests.cs
│       │   └── GetAlbumsByUserTests.cs
│       ├── Comments/
│       │   ├── GetAllCommentsTests.cs
│       │   ├── GetCommentByIdTests.cs
│       │   └── GetCommentsByPostTests.cs
│       ├── Photos/
│       │   ├── GetAllPhotosTests.cs
│       │   ├── GetPhotoByIdTests.cs
│       │   └── GetPhotosByAlbumTests.cs
│       ├── Posts/
│       │   ├── CreatePostTests.cs
│       │   ├── DeletePostTests.cs
│       │   ├── GetAllPostsTests.cs
│       │   ├── GetPostByIdTests.cs
│       │   └── UpdatePostTests.cs
│       ├── Todos/
│       │   ├── GetAllTodosTests.cs
│       │   ├── GetTodoByIdTests.cs
│       │   └── GetTodosByUserIdTests.cs
│       └── Users/
│           ├── GetAllUsersTests.cs
│           ├── GetUserByIdTests.cs
│           ├── GetUserPostsTests.cs
│           ├── GetUserTodosTests.cs
│           └── GetUserAlbumsTests.cs
├── GitHub/
│   └── Tests/
│       ├── Support/
│       │   ├── GitBlobTestBase.cs      # narrow family base: random blob content + git blob sha oracle
│       │   └── ReleaseTestBase.cs      # narrow family base: release fixture create + cleanup registry
│       ├── Auth/
│       │   ├── AuthNegativeTests.cs
│       │   └── GetAuthenticatedUserTests.cs
│       ├── AuthRepos/
│       │   └── GetAuthenticatedUserReposTests.cs
│       ├── Branches/
│       │   ├── GetBranchByNameTests.cs
│       │   └── GetBranchesTests.cs
│       ├── Collaborators/
│       │   ├── CreateInvitationTests.cs
│       │   ├── DeleteInvitationTests.cs
│       │   ├── GetCollaboratorPermissionTests.cs
│       │   ├── GetCollaboratorsTests.cs
│       │   └── GetInvitationsTests.cs
│       ├── Commits/
│       │   └── GetCommitsTests.cs
│       ├── Contributors/
│       │   └── GetContributorsTests.cs
│       ├── GitCommits/
│       │   ├── CreateGitBlobTests.cs
│       │   ├── CreateGitCommitTests.cs
│       │   ├── CreateGitTreeTests.cs
│       │   └── GetGitCommitTests.cs
│       ├── GitRefs/
│       │   ├── CreateRefTests.cs
│       │   ├── DeleteRefTests.cs
│       │   └── GetGitRefByNameTests.cs
│       ├── IssueComments/
│       │   ├── CreateCommentTests.cs
│       │   ├── DeleteCommentTests.cs
│       │   └── GetIssueCommentsTests.cs
│       ├── Issues/
│       │   ├── CreateIssueNegativeTests.cs
│       │   ├── CreateIssueTests.cs
│       │   ├── CreateIssueVisibilityTests.cs
│       │   ├── GetIssueByIdTests.cs
│       │   ├── GetIssuesTests.cs
│       │   └── UpdateIssueTests.cs
│       ├── Languages/
│       │   └── GetLanguagesTests.cs
│       ├── PublicRepos/
│       │   └── GetPublicReposTests.cs
│       ├── PullRequests/
│       │   ├── CreatePullRequestTests.cs
│       │   ├── GetPullRequestByIdTests.cs
│       │   ├── GetPullRequestCommitsTests.cs
│       │   ├── GetPullRequestFilesTests.cs
│       │   ├── GetPullRequestsTests.cs
│       │   ├── MergePullRequestTests.cs
│       │   └── UpdatePullRequestTests.cs
│       ├── RateLimit/
│       │   └── GetRateLimitTests.cs
│       ├── Releases/
│       │   ├── DeleteReleaseTests.cs
│       │   ├── GetReleaseByIdTests.cs
│       │   ├── GetReleaseDetailTests.cs
│       │   └── GetReleasesTests.cs
│       ├── Repos/
│       │   ├── GetRepositoryTests.cs
│       │   └── GetReposTests.cs
│       ├── Search/
│       │   ├── SearchIssuesTests.cs
│       │   ├── SearchRepositoriesTests.cs
│       │   └── SearchUsersTests.cs
│       ├── Tags/
│       │   └── GetTagsTests.cs
│       ├── Topics/
│       │   └── GetTopicsTests.cs
│       ├── UserRepos/
│       │   └── GetUserReposTests.cs
│       └── Users/
│           ├── GetUserTests.cs
│           └── GetUsersTests.cs
├── Wikimedia/
│   ├── Helpers/
│   │   ├── Data/
│   │   │   └── WikimediaTestData.cs # shared constants + data rows (titles, entities, search terms)
│   │   └── WikimediaParamHelper.cs  # all request builders (actions, modules, params)
│   └── Tests/
│       ├── Wikidata/                # 7 fixtures: siteinfo, entity, search, searchentities, claims, statistics, write-negatives
│       └── Wikipedia/               # 24 fixtures: siteinfo, revisions, search, userinfo, edit-negatives, pageinfo, allpages,
│                                    # statistics, parse, users, opensearch, recentchanges, categorymembers, links, langlinks,
│                                    # random, prefixsearch, allimages, usercontribs, extracts, logevents, generator,
│                                    # param-validation, expansion-smoke
└── TestReportSetup.cs            # [assembly: TestOutcome] + NUnit teardown → TestRunReport-*.md; duplicated per test assembly (SetUpFixture)
```

## AllureAdapter/

```
AllureAdapter/
├── AllureAdapter.csproj
├── AllureNUnitAttribute.cs       # NUnit ITestAction decoration (an attribute is not a helper)
└── Helpers/                      # flat infra layout by design (constants/models in one folder)
    ├── AllureConstants.cs
    ├── AllureHelper.cs
    ├── AllureJsonWriterHelper.cs
    ├── AllureSkippedTestWriterHelper.cs
    ├── AllureTestResultBuilderHelper.cs
    ├── ContainerInfo.cs
    └── TestResultParams.cs
```

## E2E/

```
E2E/
├── E2E.csproj
├── AllureGlobalSetup.cs
├── AssemblyInfo.cs               # [assembly: Parallelizable(Fixtures)] — parallelism knob lives in .runsettings
├── GitHub/
│   └── Tests/
│       ├── Support/
│       │   └── GitHubE2ETestBase.cs
│       ├── CollaboratorPermissionTests.cs
│       ├── CommentChainTests.cs
│       ├── FailedWriteTests.cs
│       ├── GitRefLifecycleTests.cs
│       ├── IssueLifecycleTests.cs
│       ├── IssueStateMachineTests.cs
│       ├── IssuesTests.cs
│       ├── PullRequestFlowTests.cs
│       ├── RateLimitDrainTests.cs
│       └── RepositoryHealthTests.cs
└── TestReportSetup.cs            # [assembly: TestOutcome] + NUnit teardown → TestRunReport-*.md; duplicated per test assembly (SetUpFixture)
```

## Ui/

```
Ui/
├── Ui.csproj                     # Microsoft.Playwright + NUnit, refs Core + AllureAdapter
├── AllureGlobalSetup.cs          # [SetUpFixture] → AllureSkippedTestWriterHelper (mirrors Api/E2E)
├── AssemblyInfo.cs               # [assembly: Parallelizable(None)] — sequential (shared storageState)
├── TestReportSetup.cs            # [assembly: TestOutcome] + NUnit teardown → TestRunReport-*.md
├── Helpers/                      # project-level helpers shared by both site trees (Helper suffix rule)
│   ├── ArtifactNamingHelper.cs
│   ├── GitHubStateLabels.cs        # visible "Open"/"Closed" UI labels (constants holder)
│   ├── GitHubUiLabels.cs           # github-site UI label constants (constants holder)
│   ├── HtmlLocaleReaderHelper.cs
│   ├── MoodledemoHttpHelper.cs
│   ├── PageLocaleReaderHelper.cs
│   ├── PageUrlHelper.cs
│   ├── RetryHelper.cs
│   ├── SiteNavigationHelper.cs
│   ├── TabCountParserHelper.cs
│   ├── TextPatternsHelper.cs
│   ├── TitleScriptAssertHelper.cs
│   ├── UiSandboxCleanupHelper.cs   # UI sandbox (gredjapl/ui-sandbox) via GITHUB_UI_PAT
│   └── UiTimeout.cs               # shared timeout constant (constants holder — not a helper)
├── github/                       # all GitHub UI tests (site-scoped; future sites — sibling folders)
│   ├── Pages/                      # pages + forms — single home of locators
│   │   ├── Common/                   # cross-area: LoginPage.cs, HeaderPage.cs, ProfilePage.cs, AccountSettingsPage.cs
│   │   └── GitHubStream/
│   │       ├── Issues/               # IssueCreatePage.cs, IssueDetailPage.cs, CommentForm.cs, IssuesPage.cs
│   │       ├── Pulls/                # PullDetailPage.cs, PullCreatePage.cs, PullsPage.cs
│   │       └── Repository/           # RepositoryPageBase.cs (shared readme element), RepositoryPage.cs, BranchesPage.cs, CodePage.cs, NotFoundPage.cs
│   └── Tests/
│       ├── Support/                  # test infrastructure: GitHubUiTestBase.cs, BrowserPlaywright.cs
│       └── GitHubStream/
│           ├── Issues/               # IssuesUiTests.cs, IssueUiTests.cs
│           ├── Login/                # LoginSignInTests.cs, AuthStateUiTests.cs, LogoutSignOutTests.cs, AnonAccessUiTests.cs
│           ├── Pulls/                # PullsUiTests.cs, PullFlowUiTests.cs
│           └── Repository/           # RepositoryUiTests.cs, BranchesUiTests.cs
├── Moodledemo/                   # Moodle demo multilingual site (site-scoped sibling of github/)
    ├── Pages/                      # HomePage.cs, LoginPage.cs (language-agnostic locators, L-LOC-1)
    ├── Fixtures/
    │   └── expected-langs.json      # code → { lang, dir, title } + loginLabels + navLabels + calendarPageCodes + titleScripts — the only source of localized strings
    └── Tests/
        ├── Support/                # fixture infrastructure + test data: MoodledemoTestBase.cs, MoodledemoBrowser.cs, MoodledemoFixtures.cs, ScenarioCodes.cs, LocaleExpectation.cs, LoginLabelExpectation.cs, NavLabelExpectation.cs
        ├── L1SmokeTests.cs          # HTTP-first locale contract + title-script check (data-driven, no browser)
        ├── LanguageSwitcherUiTests.cs   # language menu: list, switch, en vs en_us
        ├── LanguagePersistenceUiTests.cs # session language survives navigation / resets after login
        ├── LoginLocalizationUiTests.cs  # localized login labels from fixture
        ├── RtlLayoutUiTests.cs      # RTL locales: html dir + computed body direction + title
        ├── RtlStyleUiTests.cs       # RTL computed styles: body + nav direction mirror html dir
        ├── NavFooterLocalizationUiTests.cs # top-nav labels from fixture + guest footer login link
        ├── CalendarRegionUiTests.cs # calendar month page locale + no horizontal overflow
        ├── FormRetentionUiTests.cs  # ?lang= reload resets form (expected) + form stays usable
        ├── AccountUiTests.cs        # L3: 5 demo accounts login → dashboard → logout → guest
        └── LoginFormUiTests.cs      # Playwright: login form via stable selectors
```

## Rules/

```
Rules/
├── assertions.md
├── categories.md
├── code.md
├── code-principles.md
├── code-style.md
├── comments.md
├── config.md
├── git.md
├── localization-testing.md
├── models.md
├── test-practices.md
├── ui-testing.md
└── workflow.md
├── Wikimedia/                      # test.wikipedia + test.wikidata anonymous UI smoke
│   ├── Pages/
│   │   ├── WikipediaMainPage.cs    # locators bottom-of-file, dated live-dump proof (2026-12-31)
│   │   └── WikidataMainPage.cs
│   └── Tests/
│       ├── Support/
│       │   ├── WikimediaBrowser.cs # page-object wrapper
│       │   └── WikimediaTestBase.cs # anonymous context, trace + failure artifacts (wikimedia-artifacts)
│       ├── WikipediaMainPageUiTests.cs
│       └── WikidataMainPageUiTests.cs
```

## Documentation/

```
documentation/
├── AuditReport.md                # Full audit report 2026-10-09 (historical snapshot — most findings since fixed)
├── BugReportTemplate.md
├── Bugs/
│   └── JsonPlaceholder/
│       ├── JP-001-create-post-accepts-empty-body.md
│       ├── JP-002-delete-post-does-not-actually-delete.md
│       ├── JP-003-delete-post-returns-200-for-non-existent-id.md
│       ├── JP-004-patch-post-does-not-merge-with-existing-data.md
│       ├── JP-005-put-post-accepts-missing-required-fields.md
│       └── JP-006-patch-post-returns-200-for-any-id.md
├── FILE_STRUCTURE.md
├── GeneralPlan.md                # Permanent user backlog (never deleted)
├── GitHubObservableBehaviour.md
├── GitHubTestingStructure.md
├── GitHubUiObservableBehaviour.md
├── JsonPlaceholderObservableBehaviour.md
├── JsonPlaceholderTestPlan.md
├── MoodleObservableBehaviour.md
├── WikimediaObservableBehaviour.md  # test.wikipedia + test.wikidata OB (§1–26 API + UI-1..UI-5)
├── ObservableBehaviourTemplate.md
├── Katas/
│   ├── 00-test-plan.md
│   ├── 01-test-cases.md
│   ├── 02-test-data.json
│   ├── 02-data-method.md
│   ├── model-selection-note.md
│   ├── prompt-or-skill-template-api-test-gen.md
│   ├── metrics.md                    # AI usage tracking (Gap 1)
│   └── maturity-gap-analysis.md
├── README.md
├── SkillEval/                    # eval sets for generation skills (fixed inputs + must/must-not checklists; run required when a *test-gen skill changes)
│   ├── README.md                 # methodology: format, score, run procedure (incl. blind-run ban, research budget), the commit-gate rule
│   ├── api-test-gen.md           # 4 cases (control read-only; required fields/422; boundary absent-from-OB; mock-API JsonPlaceholder)
│   ├── e2e-test-gen.md           # 1 case (write chain create→verify→cleanup)
│   └── ui-test-gen.md            # 1 case (page with locators: navigation + check)
└── token-budget.md
```
