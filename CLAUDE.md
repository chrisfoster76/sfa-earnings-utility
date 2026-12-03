# SFA Earnings Utility

A .NET 8 console application that simulates an Employer Approval by publishing an `ApprenticeshipCreatedEvent` to Azure Service Bus via NServiceBus (Short Course and Apprenticeship). It also sets up and manages Change-of-Circs (CoC) approval mappings in `das-api-stub`, so testers can exercise the "pending, requires explicit employer approval" journey against DEMO without a real `das-commitments` deployment. See `C:\code\sfa\projects\earnings\tickets\upcoming\FLP-2092.md` for the design context — this capability started as a standalone spike at `C:\code\sfa\approvals-stub-setup` (now parked, untouched) and was merged in here.

## Solution structure

- `EarningsUtility.UI` — the console app (entry point)
  - `Approvals/` — the "approve a learning" flow (event builder, publisher, interactive prompts)
  - `ApprovalsStub/` — the CoC stub-setup/find/delete flow (`ApprovalsStubClient`, request builder, prompts)
  - `Cli/` — one-shot argument parsing (`CliOptions`)
  - `Console/` — `ConsoleWriter` and the interactive `Menu`
- `EarningsUtility.Types` — shared event/message types
- `EarningsUtility.Tests` — xunit tests for the pure logic (request/URL building, CLI parsing, event building) — console I/O and NServiceBus publishing are not unit tested, verified manually instead

## Running the utility

Build output: `EarningsUtility.UI/bin/Debug/net8.0/EarningsUtility.UI.exe`

### Interactive mode

Run without arguments (or without any recognised one-shot flag combination). You'll be prompted to:
1. Select an environment (arrow keys to move, Enter to select, from `appsettings.json`). The Service Bus connection is opened immediately after this, once per session — not deferred until "Approve" or "Publish a CoC event" is first chosen. The screen then clears and redraws with a header showing the connected environment.
2. Select an action (arrow keys to move, Enter to select), each loop iteration:
   - **Approve a learning (as-is)**: same flow as before — learning type, ULN, Employer Account ID, Employer Type, Apprenticeship ID, UKPRN, Training Code, optional Transfer Sender ID.
   - **Create a legacy apprenticeship (Approvals only, no SLD)**: publishes the same `ApprenticeshipCreatedEvent` as "Approve", for an apprenticeship SLD never sent us (the legacy route, see FLP-2228/FLP-2234). Same prompts as Approve except the learning type is fixed to Apprenticeship, then **Start Date** and **Date of Birth** (`yyyy-MM-dd`, `DateInputParser`, re-asked until valid). The employer type prompt (Levy/NonLevy) is the employer's levy type. Interactive only, no one-shot action.
   - **Maintain Change-of-Circs approval mappings** (`ApprovalsStub/CocMappingsScreen.cs`): a full-screen two-pane list/detail view. Left pane lists what's registered under the fixed `approvals` prefix (`AppSettings.ApprovalsUrlPrefix`), with a **"+ Create a new response"** row pinned at the top and each mapping tagged with a coloured outcome badge — green "Auto approved", red "Rejected", yellow "Pending", cyan "Mixed" when the mapping's changeTypes carry different statuses (e.g. Price pending, StartDate auto-approved — see below), grey "Unknown" if the mapping's stored JSON doesn't parse as an `ApprovalsResult` at all (e.g. it wasn't created by this tool). Icons are deliberately plain ASCII text badges, not Unicode ✓/✗/– glyphs — those don't render on every console font/code page. The on-screen hint line spells out the key bindings, including that **Delete** removes the highlighted mapping. Up/Down moves the highlight, and the right pane live-updates with the highlighted mapping's parsed fields (Method/Url/Status, one line per Change Type + its own Approval Status, plus an echoed price schedule when Price is one of the changeTypes) plus the raw JSON response body underneath. Enter on the create row runs the `learningKey` + change-kind(s) + **per-kind** outcome prompt, then "Are other changes still pending employer approval for this learner? y/N" (sets `pendingApprovalsExist`, FLP-2230; also asked on Modify, and shown in the right pane as "Other approvals pending: yes/no") — response shape is swagger-aligned (`ApprovalsStub/ApprovalsResult.cs`): a `changes` array with one entry per selected change kind (each carrying its own `changeType`/`approvalStatus`, decided independently — a Name/StartDate change can auto-approve while a same-call Price change still needs the employer), and, only when Price is selected, a `prices` array that's a plain echo of a sample submitted schedule (no per-entry `approvalStatus` — the one `Prices` entry in `changes` is the whole schedule's verdict, named as in das-commitments' `CocChangeField`; mappings created before 2026-11-17 used `Price`, which the outer API doesn't treat as a price verdict, so re-create or modify them). Enter on an existing mapping opens a **Modify outcome** / **Delete** / **Cancel** sub-menu — modify re-registers the same `learningKey` with newly chosen change kinds and outcomes (upsert, so there's no separate "replace" step). The **Delete** key deletes the highlighted mapping directly, behind a modal confirmation drawn over the current screen (Enter confirms, Escape cancels back to the list) — a quicker path than going through the sub-menu. **Ctrl+Delete** deletes every mapping currently listed (i.e. everything under `ApprovalsUrlPrefix`), behind the same modal-confirmation pattern but naming the count; individual delete failures during the bulk pass are collected and shown in a single error modal rather than aborting partway. Escape at the list returns to the main menu. The screen fits itself to the window height (`Console/ScreenFit.cs`): the list scrolls to keep the highlighted row in view, with "... N more above/below" lines, and the right pane and the bulk-delete error modal are cut short with a "... more" line. If the window is narrower than 83 columns or too short for three list rows, it shows a "window too small" message instead (F5 and Escape still work). The screen redraws itself when the window is resized, and **F5** fetches the mappings again, which picks up changes others have made to the shared das-api-stub table. Between 83 and 145 columns the right pane still wraps.
   - **Publish a Change-of-Circs event (Approved/Rejected)**: the async half of the flow — publishes a `LearningChangeApprovedEvent`/`LearningChangeRejectedEvent` directly onto the service bus (the connection opened up front, same one "Approve" uses), in das-commitments master's shape: `{ LearningKey, ApprenticeshipId, Changes: [{ ChangeType, ApprovalStatus, Data: { Old, New } }], Prices: [{ TrainingPrice, AssessmentPrice, EffectiveFrom }] | null }`, plus `Reason` (always `""`) on a rejection. `ApprovalStatus` is stamped `EmployerApproved`/`EmployerRejected` on every change. Prices never appear in `Changes`. Prompts for Approved/Rejected (arrow-selected), `learningKey`, Apprenticeship ID, then:
     - **Prices** — asked for when Price is pending on the matching mapping (or, with no matching mapping, after "Include prices? y/N"). Enter the whole price list, one row at a time, as `yyyy-MM-dd:trainingPrice:assessmentPrice` (e.g. `2025-09-01:7200:1800`; `CocPriceParser`); invalid rows are rejected with a reason and re-asked. Escape stops adding rows.
     - **Changed fields** — arrow-selected from `CocChangeKindMapper.ToEventFieldNames` (`StartDate`, `PlannedEndDate`; Price has none), plus "Custom field name..." (e.g. `DateOfBirth`), then old and new value. Narrowed to the mapping's pending kinds, so it's skipped entirely when only Price is pending; after entering prices you're asked "Add a changed field as well? y/N".
     - The event is cancelled only if nothing was entered for either prices or fields.
3. Escape cancels the current selection (or exits, at the action menu).

CLI one-shot mode keeps the older `coc-setup`/`coc-find`/`coc-delete` actions as separate scriptable commands (see below) — only the interactive menu was consolidated into the single maintain screen.

### One-shot mode (all required args for the chosen action)

**Approve** (unchanged — omitting `--action`, or passing `--action approve`, both work):
```
EarningsUtility.UI.exe --env <name> --uln <uln> --employer <accountId> --employer-type <type> --apprenticeship-id <id> --ukprn <ukprn> --training-code <code> --type <ShortCourse|Apprenticeship> [--transfer-sender <id>]
```

**Set up / modify a CoC approval:**
```
EarningsUtility.UI.exe --action coc-setup --env <name> --learning-key <guid> --change-type <kinds> --outcome <approved|rejected|pending> [--pending-approvals-exist]
```
`--change-type` is one or more of `price`, `startdate`, `plannedenddate` (also `enddate`), comma-separated. The one `--outcome` applies to every kind. Prod auto-approves every planned end date, so use `approved` for `plannedenddate` unless you are testing a case prod can't produce. `--pending-approvals-exist` (bare flag) sets `pendingApprovalsExist: true` on the response, meaning the learner still has changes pending employer approval from earlier asks; the outer API then won't clear the flag even if everything in this ask is auto-approved (FLP-2230). Without it the response carries `false`.

**Find CoC mappings:**
```
EarningsUtility.UI.exe --action coc-find --env <name>
```
Always scoped to `ApprovalsUrlPrefix` (default `approvals`) — no filter argument.

**Delete CoC mappings:**
```
EarningsUtility.UI.exe --action coc-delete --env <name> [--all]
```
Same fixed `ApprovalsUrlPrefix` scope. If more than one mapping matches, it refuses to delete anything and lists the matches — pass `--all` to confirm a bulk delete.

**Publish a CoC event (Approved/Rejected):**
```
EarningsUtility.UI.exe --action coc-event --env <name> --learning-key <guid> --apprenticeship-id <id> --event-type <approved|rejected> [--field <name> [--old <value>] [--new <value>]] [--prices <rows>]
```
At least one of `--field` or `--prices` is required. `--prices` is a comma-separated list of `yyyy-MM-dd:trainingPrice:assessmentPrice` rows, e.g. `--prices "2025-08-01:6000:1500,2025-09-01:7200:1800"`. One-shot mode only supports a single changed field per call — use interactive mode to publish an event with multiple changed fields.

Exit codes: `0` success, `1` failure (unknown environment, missing config, invalid/incomplete args, HTTP failure, or an ambiguous delete without `--all`).

## Configuration

`EarningsUtility.UI/appsettings.json` (not committed — see `appsettings.example.json` for the shape):
```json
{
  "Environments": { "demo": "das-demo-shared-ns.servicebus.windows.net" },
  "ApprovalsStubBaseUrl": { "demo": "https://demo-stub.apprenticeships.education.gov.uk" }
}
```
- `Environments` — Azure Service Bus namespace per environment, used by the "approve" and "CoC event" flows. Authentication uses `DefaultAzureCredential` — no connection strings.
- `ApprovalsStubBaseUrl` — `das-api-stub`'s **management API** base URL per environment (not the data-plane `{env}-stub-api...` host — this app only ever calls the management API's `/api-stub/*` routes). Keyed by the same environment names as `Environments`.
- `ApprovalsUrlPrefix` — the fixed URL fragment CoC find/delete scope themselves to (default `approvals`); this tool only ever sets up and tears down `approvals/*` mappings, so there's no per-run filter to type.
- **`local` has no `ApprovalsStubBaseUrl` entry, deliberately** — there's no deployed stub for it, only an in-process one inside `das-api-stub`'s own test suite. Selecting a CoC action against `local` fails with a clear message rather than an HTTP exception.
- The AT environment's `das-api-stub` is known to be multi-instance and flaky (a mapping can inconsistently return `404` depending on which backend instance handles the request) — DEMO is single-instance and reliable. Prefer DEMO for CoC testing.
- DEMO's data-plane WireMock doesn't reload from table storage on its own after a redeploy — if CoC calls are unexpectedly 404ing across the board, someone may need to hit `GET {ApprovalsStubBaseUrl}/api-stub/refresh` to resync it.

## What the "approve" event contains

The published `ApprenticeshipCreatedEvent` has mostly hardcoded values (name, dates, provider etc — see `Approvals/ApprovalEventBuilder.cs`). The fields driven by user input are:
- `Uln`, `AccountId` (Employer Account ID), `ApprenticeshipEmployerTypeOnApproval`, `ApprenticeshipId`, `LearningType` (`ApprenticeshipUnit` for Short Course, `Apprenticeship` for Apprenticeship), `ProviderId` (UKPRN), `TrainingCode`, `TransferSenderId` (optional)
- Legacy apprenticeship only: `StartDate` and `ActualStartDate` (both the entered start date), `EndDate` and the price episode's `ToDate` (start date + 1 year), the price episode's `FromDate` (start date), `DateOfBirth`. Without them (plain Approve) the dates stay hardcoded: start 2025-08-01, end 2026-07-31, date of birth 2005-01-14. Price is hardcoded either way (£30,000: £25,000 training + £5,000 EPA).

## What the CoC approval setup does

Registers a mapping in `das-api-stub` so a subsequent real `PUT approvals/{learningKey}` call (from `das-apprenticeships`/`das-apim-endpoints`, once that outbound call exists — see FLP-2092) comes back with a chosen outcome per changeType — **automatic approval** (`autoApproved`), **automatic rejection** (`autoRejected`), or **pending** (`employerApprovalRequired`) — instead of always instantly approved. Response shape and casing (camelCase; `employerApprovalRequired`, not the live implementation's current `EmployerApprovalRequested`) target the swagger-aligned contract confirmed by the other team's lead dev on 2026-09-25 — see [approvals-integration.md](../../projects/earnings/tickets/upcoming/approvals-integration.md) ("Swagger-aligned CoC payload examples"), not today's live `das-commitments` implementation. Only covers the synchronous "submit change, get verdict" leg.

## What the CoC event publisher does

Covers the async "employer later approves/rejects a pending change" leg, which isn't a second HTTP call from Commitments back to us — it's Commitments publishing a `LearningChangeApprovedEvent`/`LearningChangeRejectedEvent` on the service bus (`SFA.DAS.CommitmentsV2.Messages.Events.LearningChangeEvents.cs`, shape mirrored locally in `EarningsUtility.Types/LearningChangeEvents.cs` the same way `ApprenticeshipCreatedEvent` is). `das-api-stub` can't fake this half, so this action publishes the event directly, letting a Learning-side consumer be exercised without a real Commitments deployment.
