Uplift 🌱
Rise above, one payment at a time.

Uplift is a private debt recovery tracker designed for people who want to regain control of their finances, including those breaking the Filipino tapal cycle (borrowing to repay other loans). It celebrates repayment progress without shame. It does not recommend defaulting, taking new loans, or ignoring creditor obligations.
Current baseline
The developer has scaffolded Uplift.API (ASP.NET Core controllers) and Uplift.Web (Angular, routing, SCSS), initialized Git and published a private repository. PostgreSQL 17 runs through Docker Compose on localhost:5433. EF Core 10 and Npgsql are installed; the initial migration was applied and Debts and __EFMigrationsHistory were verified. The observed SDK is .NET 11.0.101 and the API targets net11.0. The API previously ran on port 5245 and Angular on 4200. Inspect actual files before assuming that the proposed DebtRequest, DebtService or DebtsController has been implemented. Do not recreate the project or reset the database.
Stack and architecture
- Angular standalone components, TypeScript strict mode, SCSS; add Tailwind only if useful, following the installed Angular version's supported setup.
- ASP.NET Core Web API, EF Core, Npgsql, PostgreSQL.
- xUnit for backend tests, real PostgreSQL integration tests (Testcontainers or a dedicated disposable test database), Angular's existing unit test runner, Playwright for critical end-to-end flows.
- Keep a modular monolith: controllers → services → DbContext → PostgreSQL. DTOs define API contracts. No generic repositories, microservices or unnecessary abstractions.
- Retain the working SDK and dependency versions unless a demonstrated compatibility or security issue requires a change; document any change.
Product requirements and delivery order
1. Debt management (first vertical slice)
Users can create, view, edit and delete debts grouped by creditor/app. Multiple loans from one creditor are allowed. Capture creditor name, principal, interest percentage and its period (monthly/annual/unknown), monthly payment, term, optional next/first due date with explicit semantics, and scheduled total payable. Use PHP (₱) initially. Support zero interest. For fixed equal installments, calculate scheduled total as monthly payment × term; do not add interest again. Explain this calculation in the UI. Do not infer an actual payoff amount from this estimate. Provide a way to record a creditor-confirmed balance with an as-of date and distinguish it from the scheduled total. Preserve historical migrations and use additive migrations where practical. Existing interest rates with unknown period must not be silently reinterpreted.

API: GET /api/debts, GET /api/debts/{id}, POST /api/debts, PUT /api/debts/{id}, DELETE /api/debts/{id}. Use request/response DTOs, validation, service-level business rules and appropriate HTTP status codes. Initially allow deletion only when no payment history exists; later support archival. UI: responsive debt list, add/edit form, detail view, delete confirmation, loading/empty/error states. Use a development proxy for API calls rather than unrestricted CORS. Use dummy data only until authentication and ownership are implemented.
2. Payments and installments
Generate installment schedules only when sufficient schedule information is supplied; handle month-end dates and rounding deterministically. Allow full and partial payments, irregular payments and payment corrections. A monthly tick records a payment for the remaining installment amount; it is not a separate source of truth. Prevent duplicate payments from retries and double clicks using server-side idempotency and database constraints. Undo/correction must update balances and achievements consistently and retain an audit trail. Do not invent how creditors allocate payments to interest, fees and principal. Track adjustments, fees, waivers and creditor-confirmed balances separately; distinguish estimates from verified amounts. Do not subtract historical payments twice from a balance snapshot. Do not mark a debt settled solely because an estimated schedule is complete; allow confirmation of actual settlement. Handle overpayments explicitly, never silently discard money. Store dates and money accurately.
3. Dashboard
Show outstanding tracked balances, total payments, number of cleared debts, progress and next milestone. Label estimates and their as-of dates. Do not mix original principal, scheduled totals and verified balances into misleading percentages. Define a consistent progress baseline; explain changes when debts or fees are added. Handle zero debt without division by zero. Provide empty, loading and error states.
4. Uplift Path
Default snowball ordering: smallest positive outstanding balance first, with deterministic tie-breaking. Also allow manual priority; avalanche can follow later when comparable interest data is available. Never lock a user out of paying a different debt. Show overdue obligations and urgent commitments without suggesting that snowball overrides contractual minimums or essential living expenses. Recalculate ordering after balance changes. Unknown balances should be labeled, not treated as zero.
5. Achievements
Celebrate first payment, first cleared debt, repayment milestones and debt freedom. Proposed XP rules: 100 XP per confirmed cleared debt, with milestone badges; keep rules centralized and deterministic. No negative XP for missed payments, no public leaderboard, no rewards for borrowing more. Prevent duplicate awards, reconcile corrections and avoid rewarding delete/recreate loops. Points are motivational only, not money. Treat exact XP values as provisional.
6. Authentication and privacy (mandatory before real data or deployment)
Use ASP.NET Core Identity or an appropriate established identity provider. Require authenticated access and enforce server-side ownership on every debt, payment, dashboard and achievement operation. Never trust a client-supplied user ID. Add cross-user access tests. Use HTTPS, secure secret storage, safe logging, and appropriate session/token protections. Do not expose financial data in logs, analytics, screenshots, fixtures or public repositories. Provide account/data deletion and export before public launch. No lender integrations or bank credential collection in MVP.
UX direction
Calm, supportive, mobile-first. Sage green #46765D, soft green #94B69B, cream #F4F6EF, warm gold #E7C99D. Ensure accessible contrast, keyboard navigation, visible focus, form labels, and reduced-motion support. No shame-based notifications or broken streaks. Debt states may include active, overdue, awaiting funds, negotiating, restructured, settled and fully paid; distinguish repayment status from user-entered recovery notes.
Local development
From repository root: docker compose up -d and docker compose ps.

Backend: cd Uplift.API, dotnet restore, dotnet build, dotnet ef database update, dotnet run (development environment). Configure ConnectionStrings:DefaultConnection via .NET User Secrets using local Compose credentials. Do not commit real secrets. Existing Compose password is a local-only example; move it to an ignored .env and provide .env.example before further sharing. Do not change an existing database password by merely changing Compose variables; existing volumes retain initialized credentials.

Frontend: cd Uplift.Web, npm ci, npm start (or ng serve). Inspect package scripts for test/build commands. Verify actual API port in launch settings.
Definition of done
Each feature includes implementation, automated tests, relevant migrations, validation, accessible UI where applicable, and updated documentation. Run build, lint/type checks and applicable test suites. Report actual results and unresolved issues. See AGENTS.md for detailed standards. No deployment or real user data until security gates pass.

## Debt management maintenance

Use synthetic records only. Run the Development HTTP profile on localhost port 5245 and Angular with `npm start` on localhost port 4200. Angular proxies /api to the API. After reviewing the additive DebtDetails migration and checking the local connection, apply it once with `dotnet ef database update` in Uplift.API before using the new endpoints. Startup never applies migrations.

POST and PUT accept creditorName (1–200 characters), principalAmount and monthlyPayment (₱0.01–999,999,999), loanTermMonths (1–600), interestRate (0–9999 percent, up to four decimal places), and interestPeriod (monthly, annual or unknown, default unknown). PUT replaces editable fields. Money accepts centavos and rejects fractional centavos. TotalPayable is the exact product of payment and months. The API ignores client totals. No interest is added to the installments.

Optional firstDueDate is the first contractual installment date. Calendar dates use YYYY-MM-DD. The original DueDate remains available as read-only legacyDueDate with unspecified meaning. Optional confirmedBalance (₱0–999,999,999) requires balanceAsOf through today in Manila and vice versa. Zero records a snapshot without declaring settlement. When adding payments, use a restrictive foreign key to Debts so deletion with history returns HTTP 409.

### Verification

Run from the repository root with Docker running. Each wrapper invocation starts a fresh PostgreSQL 17 container on a random loopback port and stops it on exit. The API tests and Playwright use separate invocations. The EF relational reference in the tests matches the API design package to avoid a transitive patch version conflict.

```sh
dotnet build
sh test-db.sh dotnet test --no-build --collect:"XPlat Code Coverage" -- DataCollectionRunSettings.DataCollectors.DataCollector.Configuration.ExcludeByFile="**/Migrations/*.cs"
cd Uplift.Web
npm ci
npm run build
npm test -- --watch=false --coverage
npx playwright install chromium --only-shell
sh ../test-db.sh npx playwright test
```

## Payments and installments

The additive PaymentLedger migration creates PaymentEntries. On another development checkout, review the target and apply it with `dotnet ef database update PaymentLedger` from Uplift.API. Existing debt rows require no backfill. A debt with payment history cannot be deleted, even after an undo.

Expand a sample debt and choose **Payments**. Record payments in PHP, including partial, early and irregular amounts. The earliest unpaid installment button opens a confirmation form for its exact remainder. Enter the actual payment date. For fees, waivers and other changes, use **Add adjustment**. Use **Correct** to replace an entry's amount or date and **Undo** to reverse its effect. Undoing a correction removes that corrected amount entirely. Both versions remain visible.

- The installment view requires a first due date. Each month uses the original day clamped to the end of that month. January 31 becomes February 28 or 29 and then March 31. A positive remainder is overdue starting the next Manila day. Equal centavo installments need no final rounding adjustment. Editing the term, amount or first date recalculates the schedule from all active payments.
- Payments fill the earliest unpaid installment first. The schedule tracks cash paid against the original plan. Adjustments and creditor snapshots affect the estimate separately. No lender allocation to principal or interest is assumed.
- Without a snapshot, the estimate starts at the scheduled total. With one, it starts at the confirmed balance at the end of its Manila date. Only subsequent effective dates count toward changes to that snapshot. Fees and increases add to the estimate. Payments, waivers and decreases reduce it. The full payment is retained and any negative estimate displays as zero with separate unverified excess. This difference is not a confirmed refund.
- Confirm settlement only after creditor verification. The confirmation date must be on or after active entries. Settlement preserves the ledger and hides the remaining schedule. Undo settlement to resume recording activity. Zero balance alone never confirms settlement.

### Payment API

GET /api/debts/{debtId}/payments returns the current revision, Manila date, payment totals, estimates, installments and history. POST to the same route returns the updated summary. Send a new UUID requestId, current integer revision, effective date (YYYY-MM-DD through today in Manila) and kind. Monetary kinds payment, fee, waiver, increase and decrease require amount from 0.01 to 999999999 with at most two decimal places. For installment completion, also send installmentDue matching the earliest unpaid installment. For a correction supply replaces with the active sequence number and use the same kind. Undo requires kind undo and replaces. Settlement uses kind settlement. Neither requires an amount and both reject monetary values.

Retry an uncertain submission with the identical payload and requestId. Duplicate requests return the current summary. A changed payload with a reused key, a stale revision or an invalid target returns 409. Refresh and review before resubmitting. Writes lock the debt row inside a transaction. Sequence, retry and correction uniqueness are scoped to the debt. History is append-only through the API, with UTC recording timestamps distinct from effective dates. Each debt's full history is currently loaded together for local use.

## Dashboard and repayment garden

Open Home at http://localhost:4200. Use Add Debt for a synthetic loan. Tracker groups loans by creditor and shows payments, estimated remaining amounts and the next installment for each loan. A checkmark opens a review of the latest installment. Only Save entry records a payment. Expand the loan for details, edits or partial payments. Returning from Payments refreshes the dashboard. A browser reload opens Home.

GET /api/dashboard reads debts and payment history in one repeatable-read transaction. It reuses the payment ledger to apply corrections, undo, settlement and snapshot rules. All dates use the Manila calendar. Total paid includes active cash payments on both open and settled debts. This month's payments use effective dates, and the five most recent payments are sorted by date, debt ID and descending entry sequence. The home list shows up to three earliest unpaid installments, one per open debt, including overdue items.

Estimated outstanding sums open debt estimates only. If any open debt lacks both a usable schedule and a creditor balance, the overall estimate is unknown. No recorded debts gives zero totals and no milestone. Progress is confirmed settlements divided by all tracked debts, rounded down to one decimal percentage point. Adding a loan changes the denominator. Fees affect the estimated amount only. A zero estimate does not imply settlement.

Each loan starts as a sprout, grows on its first active payment, and blooms on settlement. Home previews up to four plants. Milestone shows them all. Badges reflect current records for first payment, first confirmed settlement, at least half cleared and all cleared. Undo and corrections recalculate progress. XP and badge dates come from saved activity. Missed payments never cost XP. The dashboard currently reads all local records and needs ownership filtering and pagination before broader use.

## Uplift Path

Open **Uplift Path** on Home or Tracker. Snowball orders unsettled debts by positive estimated balance, then by oldest creation timestamp and finally by debt ID. The balances come from the dashboard ledger. A zero estimate still needs creditor confirmation, and an unknown balance stays separate. Confirmed settlements leave the path. Tracker retains the complete list.

The alert panel shows each open debt's earliest unpaid installment if overdue or due through seven calendar days from today in Manila, including today and the seventh day. This uses the estimated schedule. Check current contractual amounts with the creditor. Protect essentials and minimum payments before allocating extra money. Every debt can still receive payments regardless of its rank.

Use the arrows to preview a custom order. **Save order** persists it. Cancel, refreshing or leaving the screen discards unsaved moves. New unranked debts follow saved positions in Snowball order. A saved position is skipped while a debt is ineligible and can reappear if a correction makes it eligible again. Saving a new order replaces all positions. **Reset to Snowball** clears them, including hidden positions. Returning from Payments or using **Refresh path** reloads balances and eligibility.

On another development checkout, review the additive PathPriority migration and apply it with `dotnet ef database update PathPriority` in Uplift.API. GET /api/dashboard includes path.manual plus the order, urgent and review arrays of debt IDs. PUT /api/dashboard/path accepts expectedManual and expectedOrder from that snapshot along with order, either a permutation of all ranked IDs or an empty array to reset. The server locks debt rows for the save, recalculates eligibility, returns 400 for malformed orders, 409 for stale rankings and 204 on success. Priorities are local to this unauthenticated development database. Scope priorities, queries and locks by owner before multi-user use.

## Achievements and XP

Home shows total XP. Milestone displays the four garden badges, dates, progress and the XP attributed to each cleared debt. Payments displays the award when settlement is confirmed. XP is motivational only and has no monetary value.

The provisional rate is 100 XP for each distinct tracked debt with an active creditor-confirmed settlement. The server derives the total from persisted payment history, including earlier settlements. No separate award table, migration or client write is needed. Repeated submissions, refreshing and undo followed by reconfirmation cannot stack rewards. Debts with history cannot be deleted, and creating or recreating an empty debt earns nothing. A paid schedule or zero balance alone earns no XP. Reversing settlement removes the corresponding XP. A rate change would revalue existing settlements.

Badge dates use effective Manila calendar dates from the current active records. First payment uses the earliest active payment, including those outside the recent payments list. First debt cleared uses the earliest settlement. Halfway there requires at least half of all tracked debts rounded up. All debts cleared requires a nonempty set of entirely settled debts. These last two use the date of the settlement that meets the current threshold. Adding or removing a debt can change these thresholds and dates without changing XP. Corrections and undo can change or remove badges. Badges give no additional XP.

GET /api/dashboard returns xp.total, xp.perSettlement, xp.badgesEarned and milestones with stable codes, targets, counts, reached status and earnedOn dates. Payment responses include settlementXp for that debt. All of these values are read-only.

## Pip, the garden shop and payment flowers

Open Shop in the header to try an accessory on Pip, the smiling plant. Buy & wear spends garden coins once and equips the item. Choose an owned item to wear it again or remove it for free. Pip can wear one head, eye and neck accessory at a time. GardenShop adds an inventory table with stored purchase prices and a unique equipped slot constraint. Review the target before running `dotnet ef database update GardenShop` on a new checkout.

Each active confirmed settlement earns 10 cosmetic coins, independent of XP. No real currency is involved. Reversing a settlement keeps all accessories. Available coins stay at zero while historical purchases exceed earned coins, and future earnings first cover that difference. GET /api/dashboard supplies garden balances, inventory, catalog and flowers. PUT /api/garden/items/{code} accepts an action of buy, wear or remove. The server controls prices and serializes purchases in the local single-user garden. Inventory and locks must be isolated per owner before multi-user deployment.

Milestone shows one flower per debt with an active payment or confirmed settlement. The dashboard estimates the percentage paid as active payments divided by active payments plus estimated remaining balance, rounded down to one decimal place. Unknown balances have no percentage. The final 10% of petal color is reserved for confirmation, even when the estimate reaches zero. Only confirmed settlements count toward the collection, including settlements without a recorded payment. Corrections and reversals update the same flower. Removing the last active payment on an unsettled debt removes its flower.

Open a flower at any stage to reveal a note and a linked NC State Extension fact. Debts are assigned species in order of first recorded payment or settlement, including superseded entries, with debt ID as the tie-breaker. The six species cycle from lotus through sunflower, morning glory, hibiscus, lavender and dandelion. This collection is separate from the settlement plants. Before authentication, use synthetic records only.

### Tracker shortcuts

**Edit name** changes the creditor or app for one debt through `PUT /api/debts/{id}/creditor`. Other debts with the same name, loan terms and payment history stay unchanged.

**Pay partially** opens a blank payment form. **Pay in full** lets you record the outstanding amount of the next scheduled installment when available, or select **Entire debt** and enter the actual payoff amount. These actions record payments only. Use **Confirm settlement** separately once the lender confirms the debt is cleared.

When the estimated balance is zero, Tracker shows **Review settlement** and hides payment shortcuts. Check History before recording any more payments. If the lender has verified payoff, choose **Confirm settlement** and confirm the date. If the estimate still shows a balance after a recorded payment, **Pay in full** also offers **Already paid? Review settlement**. Settlement records no additional payment.

### Duplicate payment warning

A matching active payment on the same debt, for the same amount and entered payment date, pauses the save. This includes installments with different due dates. Corrections exclude the entry being replaced. Reversed and superseded payments are ignored. Choose **Cancel payment** to discard the pending entry or **Save anyway** for a separate payment.

The payments endpoint returns HTTP 409 with `duplicateSequence` before writing a match. After explicit confirmation, resend the same request with `confirmDuplicateOf` set to that sequence. The server rechecks the ledger revision and match under the debt lock. Retry uncertain saves with the same request ID.

### Garden animations

On Home and Milestone, the garden follows Manila time. Clouds drift from 6 AM until 6 PM, then a moon and twinkling stars appear. The browser checks the hour every minute while the garden is open. Reduced motion settings disable the animations.

A successful settlement opens a flower reward with the species and note from the collection. Continue or Escape dismisses it. View my garden opens Milestone. Reloading history does not replay the celebration. If the collection is unavailable, the settlement remains saved.

In Milestone, select **Replay bloom** on any collected flower to see its animation, message, flower fact and source. **Back to flowers** or Escape returns to the same card. Replay uses the loaded collection and makes no API requests. Growing flowers still open their notes inline.

Your repayment garden on Home and Milestone shows up to four pots, prioritizing the most recent confirmed blooms and filling remaining spaces with other debts. The pot for a cleared debt uses its Milestone species. Select the pot there or under My plants to replay the animation, note and fact. Undoing settlement removes replay for that debt.
