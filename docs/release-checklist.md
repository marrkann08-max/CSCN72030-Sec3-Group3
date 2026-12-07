# Final delivery checklist (T64)

Coordinated by Hassnain with Naitik and Keshav. Tick an item only once someone has actually checked it, and record
who, when and the evidence. "Proposed owner" means nobody has agreed yet; confirm it in the team chat first.

Last updated: 7 December 2026. Current local integration combines Keshav `75ddb03` with Hassnain `84f5211`, including main `71d0116`. PR #29 is merged as `f1702c9`; the integrated Keshav merge remains staged for its author to commit and push. See [integration verification](sprint3-integration-verification.md).

## 1. Integration still open (agree ownership before changing shared code)

| Item | Who's involved | Proposed owner | Question to settle | Status |
| --- | --- | --- | --- | --- |
| Change the polling interval safely while running (US-19 / REQ-FUN-005) | Adil, Hassnain | Adil | — (done in `SystemManager.UpdatePollingInterval`, changes on the next cycle) | **Merged in PR #30.** Follow-ups from the review: settings now load for every signed-in role in the staged integration; remaining follow-ups: survive a damaged `settings.json`, restore the start-up error message |
| Link dispatched vehicle, assigned route and map movement (US-10) | Naitik, Prisha, Hassnain | Naitik and Prisha (shared vehicle state), Hassnain (map) | Which device owns the vehicle's position and status after a dispatch? | Not started |
| Recorded service times on the map and Public view (US-4, US-18) | Naitik, Hassnain, Keshav | Naitik (store service events), Hassnain (map reads them) | What counts as "serviced"? A dispatch reaching the segment, or a plow passing with the blade down? | Not started |
| Sensors on more than one road (US-4 coverage) | Whole team | Team decision | Add per-segment scenario files, or accept one monitored road and document it? | Not started (currently one road) |
| Before/after response trend and "No improvement" rule (US-13) | Whole team | Not assigned | Who implements it, or does the team formally defer it? | Not started; listed as deferred in the [SRS change log](srs-change-log.md) |
| Merge Public and Field Crew views (`keshav/sprint3`) | Keshav, reviewers | Keshav | Review and merge before the release tag? | Integrated locally; commit, push and PR #33 review pending |
| Administrator settings (US-19) | Adil | Adil | Fix the review follow-ups above before the release tag? | Merged in PR #30 (merged without review; reviewed afterwards) |
| Naitik's direct push to `main` (`71d0116`) | Naitik, reviewers | Naitik | Preserve existing main work; #32 has the same source tree as `71d0116` | Code retained in the local integration; rollback #31 left untouched |

## 2. Release readiness

| Check | Owner | Status | Evidence / notes |
| --- | --- | --- | --- |
| Everyone's reviewed work is merged into `main` | Keshav, Naitik, Hassnain | Open | PR #29 merged; PR #33 needs the staged integration committed/pushed and reviewed. Naitik source already exists on main; no rollback performed |
| Release build passes on the release commit | Hassnain | Done for `7877809` (and `464adff` before it), **redo on the release commit** | [build guide verification record](build-guide.md#verification-record) |
| All automated tests pass on the release commit | Hassnain / Naitik | Done for `7877809` (295 passed), **redo on the release commit** | `dotnet test` output; GitHub Actions run |
| The final Test Report quotes the same commit and test counts | Naitik | Open | Test report must name the release commit |
| A release tag is created on that commit | Keshav | Open | e.g. `git tag -a v1.0.0 <commit> -m "Final delivery"`, then `git push origin v1.0.0` |
| The published app is built from that tag | Hassnain | Open | `dotnet publish` from the tag (build guide §4); note the folder and date |
| The published folder includes `data\config`, `data\map` and all 39 scenario CSVs | Hassnain | Verified for `7877809` | Build guide §5 |
| The demo copy uses its own data folder so it can't touch real accounts | Demo presenter | Open | Set `WATERSHIELD_APP_DATA_DIR` before launching (build guide §7) |
| The demo laptop launches the published exe directly (no Visual Studio) | Hassnain + demo presenter | Open | Copy the self-contained publish folder; start `Watershield.App.exe`; sign in |
| The demo laptop has a known Administrator account (not written in any document) | Demo presenter | Open | Create it on first start; don't put the password in slides or docs |
| The demo database is reset before the presentation, if needed | Demo presenter | Open | Delete `%LOCALAPPDATA%\WATERSHIELD` the day before (see build guide §7) |
| The demo script shows only delivered user stories and their acceptance criteria | Whole team | Open | Use the [user guide](user-guide.md); don't present items listed under "Not in this build" |
| Known limitations are recorded | Hassnain | Done | [SRS change log](srs-change-log.md), user guide "Not in this build" |
| Usability sessions (US-22) completed and summarized | Prisha | Open | `docs/prisha-sprint3-ux-session-pack.md` |

## 3. Course documents to submit

Confirm in the team chat who submits each one and when. Don't assume someone else has.

| Document | Owner | Submitted by | Date | Status |
| --- | --- | --- | --- | --- |
| Final SRS (with the change log appendix) | | | | Open |
| Test Report (matches the release commit) | Naitik | | | Open |
| Build guide | Hassnain | | | Written: `docs/build-guide.md` |
| User guide | Hassnain | | | Written: `docs/user-guide.md` |
| Release tag and source link | Keshav | | | Open |
| Usability results | Prisha | | | Open |
| Any other course deliverables (presentation, peer evaluations, project plan update) | | | | Open |

## Sign-off

| Member | Reviewed this checklist | Date |
| --- | --- | --- |
| Keshav | | |
| Naitik | | |
| Prisha | | |
| Adilbhai | | |
| Hassnain | ✔ (drafted) | 6 Dec 2026 |
