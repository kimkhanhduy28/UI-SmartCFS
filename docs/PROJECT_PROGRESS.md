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
| Inbound | Shipment/container/BOL/receipt/cargo screens; receipt putaway status check and stock writes run in one serializable transaction; completed receipts cannot be edited or deleted | Verify DTO mapping and complete receipt-to-stock workflow with integration tests |
| Inventory | Balance/movement/count UI and warehouse capacity report present; serializable movement/count transactions, pending-count stock freeze, approval adjustments, reserved-stock guard, per-warehouse totals and per-location weight/volume utilization estimates implemented | Verify full UI/API workflows, concurrency behavior and stock invariants with integration tests |
| Inspection | Frontend workflow page connected; inspection receipt must belong to the cargo shipment; discrepancy quantities/severity validated; hold creation and release plus discrepancy resolution use serializable transactions | Inspection/discrepancy/hold end-to-end flow and concurrency tests |
| Outbound | Backend workflow and frontend order, picking, inspection, release-check and handover screens connected; serializable order transitions, picking reservation/completion/cancellation, inspection and release-check creation; unpicked quantities release reservations at task completion while picked quantities remain reserved until final release; final release deducts on-hand and reserved quantities atomically and records OUT movements; picking task cancellation is available in the UI and restores reserved stock; customer ownership and per-line inspection checks enforced; one handover per order | Verify full reservation-to-handover flow, stock invariants and integration tests |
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

The latest branch head `01d92f3250e7c51bcb387424565a0715de830d89` completed GitHub Actions CI successfully on 2026-12-11: both `Build React frontend` and `Build .NET backend` jobs passed. The repository currently has no dedicated automated test project discovered in its tracked tree; therefore this is build verification only, not integration, authorization, concurrency, or end-to-end verification.

The progress bar shown on the dashboard is an estimate of implementation breadth only. It must not be interpreted as a verified percentage of working or production-ready functionality. The CI run for commit dd1a0a7 completed successfully for both React frontend and .NET backend build jobs. Billing currency-consistency, inbound receipt transaction/immutability, inspection validation/concurrency, and document relationship/version changes have passed frontend/backend CI through commit 0b56331; document verification bypass prevention has passed CI; outbound customer ownership, order-stage, handover, per-line inspection and release-check safeguards have passed frontend/backend CI; picking cancellation and reservation-release changes passed frontend/backend CI at commit dd1a0a7. The subsequent picked-stock reservation safeguard passed both frontend/backend CI at commit b4622da. The picking cancellation UI passed both frontend/backend CI at commit 6f598d2. Build success does not establish database integration or end-to-end workflow correctness. Internal APIs are role-restricted to ADMIN/MANAGER/STAFF; ADMIN-only endpoints remain isolated. Authentication requests are rate-limited by client IP (10 requests/minute). Invoice issuance and payment balance checks use Serializable transactions to reduce concurrent double-issue/overpayment races; invoice charges and payments must use the invoice currency. End-to-end behavior, database concurrency, object storage and real AI inference still require integration and operational verification. End-to-end behavior and database concurrency still require integration tests.
