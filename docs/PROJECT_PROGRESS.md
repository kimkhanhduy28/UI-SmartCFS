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
| Master data | Frontend page and API integration present | CRUD integration tests and validation |
| Inbound | Shipment/container/BOL/receipt/cargo screens; receipt putaway status check and stock writes run in one serializable transaction; stored receipts are read-only in the UI; per-line putaway notes are supported; API rejects direct status changes to Stored; cargo identity and stock-calculation fields are protected after stock history exists | Verify DTO mapping, partial-receipt business rules and complete receipt-to-stock workflow with integration tests |
| Inventory | Balance/movement/count UI and warehouse capacity report present; serializable movement/count transactions, pending-count stock freeze, approval adjustments, reserved-stock guard, per-warehouse totals and per-location weight/volume utilization estimates implemented; count location selectors are filtered by selected warehouse and stale locations are cleared when warehouse changes | Verify full UI/API workflows, concurrency behavior and stock invariants with integration tests |
| Inspection | Frontend workflow page connected; inspection receipt must belong to the cargo shipment; discrepancy quantities/severity validated; hold creation and release plus discrepancy resolution use serializable transactions | Inspection/discrepancy/hold end-to-end flow and concurrency tests |
| Outbound | Backend workflow and frontend order, picking, inspection, release-check and handover screens connected; serializable order transitions, picking reservation/completion/cancellation, inspection and release-check creation; unpicked quantities release reservations at task completion while picked quantities remain reserved until final release; final release deducts on-hand and reserved quantities atomically and records OUT movements; picking task cancellation restores reserved stock; customer ownership and per-line inspection checks enforced; one handover per order; picking UI filters cargo to the selected order and source locations to available stock; actual picked quantity uses a controlled dialog; cancelled tasks cannot be completed and reserved/on-hand balances are revalidated before completion; released quantity is finalized only at actual order release | Verify full reservation-to-handover flow, stock invariants and integration tests |
| Documents | Backend metadata, verification and version APIs present; linked cargo/shipment/order relationships validated; version numbering serialized; each new version resets verification to Pending and direct Verified status bypass is blocked | Real object-storage upload and integration tests |
| Billing | Service types, rates, charges, invoices and payments connected to backend APIs; invoice issuance and payment balance checks use Serializable transactions | Validate pricing/tax rules, concurrent invoice/payment attempts and payment reconciliation with integration tests |
| AI | Frontend request/result/alert management connected to lifecycle APIs; no inference integration | Connect local/provider model inference, evaluate outputs and add safety/quality gates |
| Audit and reports | ADMIN-only audit log API plus warehouse stock/capacity and audit report workspace connected | Validate audit completeness, filters, exports and operational report reconciliation |
| Security and quality | Internal business APIs now require ADMIN/MANAGER/STAFF; identity and audit endpoints are ADMIN-only; login/register have IP-based rate limiting and request validation; expired frontend sessions are cleared and HTTP 401 responses return users to login. Earlier CI for commit e2f6285 passed frontend/backend builds; security, billing and session-hardening changes have passed the latest frontend and backend CI build (commit 7142a71). | Add role-boundary and rate-limit tests, customer data scoping, integration tests and security review |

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

Latest confirmed CI evidence: commits 9c8e0019d99c9ec0ebc6122d8815c9696cc40eb4, 83103e56c3249ce48468c8848ab1d0ba12ac2d54 and 04c7826ec0b679a836639edd1625b4beda494607 passed both frontend and backend build jobs, as did the earlier inbound hardening commits. For outbound hardening commits a3c2664edf6c68885c942c91e83637e03449ddf0, 9ac65345936593f8040daea60348716363802e04 and 603170658cc16554f98bb02ea6d11ffd1b0155ff, frontend build jobs passed while backend jobs were still running at the last check. The latest picking-selector UI commit dcd77f28d427c7d294493c54f3b8502d0d83d316 and this documentation update have not yet completed CI.

The repository still has no dedicated automated integration-test project discovered in its tracked tree. Passing build CI is not evidence of MySQL integration, authorization, concurrency, or end-to-end workflow correctness. The dashboard percentage remains an implementation-breadth estimate, not a verified completion score. Remaining acceptance work includes integration tests for stock invariants and role boundaries, full inbound-to-outbound workflow verification, partial-receipt rules, object-storage integration, and real AI inference.
