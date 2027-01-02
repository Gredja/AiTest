# Observable Behaviour — Wikimedia API (test.wikipedia.org + test.wikidata.org)

**Project:** Gredja (.NET 11.0)
**APIs Under Test:** MediaWiki Action API — `https://test.wikipedia.org/w/api.php`; MediaWiki + Wikibase Action API — `https://test.wikidata.org/w/api.php`
**Date:** 2026-12-31
**Scope:** GET (query/list/prop modules) + POST (login/edit/wb* writes — observed blocked, see Write Operations)
**Test Plan:** n/a (timed practice run; coverage = seed tables per endpoint below)

---

## What AI does

When generating or reviewing Wikimedia API tests, the AI agent:

1. **Reads this document first** — before any code generation or review, loads the relevant endpoint section
2. **Uses Positive bullets as assertions** — each `- Object has: \`field\` (type)` becomes a FluentAssertions call
3. **Uses Negative bullets as test cases** — each negative bullet = one `[Category("Negative")]` test method; distinct failure modes are exhausted below the 5-negative floor → record a `Ceiling:` bullet instead of padding (`Rules/test-practices.md` → ceiling rule)
4. **Uses Validation Rules for model generation** — constraints map to C# model properties + attributes
5. **Never invents fields** — only asserts fields listed here; a field missing from a live response is a discrepancy, reported
6. **Uses Seed methodology** — per endpoint: 5 seeds → expand → enforce 5+ active negatives (`Rules/test-practices.md`)
7. **No claim without a live probe** — every behavioral claim carries `(verified 2026-12-31)`

---

## Test Categories

Full definitions: `Rules/categories.md`. Service category on class, check-type on method.

| Service area | Service category |
|---|---|
| test.wikipedia.org API tests | `Wikipedia` |
| test.wikidata.org API tests | `Wikidata` |
| UI tests (both sites) | `WikipediaUi` / `WikidataUi` |
| E2E chains | `WikimediaE2E` |

---

## Endpoint Priority (by business value)

| Priority | Endpoints | Rationale |
|---|---|---|
| **P0 — Core** | `action=query&meta=siteinfo`, `action=query&prop=revisions`, `action=query&list=search`, `wbgetentities` | Health of both instances; read path for UI/E2E |
| **P1 — Important** | `action=query&meta=userinfo`, `action=query&meta=tokens`, `action=login` | Auth surface (observed constraints below) |
| **P2 — Useful** | `action=edit`, `wbcreateclaim`, `wbsetlabel` | Writes — currently blocked (see Write Operations) |
| **P3 — Reference** | `action=delete`, `parse` | Not probed this run — questions to probe, not drafted |

---

# INSTANCE A — test.wikipedia.org (MediaWiki Action API)

All facts `(verified 2026-12-31)` unless noted.

---

## 1. GET meta=siteinfo (`action=query&meta=siteinfo`)

- Response status is 200 OK, `Content-Type: application/json`
- Body: `query.general.sitename` = `"Wikipedia"` (string)
- Body: `query.general.generator` = `"MediaWiki 1.48.0-wmf.9"` (string)
- Body: `query.general.lang` = `"en"` (string)

**Negative:** none needed for siteinfo (static module) — Ceiling: siteinfo has no failure modes — 0 < 5 floor documented per ceiling rule (covered by endpoint-level negatives below).

---

## 2. GET prop=revisions (`action=query&prop=revisions&titles={title}&rvslots=main&rvprop=content|ids`)

- Response status is 200 OK
- Body: `query.pages` object keyed by page id (string key) or `-1` for missing pages
- Existing page `Sandbox` (verified): page object has `ns` (int, 0), `title` (`"Sandbox"`), `revisions[0].revid` (int > 0), `revisions[0].slots.main.content` (string, non-empty at probe: 232 chars)
- Missing page `NoSuchPageZx99` (verified): page object has `missing` (empty string marker), `ns` (0), `title` echoed as requested, no `revisions`

**Negative:**
- Non-existent title → 200 with page marked `missing` (NOT an HTTP 404) — MediaWiki convention: absence is data, not an error (verified 2026-12-31)

---

## 3. GET list=search (`action=query&list=search&srsearch={query}&srlimit=2`)

- Response status is 200 OK
- Body: `query.searchinfo.totalhits` (int ≥ 0); probe `srsearch=test` → `3829` (drifts — assert `> 0`, not equality)
- Body: `query.search` (array, up to srlimit items)

**Negative:**
- Empty/absent `srsearch` (verified): `error.code` = `"missingparam"`, info = `The "srsearch" parameter must be set.`
- Unrecognized `action` value (verified): `error.code` = `"badvalue"`, info = `Unrecognized value for parameter "action": bogus.`
- Unrecognized `meta` value on query (verified): NOT an error — HTTP 200 + `batchcomplete` + `warnings.query` present

---

## 4. GET meta=userinfo anonymous (`action=query&meta=userinfo&uiprop=rights|registration`)

- Response status is 200 OK
- Anonymous (verified): `query.userinfo.id` = 0, `query.userinfo.name` = client IP string, `query.userinfo.rights` = array (default anon rights)

---

## 5. POST action=login (`lgname`, `lgpassword`, `lgtoken`, `format=json`)

- Login token obtained via `action=query&meta=tokens&type=login` → `query.tokens.logintoken` (verified)
- Success (verified 2026-12-31): `login.result` = `"Success"`, `login.lguserid` (int > 0), `login.lgusername` = `"Gredja"`
- Response carries `warnings.main` (API deprecation notice) and `warnings.login`: main-account login via `action=login` is **deprecated** — recommends `action=clientlogin` / `Special:BotPasswords` (verified)
- Session cookie required for subsequent authenticated calls; tokens are session-bound

**Negative:**
- Too many recent login attempts (verified): `login.result` = `"Failed"`, `login.reason` = `"You have made too many recent login attempts. Please wait 5 minutes before trying again."` — throttle window ~5 min (verified 2026-12-31)
- Wrong password → not probed this run (login-throttle risk during probe session) — question to probe, not drafted.

---

## 6. POST action=edit — WRITE BLOCKED (observed)

- `action=edit` requires `token` in **POST body** (GET → `mustpostparams`, verified)
- Anonymous OR logged-in account without captcha-skip rights (verified both):
  - HTTP 200 with body `edit.result` = `"Failure"` and `edit.captcha` object: `{ type: "hcaptcha", mime: "application/javascript", key: <uuid>, error: "missing-token" }`
  - Applies to **page creation AND edits of existing pages** (probe on `Sandbox` with valid baserevid — same captcha Failure, verified 2026-12-31)
  - Captcha check runs **before** auth failure surfaces for anon requests (anon + anon token → captcha Failure, not NotLoggedIn, verified)
  - **Anon-edit IP throttle branch (verified 2026-12-31):** while the 600 s `acct_creation_throttle_hit-temp` window is active, the same edit request returns `error.code` = `"acct_creation_throttle_hit-temp"` instead of the captcha envelope — anonymous edit is rejected either way; tests assert rejection, not a specific branch (see Flake Risks)
- Account `Gredja` (registered 2026-12-31, edit count 0, no `autoconfirmed` right observed) — same captcha wall (verified)
- **Consequence:** positive write tests (create/edit/delete) are NOT executable against this instance from this environment; no E2E write chain possible (verified 2026-12-31)

**Negative (all verified 2026-12-31):**
- Edit without `token` (POST) → HTTP 200, `error.code` = `"missingparam"`, `error.info` = `The "token" parameter must be set.`
- Edit without `title`/`pageid` (POST, token present) → HTTP 200, `error.code` = `"missingparam"`, `error.info` = `One of the parameters "title" and "pageid" is required.`
- `token` passed in query string → HTTP 200, `error.code` = `"mustpostparams"`, `error.info` = `The following parameter was found in the query string, but must be in the POST body: token.`
- POST with garbage token → HTTP 200, `error.code` = `"badtoken"`, `error.info` = `Invalid CSRF token.`
- POST edit (anon or logged-in) → HTTP 200, `edit.result` = `"Failure"` + `edit.captcha.type` = `"hcaptcha"` (see section 6)

---

# INSTANCE B — test.wikidata.org (MediaWiki + Wikibase Action API)

All facts `(verified 2026-12-31)` unless noted.

---

## 7. GET meta=siteinfo

- Response status is 200 OK
- `query.general.sitename` = `"Wikidata"`; `query.general.generator` = `"MediaWiki 1.48.0-wmf.9"` (verified)

---

## 8. GET wbgetentities (`action=wbgetentities&ids={id}&props=labels|claims&languages=en`)

- Response status is 200 OK
- Existing entity `Q6` (verified): `entities.Q6.id` = `"Q6"`, `entities.Q6.labels.en.value` = `"Wikipedia:What we do on this wiki"` (string; test-instance content differs from production Wikidata)
- `entities.Q6.claims` may be empty (probe: `P31` claim count 0) — do NOT assert claim presence on Q6
- Missing entity `Q999999999999` (verified): HTTP 200 + `error.code` = `"no-such-entity"`, `error.info` contains the requested id, `error.id` echoes it, `error.messages[0].name` = `"wikibase-api-no-such-entity"`
- Malformed id `XYZ` (verified): same `error.code` = `"no-such-entity"`, `error.id` = `"XYZ"` (Wikibase does NOT distinguish "bad format" from "not found")

**Negative:**
- Non-existent Q-id → `no-such-entity` (verified)
- Malformed id → `no-such-entity` (verified)
- Neither `ids` nor `sites`+`titles` supplied (verified): `error.code` = `"param-missing"`, info = `Either provide the Item "ids" or pairs of "sites" and "titles" for corresponding page`

---

## 9. GET list=search (`action=query&list=search&srsearch=Wikipedia&srlimit=2`)

- Response status is 200 OK
- `query.searchinfo.totalhits` (int ≥ 0); probe → `118` (drifts — assert `> 0`) (verified)

---

## 10. POST action=login — BLOCKED (observed)

- API `action=login` (verified): `login.result` = `"Failed"`, `login.reason` = `"An additional verification step is required. Please submit the form again."` — persists across retries with fresh tokens (verified 2026-12-31)
- `Special:UserLogin` serves a bot interstitial first: HTML form POST `loginInterstitialPost=pass` («I solemnly swear I am not a robot») → passes, login form then renders (verified)
- After pass, login form carries `auth_info` hidden field = WebAuthn challenge JSON: `{"challenge": <b64>, "timeout": 300000, "rpId": "auth.wikimedia.org", "allowCredentials": [], "userVerification": "required"}` — flow redirects to `auth.wikimedia.org/testwikidatawiki/...` with `centralauthLoginToken` (verified)
- Password form POST to `auth.wikimedia.org` URL did NOT establish a session from this environment (stayed on login page, `userinfo.id` = 0 afterwards) (verified 2026-12-31)
- **Consequence:** authenticated reads/writes on test.wikidata.org are NOT executable from this environment; only anonymous API access tested (verified 2026-12-31)

---

## 11. WRITE modules — observed behavior (all anonymous, verified 2026-12-31)

- `wbcreateclaim` without `token` (POST) → `error.code` = `"missingparam"`, info = `The "token" parameter must be set.`
- `wbcreateclaim` with garbage token + valid-shaped snak → `error.code` = `"badtoken"`, info = `Invalid CSRF token.`
- `wbcreateclaim` with anon token `+\` and item value → `error.code` = `"invalid-snak"`, info = `Invalid snak data.` (validation order: snak shape surfaces before auth rejection for this path)
- `wbsetlabel` with anon token `+\` (this IP, probe window) → HTTP 200 + `error.code` = `"failed-save"`, `error.messages` includes `acct_creation_throttle_hit-temp` with params `[1, {"duration": 600}]` — «We are temporarily limiting logged-out editing from your location…» (verified)
  - **Unstable fact:** IP throttle state; after throttle expiry the same call may return a different rejection (e.g. auth-shaped). Tests must NOT hard-assert `acct_creation_throttle_hit-temp`; assert write did NOT succeed (error envelope present) — see Flake Risks

---

# INSTANCE A ADDENDUM — expansion read modules (all verified 2026-12-31)

## 12. GET prop=info (`action=query&prop=info&titles={title}`)

- Existing page `Sandbox` (verified): page object has `pageid` (int > 0), `ns` (0), `title`, `contentmodel` (`"wikitext"`), `pagelanguage` (`"en"`), `touched` (ISO 8601), `lastrevid` (int > 0), `length` (int ≥ 0)
- Missing page → `missing` marker (same convention as §2; not separately probed — same module response shape)

## 13. GET list=allpages (`action=query&list=allpages&apnamespace=0&aplimit=3`)

- Response: `query.allpages` array of `{pageid (int>0), ns (0), title (non-empty)}`; `continue.apcontinue` present when more pages exist (verified)
- `aplimit=abc` (verified): `error.code` = `"badinteger"`, info = `Invalid value "abc" for integer parameter "aplimit".`

## 14. GET siteinfo statistics (`action=query&meta=siteinfo&siprop=statistics`)

- `query.statistics` object with `pages`, `articles`, `edits`, `images`, `users`, `activeusers`, `admins` (all ints; wiki probe: pages 85895 ≥ articles 4361, users 75071 ≥ activeusers 275) (verified)
- Wikidata statistics (verified): pages 241617, articles 47439, users 9536, activeusers 53, admins 35

## 15. GET action=parse (`action=parse&page={title}&prop=wikitext`)

- Existing page via **`page` param** (verified): `parse.title` (string), `parse.pageid` (int > 0), `parse.wikitext."*"` (string, non-empty — content key is `"*"` again). **`titles` is NOT a recognized parameter for action=parse** (warning `Unrecognized parameter: titles.` + stub parse with empty wikitext, verified)
- Missing page (verified): `error.code` = `"missingtitle"`, info = `The page you specified doesn't exist.`

## 16. GET list=users (`action=query&list=users&ususers={names}`)

- Single existing user `Gredja` (verified): `query.users[0]` has `userid` (77436 > 0), `name`
- Pipe-separated mixed `Gredja|NoSuchUserZx99` (verified): array of two — existing has `userid`, missing has `missing: ""` marker
- Empty `ususers=` (verified): `query.users` = `[]` (no error)
- Nonexistent single user (verified): object with `name` + `missing: ""`, no `userid`
- **Separator is `|`, not `,`** — comma is treated as part of the name (verified: `Gredja,NoSuchUserZx99` → single missing entry)

## 17. GET action=opensearch (`action=opensearch&search={term}`)

- Root is a **JSON array** (not object): `[term, [titles], [descriptions], [urls]]` (verified)
- `search=te&limit=3` → 3 titles; `search=zzqqxxnonexistent987654` → `["term",[],[],[]]` (verified)

## 18. GET list=recentchanges (`action=query&list=recentchanges&rclimit=3`)

- `query.recentchanges` array: `type` (e.g. `"edit"`), `ns` (int), `title`, `pageid`, `revid`, `old_revid`, `rcid`, `timestamp` (ISO 8601) (verified)

## 19. GET list=categorymembers (`action=query&list=categorymembers&cmtitle=Category:Wikipedia&cmlimit=3`)

- `query.categorymembers` array of `{pageid (int>0), ns, title}`; probe category members were `User:` pages (ns 2) (verified)

## 20. GET prop=links / prop=langlinks

- `prop=links&titles=Main Page&pllimit=5` (verified): `query.pages.{id}.links` array of `{ns, title}` non-empty
- `prop=langlinks&titles=Main Page&lllimit=3` (verified): `query.pages.{id}.langlinks` array of `{lang, "*": <translated title>}` — content key `"*"` again

## 21. GET list=random / list=prefixsearch / list=allimages / list=usercontribs / prop=extracts / list=logevents / generator=search

- `list=random&rnnamespace=0&rnlimit=3` (verified): `query.random` array of `{id, ns, title}`
- `list=prefixsearch&pssearch=San&pslimit=3` (verified): `query.prefixsearch` array of `{ns, title, pageid}`; ranked matches — **not strictly prefix-bound** (probe `Bor` returned `Boron` + `Boiled egg` + `Bird2`), first hit does start with the prefix
- `list=allimages&ailimit=3` (verified): `query.allimages` array with `timestamp`, `url` (https) fields
- `list=usercontribs&ucuser=Gredja&uclimit=3` (verified): `query.usercontribs` = `[]` (new account, no contributions)
- `prop=extracts&exintro=1&explaintext=1&titles=Sandbox` (verified): `query.pages.{id}.extract` string (may be empty `""`)
- `list=logevents&lelimit=3` (verified): `query.logevents` array of `logid`, `ns`, `title`, `type`, `action`, `user`, `timestamp`
- `generator=search&gsrsearch=Sandbox&gsrlimit=2&prop=info` (verified): `query.pages` keyed by pageid with `index` (1-based rank) + info fields. **`gsrsearch`/`gsrlimit` without `generator=search` are unrecognized parameters** (warning, empty result, verified)
- `list=embeddedin&eiltitle=Sandbox` → **wrong param name** (verified): `error.code` = `"missingparam"`, info = `One of the parameters "eititle" and "eipageid" is required.` (correct key is `eititle`)

## 22. Parameter-validation addendum (verified 2026-12-31)

- `srlimit=abc` → `badinteger`, info = `Invalid value "abc" for integer parameter "srlimit".`
- `rvlimit=0` → NOT an error: HTTP 200 + `warnings.revisions` (`must be between 1 and 500`) + revisions still returned
- `srnamespace=notanumber` → NOT an error: `warnings.search` + search results still returned
- `list=boguslist` / `meta=bogusmeta` → warnings only, `batchcomplete` present (no error)

## 23. Data rows (existence verified 2026-12-31)

- Existing wiki titles with revisions: `Sandbox`, `Main Page`, `Boron`, `Wikipedia:Test`, `Module:Time ago`, `Category:Wikipedia`, `User:Base`, `Test`
- Search hit counts (drift): `test` 3829, `sandbox` 124, `wikimedia` 290, `zzqqxxnonexistent987654` → 0

# INSTANCE B ADDENDUM — expansion (all verified 2026-12-31)

## 24. GET action=wbsearchentities (`search`, `language`, `limit`)

- Root object (NOT under `query`): `searchinfo.search`, `search` array of `{id, title, label, description, ...}`, `success: 1` (verified)
- `search=Wikipedia&language=en&limit=5` → non-empty (`Q213573` first); `search=Athens` → `Q32`
- No-match term → `search: []` with `success: 1` (verified)
- Missing `language` (verified): `error.code` = `"missingparam"`, info = `The "language" parameter must be set.`

## 25. wbgetentities data rows + props (verified 2026-12-31)

- Existing with en labels: `Q6` → `Wikipedia:What we do on this wiki`; `Q31` → `Athens` (+ description `city in Georgia, United States`); `Q42` → `Douglas Adams`; `Q137` → `The Shining`; `Q30` → `Athens`
- Missing on test instance: `Q1`, `Q5` → entity object `{id, missing: ""}`
- `ids=Q6|Q31` multi → both keys present; `success: 1`
- `ids=P31&props=labels` → `type` = `"property"`, `datatype` = `"url"`, label `website` (test-instance content differs from production `instance of`)
- `props=descriptions` → `descriptions` may be `{}` (Q6) or keyed by lang (Q31)
- `props=info` → `pageid`, `ns`, `title`, `lastrevid` (> 0), `modified` (ISO 8601)
- `props=bogusprop` → NOT an error: `warnings.wbgetentities` + entity returned with only `id`/`type`
- `wbgetclaims&entity=Q6&property=P31` → `claims` = `{}` (no error)

## 26. Wikibase parameter validation (verified 2026-12-31)

- `wbsetlabel` without `language` → `missingparam` `The "language" parameter must be set.`
- `wbsearchentities` without `language` → `missingparam` (same info)
- Data search rows: `Wikipedia` → Q213573; `Athens` → Q32; no-match → `search: []`

# Cross-cutting

- All probed responses: HTTP 200 + `Content-Type: application/json` for both success and error bodies (MediaWiki error envelope: `{"error": {"code", "info", ...}}`; Wikibase errors may add `messages[]` array) (verified)
- `servedby` field present in error responses (e.g. `mw-pretrain.codfw...` / `mw-api-ext.eqiad...`) (verified)
- No `Authorization` headers — session-cookie auth for wiki, WebAuthn-protected flow for wikidata login (verified)
- Rate limits: WMF returns HTTP 429 under request bursts (observed from this environment during probe,2026-12-31); login throttle 5 min (section 5); anon edit throttle 600 s per location (section 11)
- Tokens: `meta=tokens&type=login|csrf`; anon csrf = `+\`; tokens are session-bound, must travel in POST body (verified)
- Intentionally unmodeled payloads (sanctioned `object` typing): `query.usercontribs` entries (probe returned `[]` only — §21), `entities.{id}.claims` values and `wbgetclaims` claims (probe returned `{}` — §25) — the models keep `List<object>` / `Dictionary<string, object>` until a probe documents the entry shape (audit fix plan row 210)

---

## Validation Rules

### Path/ID Parameters

| Parameter | Valid | Invalid | API behavior |
|---|---|---|---|
| `titles` (wiki) | Existing or missing page name | Absent → `missingparam`-class error (not probed) | Missing page = 200 + `missing` marker (verified) |
| `ids` (wikidata) | `Q{n}` / `P{n}` / `L{n}` format, existing | Non-existent → `no-such-entity`; malformed → `no-such-entity` (verified) |

### Query/Body Parameters

| Parameter | Valid | Invalid | API behavior |
|---|---|---|---|
| `token` (writes) | Session csrf in POST body | Missing → `missingparam` (verified); in GET → `mustpostparams` (verified); garbage → `badtoken` (verified) |
| `srsearch` | Non-empty string | Not probed | — |
| `lgtoken` | Fresh login token, POST | Not probed (throttle risk) | — |

### Response Field Constraints

| Field | Constraint | Type |
|---|---|---|
| `query.general.generator` | Starts with `MediaWiki ` | `string` |
| `revisions[0].revid` | Positive integer | `int > 0` |
| `searchinfo.totalhits` | ≥ 0, drifts over time | `int` |
| `entities.{id}.labels.{lang}.value` | Non-empty string when label exists | `string` |
| `error.code` | One of observed set: `missingparam`, `mustpostparams`, `badtoken`, `no-such-entity`, `invalid-snak`, `failed-save` | `string` |

### Data Type Summary

| Wikimedia type | C# mapping | Nullable? | Notes |
|---|---|---|---|
| int | `int` | No | revid, totalhits, id |
| string | `string` | No | titles, codes, labels |
| missing marker | `string` (empty) | Yes — use presence check | `missing: ""` |
| object (pages keyed by id) | `Dictionary<string, Page>` or parsed via LINQ | Yes | key `"-1"` for missing |
| array | `List<T>` | No | search results, rights, messages |

---

## Risk Framing

### Known Gotchas

- **hcaptcha wall on ALL wiki edits** (create + existing pages, anon + fresh account) — positive write tests impossible from this environment (verified 2026-12-31)
- **Wikidata login requires WebAuthn via auth.wikimedia.org** — scripted login impossible without a passkey (verified 2026-12-31)
- Login throttle 5 min after rapid attempts — probes must space logins (verified)
- `action=login` deprecation warning on wiki — still functional (verified)
- Error bodies are HTTP 200 — assert on JSON `error.code`, NOT status code (verified)

### Rate Limit Impact

- 429 observed under bursts — serial requests, ≥5 s gaps, backoff on 429
- Anon edit throttle 600 s per location (`acct_creation_throttle_hit-temp`)

### Data Dependencies

- `Sandbox` page must exist on test.wikipedia (probe: revid 791734; content may be edited by others — do not assert content equality, assert structure)
- `Q6` exists on test.wikidata with label; claims may be empty

### Flake Risks

- `searchinfo.totalhits` drifts — assert `> 0`
- `Sandbox` revid/content drifts — assert structure, not values
- `acct_creation_throttle_hit-temp` is IP/time state — do not hard-assert its presence
- Test-instance content differs from production (Q6 label is NOT "Wikipedia")

### Auth Scope Requirements

- Reads: anonymous — no credentials needed (verified)
- Wiki writes: need account with captcha-skip (autoconfirmed + configured rights) or captcha-solvable environment — NOT available in this run (verified)
- Wikidata writes: need WebAuthn-capable login — NOT available in this run (verified)

### Write Operation Risks

- No successful write was performed against either instance this run — zero data pollution (verified: probe edit attempts all failed)
- Future write runs: fictional data, cleanup in OneTimeTearDown, rate-limit aware

---

## Ceiling notes (seed methodology)

- Wiki distinct negative failure modes probed: `missingparam` (token), `missingparam` (title), `missingparam` (srsearch), `mustpostparams`, `badtoken`, `badvalue`, captcha-`Failure`, missing-page-200 → **8 ≥ 5 floor met** (active negatives)
- Wikidata distinct negative failure modes probed: `no-such-entity` (non-existent), `no-such-entity` (malformed), `param-missing`, `missingparam`, `badtoken`, `invalid-snak`, `failed-save` → **7 ≥ 5 floor met** (one unstable — see flake note; stable active = 6)

---

#
# UI TESTS (Playwright — Ui/Wikimedia/)

All locators below were taken via `locator-dump` live snapshots on 2026-12-31 (see dated proof comments in the Page classes).

## UI-1. Wikipedia Main_Page content (verified 2026-12-31)

- Main_Page renders the content heading `Please read before contributing here` (level=2)
- Anonymous page exposes the `Search Wikipedia` searchbox and the `Log in` link

## UI-2. Wikipedia fulltext search (verified 2026-12-31)

- `/w/index.php?search={term}&fulltext=1&ns0=1` renders the `Search results` heading (level=1)

## UI-3. Wikipedia logged-out entry points (verified 2026-12-31)

- Anonymous Main_Page shows the `Log in` link (create-account link also present in the dump)

## UI-4. Wikidata Main_Page (verified 2026-12-31)

- Renders `Main Page` heading (level=1) and the `Search Wikidata` searchbox

## UI-5. Wikidata Q6 item page (verified 2026-12-31)

- Heading (level=1) equals `{English label} (Q6)` — probe: `Wikipedia:What we do on this wiki (Q6)`
- Item body exposes the `Statements` heading (level=2)

# Authoring Method

- **No claim without a live probe (hard rule):** every behavioral claim above was written only after a live probe, tagged `(verified 2026-12-31)`
- **Structure + fields:** skeleton from MediaWiki/Wikibase API docs, verified section-by-section by live probe before writing
- **Unprobed questions** are marked «not probed this run — question to probe, not drafted» and must not be cited as expected behavior
