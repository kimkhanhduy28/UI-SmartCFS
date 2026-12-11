# Project Progress — U&I Smart CFS

> Updated: 2026-12-12  
> Branch: `feature/identity-auth`  
> Overall source-code progress estimate: **57%** (not an acceptance or production-readiness score).

## How the percentage is estimated

The estimate is a planning indicator based on visible implementation breadth. A feature is not considered verified merely because a screen or API contract exists. Build, automated tests, and end-to-end workflow checks are still required before raising the score.

| Workstream | Current state | Next acceptance evidence |
|---|---|---|
| Repository and architecture | Base solution and modular structure present | Clean restore/build |
| Identity and access | Login foundation plus user administration, account status, role assignment and role-permission UI connected to ADMIN-only APIs | Verify all role/permission boundaries and last-admin protection with authorization tests |
| Master data | Frontend page and API integration present; active warehouse → zone → location hierarchy is enforced; active children prevent parent deactivation; populated zones and stocked/operational locations cannot be reassigned; locations with pending counts cannot be deactivated; SQLite tests cover inactive parent rejection and stocked-location reassignment protection | Expand CRUD validation and MySQL integration tests |
| Inbound | Shipment/container/BOL/receipt/cargo screens; receipt putaway status check and stock writes run in one serializable transaction; stored receipts are read-only in the UI; per-line putaway notes are supported; API rejects direct status changes to Stored; cargo identity and stock-calculation fields are protected after stock history exists; shipment customer ownership cannot change after operational records exist; cargo cannot be reassigned to another shipment after linked operations and new cargo requires an active customer | Verify DTO mapping, partial-receipt business rules and complete receipt-to-stock workflow with integration tests |
| Inventory | Balance/movement/count UI and warehouse capacity report present; serializable movement/count transactions, pending-count stock freeze, approval adjustments, reserved-stock guard, per-warehouse totals and per-location weight/volume utilization estimates implemented; count location selectors are filtered by selected warehouse and stale locations are cleared when warehouse changes; pending count sheets can be cancelled to release the movement freeze; count listing now loads headers/details in batches rather than one query per sheet | Verify full UI/API workflows, concurrency behavior and stock invariants with integration tests |
| Inspection | Frontend workflow page connected; inspection receipt must belong to the cargo shipment; discrepancy quantities/severity validated; hold creation and release plus discrepancy resolution use serializable transactions | Inspection/discrepancy/hold end-to-end flow and concurrency tests |
| Outbound | Backend workflow and frontend order, picking, inspection, release-check and handover screens connected; serializable order transitions, picking reservation/completion/cancellation, inspection and release-check creation; unpicked quantities release reservations at task completion while picked quantities remain reserved until final release; final release deducts on-hand and reserved quantities atomically and records OUT movements; picking task cancellation restores reserved stock; customer ownership and per-line inspection checks enforced; one handover per order; picking UI filters cargo to the selected order and source locations to available stock; actual picked quantity uses a controlled dialog; cancelled tasks cannot be completed and reserved/on-hand balances are revalidated before completion; released quantity is finalized only at actual order release | Verify full reservation-to-handover flow, stock invariants and integration tests |
| Documents | Backend metadata, verification and version APIs present; linked cargo/shipment/order relationships validated; version numbering serialized; each new version resets verification to Pending and direct Verified status bypass is blocked | Real object-storage upload and integration tests |
| Billing | Service types, rates, charges, invoices and payments connected to backend APIs; invoice issuance and payment balance checks use Serializable transactions | Validate pricing/tax rules, concurrent invoice/payment attempts and payment reconciliation with integration tests |
| AI | Frontend request/result/alert management connected to lifecycle APIs; no inference integration | Connect local/provider model inference, evaluate outputs and add safety/quality gates |
| Audit and reports | ADMIN-only audit log API plus warehouse stock/capacity and audit report workspace connected | Validate audit completeness, filters, exports and operational report reconciliation |
| Security and quality | Internal business APIs now require ADMIN/MANAGER/STAFF; identity and audit endpoints are ADMIN-only; login/register have IP-based rate limiting and request validation; expired frontend sessions are cleared and HTTP 401 responses return users to login. A relational SQLite test project now covers pending-count cancellation unlocking stock movements, count-detail grouping, and the reserved-stock approval guard; CI now runs dotnet test after build. | Expand role-boundary, rate-limit, customer-scoping and end-to-end workflow tests; complete security review |

## Immediate priority: warehouse operations

1. Master data: warehouses, zones, locations and capacity rules.
2. Cargo and inbound receipt validation.
3. Putaway: assign received cargo to warehouse locations, enforce configured weight/volume capacity, and update stock atomically.
4. Stock: on-hand, reserved, available and movement ledger.
5. Transfers: source/destination validation, destination capacity checks, and atomic stock movement.
6. Counting: system snapshot, actual count, variance approval and adjustment ledger.
7. Outbound: reservation, picking, inspection, release and handover.
8. Traceability: search by cargo, shipment, receipt, location and reference.

## Quality gates before calling a module complete

- Backend and frontend build pass.
- DTOs, routes and UI payloads match exactly.
- Invalid quantities and unavailable stock are rejected.
- Multi-step stock changes are transactional.
- Duplicate submissions do not create duplicate stock movements.
- Authorization is tested for allowed and denied roles.
- Integration tests cover the complete business workflow.

## Current caveat

Latest confirmed CI evidence includes successful frontend and backend build jobs for commits 9fa6daca65f090025c574b37e4a83ae7681816bc (pending inventory-count cancellation UI), 99724e4fa16bdb598204093f2245a58d79120567 (cancellation API), 65d4ebd6e38b9eaf2bb058d8de728b0785d55b45 (cancellation service), ee205a6274adfd1d80ee2fddfd8e3a25dc234af6 (protect locations with pending counts), 226ec19d4fb98c35de8d563614a8b24423acff3a (count detail grouping), 8d2ec4abdc4a0cfa6bf618957beb4187eb1e7de0 (batched count loading), and f888d5242a3ef84e372096f77e8cb4212fe62e91 (prevent moving populated zones). The latest consolidated CI run 48846213958 for commit f2616b4555b60abb5c1da92b2266d8a681270dec passed both frontend and backend builds plus all 8 relational workflow tests. This run includes inbound customer ownership safeguards, stocked-location guards, active-only inventory selectors, and master-data hierarchy validation.

The repository now includes a relational SQLite test project with eight workflow tests. CI run 48846213958 passed frontend build, backend build, and all 8 tests (0 failed, 0 skipped). Coverage verifies pending-count cancellation unlocking stock movement, correct grouping of count details, prevention of count approval below reserved stock, rejection of new zones under inactive warehouses, rejection of new locations under inactive zones, protection against moving stocked locations to another zone, rejection of cargo creation for inactive customers, and protection against changing a shipment's customer after cargo registration. These tests do not yet replace MySQL integration, authorization, or full end-to-end workflow verification. The dashboard percentage remains an implementation-breadth estimate, not a verified completion score. Remaining acceptance work includes broader stock-invariant and role-boundary tests, full inbound-to-outbound workflow verification, partial-receipt rules, object-storage integration, and real AI inference.
