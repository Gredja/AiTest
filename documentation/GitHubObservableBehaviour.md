# Observable Behaviour — GitHub REST API v3

**Project:** Gredja (.NET 11.0)
**API Under Test:** GitHub REST API v3 (https://api.github.com)
**Date:** 2026-02-21
**Last verified:** 2026-12-03 (section probes carried through §29; inline probes in §21/§25 ran to this date)
**Scope:** GET (Phase 1) + POST/PATCH/DELETE (single-write tests in `Api/` + E2E scenario chains)
**Test Plan / scope:** [GitHubTestingStructure.md](GitHubTestingStructure.md) (phases, entry/exit criteria; plans in `.mimocode/plans/` are deleted after implementation)

---

## What AI does

When generating or reviewing GitHub API tests, the AI agent:

1. **Reads this document first** — before any code generation or review, loads the relevant endpoint section
2. **Uses Positive bullets as assertions** — each `- Object has: \`field\` (type)` becomes a `.Should().Be()` / `.Should().NotBeNull()` / `.Should().BeGreaterThan()` call
3. **Uses Negative bullets as test cases** — each negative bullet = one `[Category("Negative")]` test method
4. **Uses Validation Rules for model generation** — Response Field Constraints map directly to C# model properties with attributes (`[PositiveId]`, `[RequiredField]`, `[ValueRange]`)
5. **Uses Request Body table for POST/PATCH tests** — required fields → mandatory assertions, optional fields → conditional assertions
6. **Uses State transitions for E2E chains** — e.g. "state: open → closed" maps to PATCH test that verifies `state` changed
7. **Never invents fields** — only asserts fields listed in this document; if a field is missing from the response, reports it as a discrepancy
8. **Uses Seed methodology** — for each endpoint: 5 seeds → expand to table with `# | Case | Category | Priority | Source seed` → enforce 5+ active negatives → see `Rules/test-practices.md` → "Seed methodology"
9. **Uses Test Plan risks for coverage** — maps each Top-3 risk from `GitHubTestingStructure.md` to at least one test case; an uncovered risk is a coverage gap, reported in the review

---

## Test Categories

Full definitions and rules: `Rules/categories.md`. One service category on class, one check-type category on method.

| Category | Applies to | Example test name pattern |
|----------|-----------|---------------------------|
| `HealthCheck` | Status code checks only | `*_ReturnsOk`, `*_ReturnsCreated` |
| `ContractCheck` | Response/request schema matches expected models — response always, request only for POST/PATCH | `*_ReturnsExpectedFields`, `*_RequestMatchesModel` |
| `Smoke` | Basic functionality — not empty, correct count, content-type | `*_ReturnsNonEmptyList`, `*_ContentTypeIsJson` |
| `Regression` | Schema / field validation via attributes | `*_EachItemHasValidFields`, `*_HasValidFields` |
| `Negative` | Error handling — non-existent ID, bad input, missing auth | `*_NonExistentId_*`, `*_ZeroId_*` |
| `Performance` | Response time — GET list endpoints and write-visibility timing (`*_RecordVisibleWithinTimeLimit` / `*_AppearsWithinTimeLimit` on POST flows, per Rules/test-practices) | `*_ResponseTimeIsAcceptable`, `*_RecordVisibleWithinTimeLimit`, `*_AppearsWithinTimeLimit` |

---

## 1. GET /repos/{owner}/{repo}

- Response status is 200 OK
- Response body is a JSON object
- Object has: `name` (string, matches {repo}), `owner` (object with `login` matching {owner}), `html_url` (url), `default_branch` (string), `visibility` (string), `stargazers_count` (integer ≥ 0), `forks_count` (integer ≥ 0), `open_issues_count` (integer ≥ 0)
- Content-Type is application/json
- Response time < 5s

**Negative:**
- Non-existent repo → 404, body has `message` (string: "Not Found"), `documentation_url` (url)
- Non-existent owner → 404, body has `message` (string: "Not Found")
- Private repo without auth → 404 (not 403), body has `message` (string: "Not Found")
- Invalid token → 401, body has `message` (string: "Bad credentials") (probe 2026-11-02)
- No auth header → 200 OK for a public repo (auth layer does not gate public reads)
- Floor status: 5 active negatives (repo, owner, invalid-chars, spaces, invalid token) — **≥5 floor met**

---

## 1a. GET /repos (no such route)

- The bare collection route **does not exist** — probe 2026-10-08: `GET /repos` → 404, body has `message` (string: "Not Found")
- Functionality is covered by `GET /repositories` (§2) and `GET /user/repos` (§5)
- Covered by a documented no-route test so `GitHubEndpoints.Repos` carries a verifying test instead of dead code

**Negative:**
- `GET /repos` → 404, body has `message` (string: "Not Found") (verified 2026-10-09)
- Invalid token → still 404 (the route check precedes auth)
- Ceiling = 2 active negatives < 5 floor: a non-existent route can only 404 — no other failure mode exists (ceiling rule)

---

## 2. GET /repositories

- Response status is 200 OK
- Response body is a JSON array
- Array contains ≥ 1 public repository object
- Each object has: `name` (string), `owner` (object), `html_url` (url)
- Content-Type is application/json

**Pagination:**
- `?since=N` — returns repos created after ID N
- `?per_page=N` — array length ≤ N

**Negative:**
- `?since=999999999` → 200 OK with repositories whose `id` ≥ 1000000000 — filter semantics, NOT an empty array (the earlier "empty array" claim was wrong; public repos past id 1e9 exist — probe 2026-11-02)
- `?per_page=0` → 200 OK, returns default page (30 items)
- `?per_page=101` → 200 OK, capped at 100 items
- `?since=abc` → 422 UnprocessableEntity (covered by the fixture)
- Invalid token → 401 (covered by the fixture)
- Floor status: 5 active negatives — **≥5 floor met**

---

## 3. GET /users/{username}

- Response status is 200 OK
- Response body is a JSON object
- Object has: `login` (string, matches {username}), `id` (integer > 0), `avatar_url` (url), `html_url` (url), `type` (string), `public_repos` (integer ≥ 0), `followers` (integer ≥ 0), `following` (integer ≥ 0)
- Content-Type is application/json
- Response time < 5s

**Negative:**
- Non-existent user → 404, body has `message` (string: "Not Found"), `documentation_url` (url)
- Username with invalid characters (`!invalid!`) → 404 (probe 2026-11-02)
- Username with spaces (URL-encoded) → 404 (probe 2026-11-02)
- Invalid token → 401, body has `message` (string: "Bad credentials")
- No auth header → 200 OK (public endpoint)
- Ceiling = 4 active negatives < 5 floor: no query parameters exist and missing auth is not a failure (ceiling rule)

---

## 3a. GET /users

- Response status is 200 OK
- Response body is a JSON array (default page: 30 items)
- Each object has: `login` (string, non-empty, unique per list), `id` (integer > 0)
- Content-Type is application/json
- Response time < 5s

**Pagination (documented edges, verified 2026-10-08):**
- `?per_page=1` → exactly 1 item
- `?per_page=abc`, `?since=abc`, `?page=-1` → 200 OK, invalid query params silently ignored

**Negative:**
- Invalid token → 401, body has `message` (string: "Bad credentials")
- No auth header → 200 OK (public endpoint; probe 2026-11-02)
- Ceiling: no path segments and all invalid queries are ignored → invalid-token 401 is the only active failure mode (1 < 5 floor; documented per ceiling rule)

---

## 4. GET /users/{username}/repos

- Response status is 200 OK
- Response body is a JSON array
- Each object has: `name` (string), `owner` (object with `login` matching {username}), `html_url` (url)
- Content-Type is application/json

**Pagination:**
- `?per_page=N` — array length ≤ N
- `?page=N` — returns page N

**Negative:**
- Non-existent user → 404, body has `message` (string: "Not Found"), `documentation_url` (url)
- Username with invalid characters (`!invalid!`) → 404 (probe 2026-11-02)
- Username with spaces (URL-encoded) → 404 (probe 2026-11-02)
- `?per_page=0` → 200 OK, returns default page (30 items)
- Invalid token → 401, body has `message` (string: "Bad credentials")
- Floor status: 5 active negatives — **≥5 floor met**

---

## 5. GET /user/repos

- Response status is 200 OK (requires auth)
- Response body is a JSON array
- Array contains repositories the authenticated user has access to
- Each object has: `name` (string), `owner` (object), `html_url` (url)
- Content-Type is application/json

**Negative:**
- No auth header → 401, body has `message` (string: "Requires authentication"), `documentation_url` (url)
- Invalid token → 401, body has `message` (string: "Bad credentials"), `documentation_url` (url)
- Token with wrong scope → 403, body has `message` (string), `documentation_url` (url)
- Malformed `Authorization` header value → 401, body has `message` (string: "Bad credentials") (`AuthNegativeTests` Description 5.10)
- Ceiling: none needed — 5 active negatives for this endpoint (fixture 5.5/5.7 + `AuthNegativeTests` 5.8/5.9/5.10); the 403 wrong-scope mode still needs a second scopeless token that the suite does not hold, and path/query surfaces are absent (ceiling rule for those modes)

---

## 5a. GET /user

- Response status is 200 OK (requires auth) (probed 2026-10-16)
- Response body is a JSON object: `login` (string, matches the token account), `id` (integer > 0)
- Content-Type is application/json

**Negative (probed 2026-10-16):**
- No auth header → 401, body has `message` (string: "Requires authentication"), `documentation_url` (url)
- Invalid token → 401, body has `message` (string: "Bad credentials")
- Ceiling = 2 active negatives < 5 floor: both documented auth modes are covered; the endpoint has no path/query failure surface (ceiling rule)

---

## 6. GET /repos/{owner}/{repo}/issues

- Response status is 200 OK
- Response body is a JSON array
- Each object has: `id` (integer), `title` (string), `state` (string: "open" | "closed"), `user` (object with `login`, `id`), `created_at` (datetime), `updated_at` (datetime), `labels` (array), `comments` (integer ≥ 0)
- Content-Type is application/json
- Response time < 5s
- Gotcha (verified 2026-10-16): the list mixes issues and pull requests — PR items carry a
  `pull_request` (object with `url`) field, plain issues omit it

**Filtering:**
- `?state=open` — all items have `state` = "open"
- `?state=closed` — all items have `state` = "closed"
- `?per_page=N` — array length ≤ N

**Negative:**
- Non-existent repo → 404, body has `message` (string: "Not Found"), `documentation_url` (url)
- Non-existent owner → 404 (probe 2026-11-02)
- Invalid `?state=invalid` → 422 UnprocessableEntity
- `?since=abc` → 422 UnprocessableEntity
- Invalid token → 401, body has `message` (string: "Bad credentials") (probe 2026-11-02)
- No auth header → 200 OK (public repo)
- Floor status: 5 active negatives — **≥5 floor met**

---

## 7. GET /repos/{owner}/{repo}/issues/{issue_number}

- Response status is 200 OK
- Response body is a JSON object
- Object has: `id` (integer), `number` (integer, matches {number}), `title` (string), `state` (string: "open" | "closed"), `user` (object with `login`, `id`), `body` (string), `labels` (array), `comments` (integer ≥ 0), `created_at` (datetime), `updated_at` (datetime)
- Content-Type is application/json
- Response time < 5s

**Negative:**
- Non-existent issue number → 404, body has `message` (string: "Not Found"), `documentation_url` (url)
- Non-existent repo → 404, body has `message` (string: "Not Found")
- Issue number = 0 → 404, body has `message` (string: "Not Found")
- Negative issue number → 404, body has `message` (string: "Not Found")

---

## 8. GET /repos/{owner}/{repo}/issues/{issue_number}/comments

- Response status is 200 OK
- Response body is a JSON array
- Each object has: `id` (integer), `body` (string), `user` (object with `login`, `id`), `created_at` (datetime), `updated_at` (datetime)
- Items ordered by `created_at` ascending
- Content-Type is application/json

**Pagination:**
- `?per_page=N` — array length ≤ N
- `?page=N` — returns page N

**Negative:**
- Non-existent issue → 404, body has `message` (string: "Not Found"), `documentation_url` (url)
- Non-existent repo → 404, body has `message` (string: "Not Found")
- Issue with no comments → 200 OK, empty array `[]`

---

## 8a. GET /repos/{owner}/{repo}/issues/comments/{comment_id}

- Response status is 200 OK
- Response body is a JSON object
- Object has: `id` (integer, equals {comment_id}), `body` (string), `user` (object), `created_at` (datetime), `updated_at` (datetime)
- Content-Type is application/json

**Negative (verified 2026-10-08):**
- Comment id 0 → 404, body has `message` (string: "Not Found")
- Comment id -1 → 404
- Non-existent repo → 404
- Non-existent owner → 404
- Invalid token → 401, body has `message` (string: "Bad credentials")

---

## 9. GET /repos/{owner}/{repo}/pulls

- Response status is 200 OK
- Response body is a JSON array
- Each object has: `id` (integer), `number` (integer, PR number used in `/pulls/{pull_number}` paths), `title` (string), `state` (string: "open" | "closed"), `user` (object with `login`, `id`), `head` (object with `ref`, `sha`), `base` (object with `ref`, `sha`), `created_at` (datetime), `updated_at` (datetime), `merged_at` (datetime or null)
- Content-Type is application/json
- Response time < 5s

**Filtering:**
- `?state=open` — all items have `state` = "open"
- `?state=closed` — all items have `state` = "closed"
- `?per_page=N` — array length ≤ N

**Negative:**
- Non-existent repo → 404, body has `message` (string: "Not Found"), `documentation_url` (url)
- Non-existent owner (with a real repo name) → 404, body has `message` (string: "Not Found")
- Invalid token → 401, body has `message` (string: "Bad credentials")
- Invalid `?state=bogus` → **200 OK, value ignored — falls back to the default `open` filter** (probe 2026-11-02; unlike the issues list §6, the pulls list does NOT return 422). Active test asserts 200 + only-open items as a conformance sentinel
- No auth header → 200 OK (public repo — the auth layer does not gate this route; probe 2026-11-02)
- Repo with no PRs → 200 OK, empty array `[]`
- Ceiling = 4 active negatives < 5 floor: missing auth → 200 and `per_page`/`page` normalization → 200 leave no distinct failure mode to add (ceiling rule)

---

## 9a. GET /repos/{owner}/{repo}/pulls/{pull_number}/files

- Response status is 200 OK
- Response body is a JSON array
- Each object has: `sha` (string, 40 hex chars), `filename` (string, non-empty), `status` (string: "added" | "modified" | "removed" | "renamed" | "changed"), `additions` (integer ≥ 0), `deletions` (integer ≥ 0), `changes` (integer ≥ 0), `blob_url` (url), `raw_url` (url), `contents_url` (url), `patch` (string or null)
- No top-level `id` field — models must not inherit `IdModel<T>`
- Content-Type is application/json
- Response time < 5s

**Negative:**
- Non-existent PR → 404, body has `message` (string: "Not Found"), `documentation_url` (url)
- PR number 0 → 404, body has `message` (string: "Not Found")
- Negative PR number → 404, body has `message` (string: "Not Found")
- Non-existent repo → 404, body has `message` (string: "Not Found")
- Non-existent owner → 404, body has `message` (string: "Not Found")
- Invalid token → 401, body has `message` (string: "Bad credentials")

---

## 9b. GET /repos/{owner}/{repo}/pulls/{pull_number}/commits

- Response status is 200 OK
- Response body is a JSON array
- Each object has: `sha` (string, 40 hex chars, unique per list), `commit` (object with `message` non-empty string, `author` object with `name`/`email`/`date`), `html_url` (url starting with `https://github.com/`), `author` (object with `login` or null for unattributed commits), `committer` (object or null), `parents` (array)
- No top-level `id` field — models must not inherit `IdModel<T>`
- Content-Type is application/json
- Response time < 5s

**Negative:**
- Non-existent PR → 404, body has `message` (string: "Not Found"), `documentation_url` (url)
- PR number 0 → 404, body has `message` (string: "Not Found")
- Negative PR number → 404, body has `message` (string: "Not Found")
- Non-existent repo → 404, body has `message` (string: "Not Found")
- Non-existent owner → 404, body has `message` (string: "Not Found")
- Invalid token → 401, body has `message` (string: "Bad credentials")

---

## 9c. GET /repos/{owner}/{repo}/pulls/{pull_number}

- Response status is 200 OK
- Response body is a JSON object
- Object has: `id` (integer > 0), `number` (integer, equals {pull_number}), `title` (string, non-empty), `state` (string: "open" or "closed"), `user` (object), `created_at` (ISO 8601), `merged` (boolean, present), `merged_at` (datetime — present on a merged PR, `null` on an open one; probed 2026-10-16)
- Content-Type is application/json
- Response time < 5s

**Negative (verified 2026-10-08):**
- Non-existent PR → 404, body has `message` (string: "Not Found"), `documentation_url` (url)
- PR number 0 → 404
- Negative PR number (-1) → 404
- Non-existent repo → 404
- Non-existent owner → 404
- Invalid token → 401, body has `message` (string: "Bad credentials")

---

## 10. GET /repos/{owner}/{repo}/branches

- Response status is 200 OK
- Response body is a JSON array
- Array contains ≥ 1 branch (at least default branch)
- Each object has: `name` (string, non-empty), `commit` (object with `sha` string of 40 hex chars)
- Content-Type is application/json
- Response time < 5s

**Pagination:**
- `?per_page=N` — array length ≤ N

**Negative:**
- Non-existent repo → 404, body has `message` (string: "Not Found"), `documentation_url` (url)
- Non-existent owner → 404 (probe 2026-11-02)
- Invalid token → 401, body has `message` (string: "Bad credentials")
- No auth header → 200 OK (public repo)
- Ceiling = 4 active negatives < 5 floor: missing auth and query normalization (`per_page`) both return 200 — no fifth failure mode (ceiling rule)

---

## 11. GET /repos/{owner}/{repo}/branches/{branch}

- Response status is 200 OK
- Response body is a JSON object
- Object has: `name` (string, matches {branch}), `commit` (object with `sha` string of 40 hex chars)
- Content-Type is application/json
- Response time < 5s

**Edge:**
- Branch name containing slash (e.g. `features/GitHub-API-Integration`) → 200 OK, `name` equals the full branch name including slashes

**Negative:**
- Non-existent branch → 404, body has `message` (string: "Branch not found" — endpoint-specific, not "Not Found"), `documentation_url` (url)
- Branch name with spaces (URL-encoded, e.g. `branch%20with%20spaces`) → 404, same `message` (string: "Branch not found")
- Non-existent repo → 404, body has `message` (string: "Not Found")
- Non-existent owner → 404, body has `message` (string: "Not Found")
- Invalid token → 401, body has `message` (string: "Bad credentials")

---

## 12. GET /repos/{owner}/{repo}/contributors

- Response status is 200 OK
- Response body is a JSON array
- Each object has: `login` (string), `id` (integer > 0), `contributions` (integer > 0)
- Items sorted by `contributions` descending
- Excludes bots and empty accounts
- Content-Type is application/json

**Negative:**
- Non-existent repo → 404, body has `message` (string: "Not Found"), `documentation_url` (url)
- Repo with no contributors (empty) → 200 OK, empty array `[]`

---

## 13. GET /repos/{owner}/{repo}/languages

- Response status is 200 OK
- Response body is a JSON object
- Keys are language names (string), values are bytes of code (integer > 0)
- Non-empty repos have ≥ 1 language
- Content-Type is application/json

**Negative:**
- Non-existent repo → 404, body has `message` (string: "Not Found"), `documentation_url` (url)
- Empty repo (no code) → 200 OK, empty object `{}`

---

## 14. GET /repos/{owner}/{repo}/topics

- Response status is 200 OK
- Response body is a JSON object with `names` (array of lowercase alphanumeric strings, may contain hyphens)
- Requires `Accept: application/vnd.github.mercy-preview+json` header for topics
- Content-Type is application/json

**Negative:**
- Non-existent repo → 404, body has `message` (string: "Not Found"), `documentation_url` (url)
- Repo with no topics → 200 OK, `names` is empty array `[]`

---

## 15. GET /repos/{owner}/{repo}/tags

- Response status is 200 OK
- Response body is a JSON array
- Each object has: `name` (string, non-empty), `commit` (object with `sha` string of 40 hex chars)
- Content-Type is application/json

**Negative:**
- Non-existent repo → 404, body has `message` (string: "Not Found"), `documentation_url` (url)
- Repo with no tags → 200 OK, empty array `[]`

---

## 15a. GET /repos/{owner}/{repo}/commits

- Response status is 200 OK
- Response body is a JSON array
- Each object has: `sha` (string, 40 lowercase hex chars), `commit.message` (string, non-empty), `html_url` (url starting with `https://github.com/`)
- `sha` values are unique within the list
- Content-Type is application/json

**Edge:**
- `per_page=abc` → 200 OK, invalid query param silently ignored (documented GitHub behavior, verified 2026-10-08)

**Negative:**
- Non-existent repo → 404, body has `message` (string: "Not Found"), `documentation_url` (url)
- Non-existent owner → 404
- Invalid token → 401, `message`: "Bad credentials"

---

## 15b. GET /repos/{owner}/{repo}/releases

- Response status is 200 OK
- Response body is a JSON array
- Each object has: `id` (integer > 0), `tag_name` (string, non-empty), `draft`/`prerelease` (boolean), `created_at` (ISO 8601)
- Content-Type is application/json

**Edge:**
- Repo with no releases → 200 OK, empty array `[]` (sandbox `Gredja/AiTest` state, verified 2026-10-08)
- `per_page=abc` → 200 OK, invalid query param silently ignored

**Negative:**
- Non-existent repo → 404, body has `message` (string: "Not Found"), `documentation_url` (url)
- Non-existent owner → 404
- Invalid token → 401, `message`: "Bad credentials"

---

## 15c. GET /repos/{owner}/{repo}/releases/latest

- Returns the most recent non-draft, non-prerelease release → 200 OK, body is a §15b release
  object (probed 2026-10-16)
- Repo with no releases → 404 (sandbox baseline, probed 2026-10-16 — test fixtures create one
  published release for the read tests)

**Negative (probed 2026-10-16):**
- Non-existent repo → 404, body has `message` (string: "Not Found"), `documentation_url` (url)
- Non-existent owner → 404 (probe 2026-11-02)
- Invalid token → 401, body has `message` (string: "Bad credentials") (probe 2026-11-02)
- No auth header → 200 OK for a public repo when releases exist (ambiguous while the repo has zero releases: latest → 404 either way)
- Ceiling = 4 active negatives (fixture file covers §15c+§15d) < 5 floor: the fifth mode (repo-with-no-releases → 404) cannot be tested while the fixture itself creates a release (ceiling rule)

---

## 15d. GET /repos/{owner}/{repo}/releases/tags/{release_tag}

- Existing tag with a release → 200 OK, body `tag_name` equals the requested tag (probed 2026-10-16)

**Negative (probed 2026-10-16):**
- Non-existent tag → 404, body has `message` (string: "Not Found"), `documentation_url` (url)

---

## 15e. POST /repos/{owner}/{repo}/releases + DELETE /repos/{owner}/{repo}/releases/{release_id}

**Infrastructure** (test fixtures create one published release on a fresh tag, then delete the
release and the auto-created tag ref):
- POST body: `tag_name` (string; auto-creates the tag on the default branch when absent), `name`
  (string), `draft`/`prerelease` (boolean) → 201 Created, body is a release object (probed 2026-10-16)
- DELETE → 204 No Content; re-delete → 404 (probed 2026-10-16)
- The auto-created tag ref is removable via DELETE `/git/refs/tags/{tag}` → 204 (probed 2026-10-16)

**DELETE negative (probed 2026-11-04, covered by `DeleteReleaseTests`):**
- Non-existent `release_id` (static 0/-1 and 999999999 all) → 404, body has `message` (string: "Not Found")
- Non-existent repo → 404; non-existent owner → 404
- No auth header → 401, body has `message` (string: "Requires authentication")
- Invalid token → 401, body has `message` (string: "Bad credentials")
- 5 active negatives (floor met by the DELETE fixture)

**POST negative (probed 2026-11-04, no dedicated fixture yet — POST is exercised only by the read fixtures' `OneTimeSetUp`):**
- Missing `tag_name` → 422, body has `message` (string: `Invalid request.\n\n"tag_name" wasn't supplied.`)
- No auth → 401 "Requires authentication"; invalid token → 401 "Bad credentials"

---

## 15f. GET /repos/{owner}/{repo}/releases/{release_id}

- Existing release id → 200 OK, body is a §15b release object (probed 2026-11-04)
- Public read: no auth header → 200 OK (missing auth is NOT a failure here; probed 2026-11-04)
- Content-Type is application/json

**Negative (probed 2026-11-04, covered by `GetReleaseByIdTests`):**
- Non-existent `release_id` → 404, body has `message` (string: "Not Found"), `documentation_url` (url)
- Non-numeric `release_id` (e.g. `notanumber`) → 404 (path segment never reaches id lookup)
- Non-existent repo → 404; non-existent owner → 404
- Invalid token → 401, body has `message` (string: "Bad credentials")
- No auth + non-existent id → 404 (resource check precedes auth on this public read; probe 2026-11-04)
- 5 active negatives (floor met; missing-auth modes are covered by the 200 public read above)

---

## 16. GET /rate_limit

- Response status is 200 OK
- Response body is a JSON object with `resources` and `rate` sections
- `resources.core` has: `limit` (integer), `remaining` (integer ≥ 0), `reset` (unix timestamp), `used` (integer)
- `resources.search` has same fields
- `rate.limit` is 5000 (auth) or 60 (no auth)
- `rate.reset` is a unix timestamp in the future
- Response headers include: `X-RateLimit-Remaining`, `X-RateLimit-Reset`, `X-RateLimit-Limit`
- Counting responses' `X-RateLimit-Remaining` headers decrement by 1 per call (probe 2026-10-09: 4294 → 4289 over 6 calls) — this is the reliable real-time signal (verified 2026-10-09)
- **Body may lag headers**: the `/rate_limit` body has been observed stale while headers showed the live counter (probe 2026-10-09: body `used=1` vs header `used=714` in the same minutes) — drain tests must read remaining/reset from `X-RateLimit-*` headers of counting responses, not from the body (verified 2026-10-09)
- Calls to this endpoint itself do not count against the quota (per GitHub docs)
- Content-Type is application/json

**Negative:**
- Invalid token → 401, body has `message` (string: "Bad credentials") — auth layer, not endpoint logic (probe 2026-11-02)
- No auth header → 200 OK with `rate.limit` = 60 (unauthenticated quota) — missing auth is NOT a failure here (probe 2026-11-02)
- The endpoint itself always returns 200 OK when credentials are absent or valid — no endpoint-level failure modes; **ceiling = 1 active negative** (1 < 5 floor; documented per ceiling rule)
- When `remaining` = 0, next requests (not this one) return 403

---

# WRITE OPERATIONS (Api single-write tests + E2E scenario chains)

All write operations target the sandbox repo `Gredja/AiTest`. Require `Authorization: Bearer <token>` with `repo` scope.

---

## 17. POST /repos/{owner}/{repo}/issues

- Request body: `title` (string, required), `body` (string, optional), `labels` (array of strings, optional)
- Response status is 201 Created
- Response body is a JSON object
- Object has: `id` (integer > 0), `number` (integer > 0), `title` (string, matches request), `state` (string: "open"), `user` (object), `created_at` (datetime)
- Content-Type is application/json

**Cleanup note:**
- Issue deletion via REST is NOT available — `DELETE /repos/{owner}/{repo}/issues/{n}` → 404 (endpoint absent from current REST API docs). E2E cleanup must **close** the issue instead: `PATCH /repos/{owner}/{repo}/issues/{n}` with `state=closed`

**Negative:**
- No auth → 401, body has `message` (string: "Requires authentication")
- Missing `title` → 422 Unprocessable Entity, body has `message` (string: `Invalid request.\n\n"title" wasn't supplied.` — the message names the offending field), `documentation_url` (url), `status` (string: "422"); no `errors` array in this format
- `labels: null` (JSON null instead of array/absent) → 422 Unprocessable Entity, body has `message` (string: `Invalid request.\n\nFor 'properties/labels', nil is not an array.`) — optional fields must be omitted, not sent as null
- Invalid token → 401, body has `message` (string: "Bad credentials")
- Non-existent repo → 404, body has `message` (string: "Not Found")
- Floor status: POST /issues ≥5 floor met by `CreateIssueNegativeTests` (7 active) — `CreateIssueVisibilityTests` is a Performance-only fixture for the same endpoint by design (per-endpoint floor, not per-file)

---

## 18. POST /repos/{owner}/{repo}/issues/{issue_number}/comments

- Request body: `body` (string, required)
- Response status is 201 Created
- Response body is a JSON object
- Object has: `id` (integer > 0), `body` (string, matches request), `user` (object), `created_at` (datetime)
- Content-Type is application/json

**Negative:**
- No auth → 401
- Missing `body` → 422 Unprocessable Entity
- Non-existent issue → 404
- Non-existent repo → 404

---

## 19. PATCH /repos/{owner}/{repo}/issues/{issue_number}

- Request body: any subset of `title` (string), `body` (string), `state` (string: "open" | "closed"), `labels` (array of strings)
- Response status is 200 OK
- Response body is a JSON object with updated fields
- Object has: `id`, `number`, `title`, `state`, `body`, `labels`, `updated_at`
- Content-Type is application/json

**State transitions:**
- `state: "open"` → `state: "closed"` closes the issue
- `state: "closed"` → `state: "open"` reopens the issue
- Unrecognized `state` value (e.g. `"bogus"`) → 200 OK, value silently ignored, state unchanged (verified 2026-10-08; earlier doc claims of 400/422 came from a broken probe)

**Negative:**
- No auth → 401
- Non-existent issue → 404
- `null` instead of an optional field (`title`, `labels`, `state`) → 422 Unprocessable Entity — optional fields must be omitted, not sent as null (verified 2026-10-08)
- Non-existent repo → 404

---

## 20. DELETE /repos/{owner}/{repo}/issues/comments/{comment_id}

- Response status is 204 No Content
- Response body is empty

**Negative:**
- No auth → 401
- Non-existent comment → 404
- Non-existent repo → 404

---

## 21. POST /repos/{owner}/{repo}/pulls

- Request body: `title` (string, required), `head` (string, required — branch name), `base` (string, required — target branch), `body` (string, optional), `issue` (integer, optional — linked issue number)
- Response status is 201 Created
- Response body is a JSON object
- Object has: `id` (integer > 0), `number` (integer > 0), `title` (string), `state` (string: "open"), `head` (object), `base` (object), `html_url` (url)
- Content-Type is application/json

**Negative:**
- No auth → 401
- Missing required fields → 422 Unprocessable Entity (per-field probes 2026-12-03: missing `title` / `head` / `base` → 422, empty body)
- `head` branch does not exist → 404 or 422
- `base` branch does not exist → 422
- `head` = `base` → 422 Unprocessable Entity
- PR already exists for same head/base → 422 with validation error
- `head` branch with no commits vs `base` (e.g. branch pointing at base sha) → 422, message `Validation Failed: No commits between <base> and <head>` (verified 2026-10-08)

---

## 22. PATCH /repos/{owner}/{repo}/pulls/{pull_number}

- Request body: any subset of `title` (string), `body` (string), `state` (string: "open" | "closed")
- Response status is 200 OK
- Response body is a JSON object with updated fields
- Content-Type is application/json

**Negative (verified 2026-10-08):**
- No auth → 401
- Invalid token → 401
- Non-existent PR → 404
- Non-existent repo → 404
- Ceiling: null `title` and unrecognized `state` → 200 (accepted/ignored) — no further failure modes; 4 < 5 floor documented per ceiling rule

---

## 23. PUT /repos/{owner}/{repo}/pulls/{pull_number}/merge

- Request body (optional): `commit_title` (string), `commit_message` (string), `merge_method` (string: "merge" | "squash" | "rebase", default "merge")
- Response status is 200 OK with `merged` (boolean: true)
- Response body has: `sha` (string — merge commit SHA), `merged` (boolean: true), `message` (string: "Pull Request successfully merged")

**Negative (verified 2026-10-08):**
- No auth → 401
- Invalid token → 401, message `Bad credentials`
- Non-existent PR → 404
- Non-existent repo → 404
- Already merged PR → 200 with `message` "Pull Request successfully merged" once the merge state has settled (probe ×3, 2026-10-09); an **immediate** second PUT may race the settling state and return **405** (observed 2026-10-09 — poll until settled instead of asserting instant idempotency)
- Ceiling: all other modes collapse to 200 — 4 < 5 floor documented per ceiling rule

---

## 24. DELETE /repos/{owner}/{repo}/issues/{issue_number}

- Response status is **404 Not Found** — the endpoint is absent from the current REST API (verified probe 2026-10-08: freshly created issue → 404 with `message` "Not Found")
- Earlier documentation claiming 204 was wrong; consistent with the §17 cleanup note (close issues via PATCH, never DELETE)

---

## 25. POST /repos/{owner}/{repo}/git/refs

- Request body: `ref` (string, required — e.g. "refs/heads/feature"), `sha` (string, required — commit SHA to branch from)
- Response status is 201 Created
- Response body is a JSON object with `ref` (string) and `object` (object with `sha`, `type`: "commit")
- Content-Type is application/json

**Negative:**
- No auth → 401
- Missing required fields → 422 (per-field probes 2026-12-03: missing `ref` / missing `sha` / empty body → 422)
- `sha` does not exist → 422 Unprocessable Entity
- `ref` already exists → 422 with validation error ("Reference already exists")

---

## 26. DELETE /repos/{owner}/{repo}/git/refs/{ref}

- Path: `ref` = branch name without `refs/heads/` prefix (e.g. `heads/feature`)
- Response status is 204 No Content
- Response body is empty

**Negative (verified 2026-10-08):**
- No auth → 401
- Non-existent ref → 422 Unprocessable Entity (earlier doc said 404 — probe returned 422)
- Non-existent repo → 404
- Attempt to delete default branch → 422 Unprocessable Entity (earlier doc said 403 — probe returned 422)

---

## 26a. GET /repos/{owner}/{repo}/git/ref/{ref}

- Response status is 200 OK for an existing ref; body is the §25/§26 ref shape: `ref` (string),
  `object.sha` (40 hex), `object.type` (string: "commit") (probed 2026-10-16)
- The `ref` path segment uses the short form without the `refs/` prefix (`heads/main`) (probed 2026-10-16)

**Negative (probed 2026-10-16):**
- Non-existent ref → 404, body has `message` (string: "Not Found"), `documentation_url` (url)
- Non-existent repo → 404, body has `message` (string: "Not Found")
- Non-existent owner → 404 (probe 2026-11-02)
- Invalid token → 401, body has `message` (string: "Bad credentials") (probe 2026-11-02)
- No auth header → 200 OK (public repo — probe 2026-11-02)
- Ceiling = 4 active negatives < 5 floor: missing auth returns 200, no query surface (ceiling rule)

---

## 26b. POST /repos/{owner}/{repo}/git/trees

- Infrastructure endpoint (the scratch pipeline builds trees from it): body `base_tree`
  (40-hex sha) + `tree` (array of `{path, mode, type, sha}`) → 201 Created, body has `sha`
  (40 hex) (probed 2026-10-16)
- Entry field values used by the pipeline: `mode` = "100644" (regular file), `type` = "blob"
  (file content entry), `sha` = the blob sha from §26c; `path` = file path in the repo tree

**Negative (probed 2026-10-16):**
- Non-existent `base_tree` sha → 422
- Entry `sha` that does not exist → 422
- Empty `tree` array → 422

---

## 26c. POST /repos/{owner}/{repo}/git/blobs

- Body `content` (string) → 201 Created, body has `sha` (40 hex) and `url` (probed 2026-10-16);
  `sha` = git blob hash `sha1("blob <byte_len>\0" + content)` (verified 2026-11-04)
- Used by the scratch-pipeline fixtures (`CreateScratchBlobAsync`); dedicated tests since
  2026-11-04 (`CreateGitBlobTests`) after the probe below found blob-specific failure modes
  (the 2026-10-22 audit deferred exactly this condition)

**Negative (probed 2026-11-04):**
- Missing `content` → 422, body has `message` (string: "Validation Failed"), `errors[0].field`
  = "content", `errors[0].code` = "missing_field"
- Non-string `content` → 422, body has `message` (string: "content must be a string")
- Non-existent repo → 404; non-existent owner → 404
- No auth header → 401, body has `message` (string: "Requires authentication")
- Invalid token → 401, body has `message` (string: "Bad credentials")
- 6 active negatives (floor met)

**Gotcha (probed 2026-11-04):** the optional `encoding` field is NOT validated — unsupported
values (`rot13`, invalid `base64`) still → 201 and the raw `content` string is stored
byte-for-byte (blob sha matches `sha1` of the raw string, not of any decoded form).

---

## 27. POST /repos/{owner}/{repo}/git/commits + GET /repos/{owner}/{repo}/git/commits/{commit_sha}

**Infrastructure endpoints** (used by §21–23 test fixtures to build a diverged head branch — a branch pointing at the base sha gets "No commits between" from §21; covered by dedicated negative tests since 2026-10-16).

- POST body: `message` (string), `tree` (tree sha), `parents` (array of commit shas) → 201 Created, body has `sha` (40 hex)
- GET returns the commit with `tree.sha` (needed as POST's `tree` argument)
- Invalid parent sha → 422
- Non-existent commit sha → 404, body has `message` (string: "Not Found"), `documentation_url` (url) (probed 2026-10-16)
- Non-existent repo → 404 (covered by the fixture)
- Non-existent owner → 404 (probe 2026-11-02)
- Invalid token → 401, body has `message` (string: "Bad credentials") (probe 2026-11-02)
- No auth header → resource check first (invalid sha → 404; probe 2026-11-02)
- Ceiling = 4 active negatives < 5 floor (GET §27 fixture): missing auth is not a 401 on this public read (ceiling rule)

---

## 28. GET /repos/{owner}/{repo}/collaborators

- Response status is 200 OK
- Response body is a JSON array
- Each object has: `login` (string), `id` (integer > 0), `type` (string: "User"), `permissions` (object: `admin`/`maintain`/`push`/`triage`/`pull` — booleans), `role_name` (string) (verified 2026-10-09)
- Sandbox owner entry: `role_name` = "admin", all five permission flags true (verified 2026-10-09)
- Pending (unaccepted) invitees are NOT listed — invitation acceptance is required first (verified 2026-10-09)
- Content-Type is application/json

**Negative:**
- Non-existent repo → 404, body has `message` (string: "Not Found")
- Non-existent owner → 404 (probe 2026-11-02)
- No auth header → 401, body has `message` (string: "Requires authentication") (probe 2026-11-02)
- Invalid token → 401, body has `message` (string: "Bad credentials") (probe 2026-11-02)
- Ceiling = 4 active negatives < 5 floor: the auth-required surface is fully covered, no query failure modes (ceiling rule)

---

## 28a. GET /repos/{owner}/{repo}/collaborators/{username}/permission

- Response status is 200 OK
- Response body is a JSON object: `permission` (string: "admin" | "write" | "read" | "none"), `role_name` (string), `user` (object) (verified 2026-10-09)
- Repo owner → `permission` = "admin", `role_name` = "admin" (verified 2026-10-09)
- Existing user who is not a collaborator on a PUBLIC repo → `permission` = "read" (public base access; verified 2026-10-09)
- User with a pending invitation → still `permission` = "read", `role_name` = "read" — invite grants nothing until accepted (verified 2026-10-09)
- Content-Type is application/json

**Negative:**
- Non-existent user → 404, body has `message` (string: `"{username} is not a user"` —
  endpoint-specific, NOT "Not Found"; re-verified 2026-10-16 — earlier OB claim of
  "Not Found" did not reproduce), `documentation_url` (url)
- Non-existent repo → 404
- Non-existent owner → 404 (probe 2026-11-02)
- Invalid token → 401, body has `message` (string: "Bad credentials") (probe 2026-11-02)
- No auth header → 401, body has `message` (string: "Requires authentication") (probe 2026-11-02)
- Floor status: 5 active negatives — **≥5 floor met**

---

## 28b. PUT /repos/{owner}/{repo}/collaborators/{username}

- Request body: `permission` (string, required — "pull" | "push" | "admin" | "maintain" | "triage")
- New invitation → Response status is **201 Created** (verified 2026-10-09)
- Response body is the invitation object: `id` (integer > 0), `invitee` (object with `login`), `inviter` (object with `login`), `permissions` (string — "write" for push, unlike the boolean object of the same name in §28), `created_at` (datetime), `url`, `html_url` (verified 2026-10-09)
- The invitee does not become a collaborator until the invitation is accepted; until then `GET /collaborators` is unchanged (verified 2026-10-09)
- Content-Type is application/json

**Negative (verified 2026-10-09):**
- `permission: "pull"` on a PUBLIC repo → 422, body `message`: "Validation Failed", `errors`: "Cannot assign {username} permission of read" (read is already everyone's base access on a public repo)
- Non-existent user → 404, body has `message` (string: "Not Found")
- Non-existent repo → 404 (probe 2026-11-02 — no invitation can be created for a missing repo)
- No auth → 401
- Invalid token → 401
- Floor status: 5 active negatives — **≥5 floor met**

---

## 28c. GET /repos/{owner}/{repo}/invitations

- Response status is 200 OK
- Response body is a JSON array of invitation objects (§28b shape) plus `expired` (boolean) (verified 2026-10-09)
- No pending invitations → 200 OK, empty array `[]` (verified 2026-10-09)
- Content-Type is application/json

**Negative:**
- Non-existent repo → 404
- Non-existent owner → 404 (probe 2026-11-02)
- No auth → 401, body has `message` (string: "Requires authentication") (probe 2026-11-02)
- Invalid token → 401, body has `message` (string: "Bad credentials") (probe 2026-11-02)
- Ceiling = 4 active negatives < 5 floor: auth-required route fully covered, no query failure modes (ceiling rule)

---

## 28d. DELETE /repos/{owner}/{repo}/invitations/{invitation_id}

- Response status is **204 No Content** — revokes the invitation (verified 2026-10-09)
- Revoked invitation disappears from `GET /invitations`; collaborators list stays unchanged (verified 2026-10-09)
- Idempotent for cleanup: re-revoke → 404 (tolerated by cleanup helpers)

**Negative (verified 2026-10-09):**
- Non-existent invitation id → 404, body has `message` (string: "Not Found"), `documentation_url` contains `/collaborators/invitations#delete-a-repository-invitation`
- No auth → 401
- Invalid token → 401
- Non-existent repo → 404 (covered by the fixture)
- Non-existent owner → 404 (probe 2026-11-02)
- Floor status: 5 active negatives — **≥5 floor met**

---

## 29. GET /search/repositories

- `?q=` required → 200 OK, body: `total_count` (integer), `incomplete_results` (boolean),
  `items` (array of repository objects) (probed 2026-10-16)

**Negative (probed 2026-10-16, extended 2026-11-02):**
- Missing `q` → 422, body has `message` (string: "Validation Failed"), `errors` (array:
  resource "Search", field "q", code "missing")
- Empty / whitespace-only `q` → 422, same `code: "missing"` payload
- Garbage qualifier (`q=repo:`) → 422, `message` (string: "Validation Failed"), `errors[0].message` (string: "The listed users and repositories cannot be searched either because the resources do not exist or you do not have permission to view them.") (probe 2026-11-27)
- `q` longer than 256 chars → 422, `message` (string: "Validation Failed"), `errors[0].message` (string: "The search is longer than 256 characters.") (probe 2026-11-27)
- Logical operators without terms (`q=AND`) → 422, `message` (string: "Validation Failed"), `errors[0].message` (string: "The search contains only logical operators (AND / OR / NOT) without any search terms. Logical operators only apply to text, not to qualifiers.") (probe 2026-11-27)
- Invalid token → 401, body has `message` (string: "Bad credentials")
- No auth header → 200 OK (public search, 60 req/h unauthenticated)
- Invalid `sort` / `per_page` → 200 OK, silently ignored
- Floor status: 5 active negatives (missing, garbage, oversized, operators-only, invalid token) — **≥5 floor met**

---

## 29a. GET /search/issues

- `?q=` required → 200 OK, body has `items` (array of issue objects) (probed 2026-10-16)

**Negative (probed 2026-11-02):**
- Missing / empty `q` → 422, `errors[0]`: resource "Search", field "q", code "missing"
- Garbage qualifier (`q=repo:`) → 422, `message` (string: "Validation Failed"), `errors[0].message` (string: "The listed users and repositories cannot be searched either because the resources do not exist or you do not have permission to view them.") (probe 2026-11-27)
- `q` longer than 256 chars → 422, `message` (string: "Validation Failed"), `errors[0].message` (string: "The search is longer than 256 characters.") (probe 2026-11-27)
- Logical operators without terms (`q=AND`) → 422, `message` (string: "Validation Failed"), `errors[0].message` (string: "The search contains only logical operators (AND / OR / NOT) without any search terms. Logical operators only apply to text, not to qualifiers.") (probe 2026-11-27)
- Invalid token → 401, body has `message` (string: "Bad credentials")
- No auth header → 200 OK (public search)
- Floor status: 5 active negatives — **≥5 floor met**

---

## 29b. GET /search/users

- `?q=` required → 200 OK, body has `items` (array of user objects) (probed 2026-10-16)

**Negative (probed 2026-11-02):**
- Missing / empty `q` → 422, `errors[0]`: resource "Search", field "q", code "missing"
- Garbage qualifier (`q=repo:`) → 422, `message` (string: "Validation Failed"), `errors[0].message` (string: "None of the search qualifiers apply to this search type.") (probe 2026-11-27)
- `q` longer than 256 chars → 422, `message` (string: "Validation Failed"), `errors[0].message` (string: "The search is longer than 256 characters.") (probe 2026-11-27)
- Logical operators without terms (`q=AND`) → 422, `message` (string: "Validation Failed"), `errors[0].message` (string: "The search contains only logical operators (AND / OR / NOT) without any search terms. Logical operators only apply to text, not to qualifiers.") (probe 2026-11-27)
- Invalid token → 401, body has `message` (string: "Bad credentials")
- No auth header → 200 OK (public search)
- Floor status: 5 active negatives — **≥5 floor met**

---

# READ OPERATIONS

---

## Response Time SLA

| Category | Endpoints | SLA | Rationale |
|---|---|---|---|
| Single resource | /repos/{owner}/{repo}, /users/{username}, /issues/{issue_number}, /branches/{branch} | < 1s | Simple lookup by ID, minimal processing |
| List resources | /repositories, /users/{username}/repos, /repos/{owner}/{repo}/branches | < 2s | Pagination overhead, multiple items |
| Filtered lists | /repos/{owner}/{repo}/issues, /pulls, /comments | < 2s | Query filtering + sorting |
| Metadata | /repos/{owner}/{repo}/languages, /topics, /tags, /contributors | < 2s | Aggregation over repo data |
| Auth-gated | /user/repos | < 2s | Token validation + filtered results |
| Rate limit | /rate_limit | < 500ms | Pure internal counter, no I/O |
| Write operations | POST /issues, /comments, /pulls, /git/refs | < 2s | Creates resource, returns new object |
| Write operations | PATCH /issues/{n}, /pulls/{n} | < 1s | Updates single resource |
| Write operations | PUT /pulls/{n}/merge | < 5s | Merge may trigger CI, depends on conflicts |
| Write operations | DELETE /comments/{id}, /git/refs/{ref} | < 1s | Removes resource, returns 204 (DELETE /issues/{n} is absent — 404, §24) |

**Test thresholds:** Performance tests use < 5s as a generous safety net. CI flakiness threshold is < 3s. Actual p95 is typically < 1s for all endpoints.

---

## Validation Rules

### Path Segments

| Parameter | Valid | Invalid | API behavior |
|---|---|---|---|
| `{owner}` | Existing GitHub username/org (case-insensitive) | Non-existent → 404 | GitHub normalizes case: `/repos/octocat/Hello-World` = `/repos/Octocat/hello-world` |
| `{repo}` | Existing repo name under owner | Non-existent → 404 | Repo names are case-insensitive |
| `{username}` | Existing GitHub user | Non-existent → 404 | Usernames are case-insensitive |
| `{number}` | Positive integer (1, 2, 3...) | 0 → 404, negative → 404, non-numeric → 404 | Issue/PR numbers are sequential, start at 1 |
| `{branch}` | Existing branch name | Non-existent → 404 | Branch names can contain `/` (e.g. `feature/foo`) |

### Query Parameters

| Parameter | Valid | Invalid | API behavior |
|---|---|---|---|
| `state` | `"open"`, `"closed"`, `"all"` (where supported) | Issues list: any other string → 422 UnprocessableEntity (§6); pulls list: invalid value is **ignored → default `open`** (§9) — both probes 2026-11-02 | Endpoint-dependent: issues reject invalid values, pulls ignore them |
| `per_page` | Integer 1–100 | 0 → treated as default (30), >100 → capped at 100, negative → treated as default | GitHub silently normalizes |
| `page` | Positive integer (1, 2, 3...) | 0 → treated as page 1, negative → treated as page 1 | No 400 for invalid values |
| `since` | Positive integer (repo ID) | Non-numeric (e.g. `abc`) → 422; very large → 200 with whatever repos have greater ids (may be non-empty — probe 2026-11-02) | Filters repos created after given ID |
| `sort` | `"created"`, `"updated"`, `"pushed"`, `"full_name"` (where supported) | Invalid → default sort | Not tested in current scope |

### Headers

| Header | Valid | Invalid | API behavior |
|---|---|---|---|
| `Authorization` | `Bearer <valid-token>` | Missing → 401, invalid → 401, expired → 401 | Token must have appropriate scope |
| `Accept` | `application/json` (default) | Topics endpoint needs `application/vnd.github.mercy-preview+json` | Without preview header, topics may return differently |
| `Content-Type` | `application/json` | Not validated on POST /issues: missing header or wrong type (`text/plain`, `application/xml`, `x-www-form-urlencoded`, `multipart/form-data`, `application/json; charset=utf-8`) → request still processed — valid body with `title` → 201, invalid body → 422; 415 never observed (probes 2026-11-10, 7 variants) | Body is parsed regardless of Content-Type |

### Request Body (Write Operations)

| Endpoint | Required Fields | Optional Fields | Invalid → Error |
|---|---|---|---|
| POST /issues | `title` (string) | `body` (string), `labels` (array of strings) | Missing `title` → 422 |
| POST /issues/{n}/comments | `body` (string) | — | Missing `body` → 422 |
| PATCH /issues/{n} | — | `title`, `body`, `state` ("open"\|"closed"), `labels` | Invalid `state` → 200, silently ignored (§19) |
| POST /pulls | `title` (string), `head` (string), `base` (string) | `body` (string), `issue` (integer) | Missing required → 422; `head`=`base` → 422 |
| PATCH /pulls/{n} | — | `title`, `body`, `state` ("open"\|"closed") | Invalid `state` → 200, accepted/ignored (§22) |
| PUT /pulls/{n}/merge | — | `commit_title`, `commit_message`, `merge_method` ("merge"\|"squash"\|"rebase") | Immediate re-merge → 405 (settles to 200); conflicts → 405 |
| PUT /collaborators/{username} | `permission` (string: "pull"\|"push"\|"admin"\|"maintain"\|"triage") | — | `pull` on public repo → 422; non-existent user → 404 |
| DELETE /issues/{n} | — | — | Endpoint absent → 404 (§24) |
| DELETE /issues/{n}/comments/{id} | — | — | — |
| POST /git/refs | `ref` (string, e.g. "refs/heads/feature"), `sha` (string, 40 hex) | — | Missing required → 422; sha invalid → 422; ref exists → 422 |
| DELETE /git/refs/{ref} | — | — | Default branch → 422 (§26) |

### Response Field Constraints

| Field | Constraint | Type |
|---|---|---|
| `id` | Positive integer, unique per resource type | `integer > 0` |
| `number` | Positive integer, sequential per repo (issues/PRs) | `integer > 0` |
| `name` | Non-empty string | `string (non-empty)` |
| `title` | Non-empty string | `string (non-empty)` |
| `state` | One of: `"open"`, `"closed"` (issues/PRs) | `enum` |
| `sha` | Exactly 40 hex characters (`[0-9a-f]{40}`) | `string (regex)` |
| `login` | Non-empty string, matches GitHub username format | `string (non-empty)` |
| `created_at` | ISO 8601 datetime string | `datetime` |
| `updated_at` | ISO 8601 datetime string, ≥ `created_at` | `datetime` |
| `merged_at` | ISO 8601 datetime or `null` (PRs only) | `datetime \| null` |
| `body` | String, can be empty | `string` |
| `contributions` | Positive integer | `integer > 0` |
| `html_url` | Valid URL string starting with `https://github.com/` | `url` |
| `avatar_url` | Valid URL string starting with `https://avatars.githubusercontent.com/` | `url` |
| `documentation_url` | Valid URL string (error responses only) | `url` |

### Data Type Summary

| GitHub type | C# mapping | Nullable? | Notes |
|---|---|---|---|
| integer | `int` | No (always present) | Use `[PositiveId]` for `id` fields |
| string | `string` | No | Use `[RequiredField]` |
| number | `double` | No | For `rate` fields |
| boolean | `bool` | No | Rare in GET responses |
| array | `List<T>` | No | May be empty `[]` |
| object | Nested model | No | Use separate model class |
| null or datetime | `DateTime?` | Yes | Only `merged_at` on PRs |
| url | `string` | No | Always starts with `https://` |

---

## Cross-cutting

- All responses are JSON with `Content-Type: application/json`
- Authenticated requests include `Authorization: Bearer <token>` → 5000 req/hour
- Unauthenticated requests → 60 req/hour
- Invalid token → 401 Unauthorized
- Default page size: 30 items; max: 100 (`?per_page=100`)
- Pagination: `Link` header with `rel="next"`, `rel="last"` URLs
- Rate limit headers present on every response
- When remaining = 0, responses return 403 with `"API rate limit exceeded"` message
- Errors return JSON body with `message` (string) and `documentation_url` (url)
- GitHub supports conditional requests via `ETag` / `If-None-Match` → 304 Not Modified (not tested in current scope)

---

## Risk Framing

### Known Gotchas

- **Issues include Pull Requests** — `GET /repos/{owner}/{repo}/issues` returns PRs disguised as issues. Filtering by `state` does not separate them. Tests should not assume all items are pure issues.
- **Private repos return 404, not 403** — if a repo is private and no auth is provided, GitHub returns 404 (not 403). This is by design to avoid leaking repo existence.
- **Topics require special Accept header** — `GET /repos/{owner}/{repo}/topics` needs `Accept: application/vnd.github.mercy-preview+json`. Without it, response may differ.
- **`merged_at` is nullable** — on Pull Requests, `merged_at` is `null` for open and closed-but-not-merged PRs. Tests must handle this.
- **Invalid query params return 422** — e.g. `?state=invalid` returns 422 UnprocessableEntity, not 200.
- **`per_page=0` is not an error** — GitHub treats it as default (30), not as a bad request.

### Rate Limit Impact

- Each test run consumes ~55 requests (one per test). With 5000/hr limit (authenticated), this is safe.
- Unauthenticated runs (60/hr) will fail after ~55 requests in a single run. Always use token.
- Parallel CI runs share the same token quota. Multiple concurrent runs may exhaust the limit.
- Monitor `X-RateLimit-Remaining` header in CI to detect approaching limits.

### Data Dependencies

- Tests depend on specific existing resources: repo `Gredja/AiTest`, issue #5, PR #5 (files/commits), branch `main`, user `Gredja`.
- If repo is renamed, deleted, or issue #5 is closed/deleted — tests will fail with false negatives.
- If all PRs are deleted — PR files/commits tests fall back via `[OneTimeSetUp]` dynamic lookup (max PR number); empty PR list must be handled.
- Dynamic non-existent IDs (`maxId + NonExistentIdOffset`) depend on at least one item existing in the collection.
- Empty collections (e.g. repo with no tags, no contributors) return 200 with `[]` — tests must handle this gracefully.

### Flake Risks

- **Response time tests** — network-dependent. 5s threshold is generous but CI runners under load may exceed it. Consider marking as advisory, not blocking.
- **Pagination tests** — assume default page size is 30. GitHub could change this without notice.
- **State filter tests** — depend on repo having both open and closed issues/PRs. If all issues are closed, `?state=open` returns `[]` — test passes but doesn't validate filtering.
- **Contributors sorted by contributions** — order is deterministic but depends on commit history. New commits change the order.

### Auth Scope Requirements

- `public_repo` scope — minimum for read operations on public repos
- `repo` scope — required for private repo access and write operations (Phase 2)
- Token without appropriate scope → 403 Forbidden on affected endpoints
- Expired or revoked token → 401 Unauthorized on all authenticated endpoints

### Write Operation Risks

- **Cleanup is mandatory** — every E2E test that creates a resource (issue, comment, PR, branch) must delete it in teardown. Leftover resources pollute the sandbox repo.
- **Merge conflicts** — if two tests create PRs from different branches targeting the same base, second merge may fail with 405.
- **Rate limit on writes** — write operations count toward the same 5000/hr quota. E2E tests create + read + delete = 3x request count per scenario.
- **Branch protection rules** — if `main` has protection rules (required reviews, status checks), PUT /pulls/{n}/merge will fail with 405.
- **Race conditions** — parallel E2E runs creating issues/PRs in the same repo may interfere with each other's state assertions.
- **Ref deletion safety** — DELETE /git/refs/{ref} cannot delete the default branch. Attempt returns 422 (§26, probe 2026-10-08; earlier doc said 403).

---

## Authoring Method

- **Structure + fields:** AI-drafted from GitHub API docs
- **Edge cases + gotchas:** Human-reviewed from production incidents
- **Risk framing:** Human-owned (business context)
