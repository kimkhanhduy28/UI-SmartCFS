# Project Progress — Victor Smart CFS

> Updated: 2026-12-12  
> Branch: `feature/document-ai-ocr`  
> Overall source-code progress estimate: **57%** (not an acceptance or production-readiness score).

## How the percentage is estimated

The estimate is a planning indicator based on visible implementation breadth. A feature is not considered verified merely because a screen or API contract exists. Build, automated tests, and end-to-end workflow checks are still required before raising the score.

| Workstream | Current state | Next acceptance evidence |
|---|---|---|
| Repository and architecture | Base solution and modular structure present | Clean restore/build |
| Identity and access | Login foundation plus user administration, account status, role assignment and role-permission UI connected to ADMIN-only APIs | Verify all role/permission boundaries and last-admin protection with HTTP authorization tests |
| Master data | Frontend page and API integration present; active warehouse → zone → location hierarchy is enforced; active children prevent parent deactivation; populated zones and stocked/operational locations cannot be reassigned; locations with pending counts cannot be deactivated; SQLite tests cover inactive parent rejection and stocked-location reassignment protection | Expand CRUD validation and MySQL integration tests |
| Inbound | Shipment/container/BOL/receipt/cargo screens; receipt putaway status check and stock writes run in one serializable transaction; stored receipts are read-only in the UI; per-line putaway notes are supported; API rejects direct status changes to Stored; cargo identity and stock-calculation fields are protected after stock or operational history exists; cargo records referenced by holds, discrepancies, documents, inventory counts or picking tasks cannot be deleted, and held cargo cannot be reassigned; shipment customer ownership cannot change after operational records exist; cargo cannot be reassigned to another shipment after linked operations and new cargo requires an active customer | Verify DTO mapping, partial-receipt business rules and complete receipt-to-stock workflow with integration tests |
| Inventory | Balance/movement/count UI and warehouse capacity report present; serializable movement/count transactions, pending-count stock freeze, approval adjustments, reserved-stock guard, unique database constraints for count codes and cargo/location lines, per-warehouse totals and per-location weight/volume utilization estimates implemented; count location selectors are filtered by selected warehouse and stale locations are cleared when warehouse changes; pending count sheets can be cancelled to release the movement freeze; count listing now loads headers/details in batches rather than one query per sheet | Add MySQL multi-connection coverage for transfers, count adjustments and concurrent movement-versus-count operations; reconcile capacity and stock reports against operational data |
| Inspection | Frontend workflow page connected; inspection receipt must belong to the cargo shipment; discrepancy quantities/severity validated; hold creation and release plus discrepancy resolution use serializable transactions | Inspection/discrepancy/hold end-to-end flow and concurrency tests |
| Outbound | Backend workflow and frontend order, picking, inspection, release-check and handover screens connected; serializable order transitions, picking reservation/completion/cancellation, inspection and release-check creation; unpicked quantities release reservations at task completion while picked quantities remain reserved until final release; final release deducts on-hand and reserved quantities atomically and records OUT movements; picking task cancellation restores reserved stock; customer ownership and per-line inspection checks enforced; one handover per order; picking UI filters cargo to the selected order and source locations to available stock; actual picked quantity uses a controlled dialog; cancelled tasks cannot be completed and reserved/on-hand balances are revalidated before completion; released quantity is finalized only at actual order release | Extend MySQL integration from concurrent reservation to completion, cancellation, release and handover; run full UI/API acceptance with realistic role accounts |
| Documents | Metadata, verification and serialized version APIs; authenticated upload/download endpoints; local disk storage outside web root; 20 MB limit and extension allowlist; each upload updates metadata, adds a version and resets verification to Pending; stored paths are generated and traversal-checked | Verify storage permissions, backup/restore, multi-instance shared storage, file-content validation and upload/download integration tests |
| Billing | Service types, rates, charges, invoices and payments connected to backend APIs; invoice issuance and payment balance checks use Serializable transactions; charge creation now selects the latest active general rate effective on the charge date when no manual unit price is supplied, falls back to the service default when no rate applies, snapshots the applied price/currency, and rounds monetary values away from zero; invoice UI filters selectable pending charges to the selected customer; invoice detail API and UI now show immutable invoice lines, service descriptions, totals and payment history | Validate pricing/tax rules, concurrent invoice/payment attempts and payment reconciliation with integration tests; customer-tier pricing awaits a customer classification field |
| AI | Frontend request/result/alert management connected; backend supports configurable Ollama or OpenAI Responses API inference, persists results and records Failed state; OpenAI key is read server-side only; provider request/error parsing has unit coverage | Verify with a real API key and billable request, validate cost/limits and representative CFS/LCL outputs; add structured output quality gates |
| Audit and reports | ADMIN-only audit log API plus warehouse stock/capacity and audit report workspace connected | Validate audit completeness, filters, exports and operational report reconciliation |
| Security and quality | Internal business APIs require ADMIN/MANAGER/STAFF; identity and audit endpoints are ADMIN-only; login/register use IP-based rate limiting and request validation; expired frontend sessions are cleared and HTTP 401 responses return users to login. Last-active-admin safeguards use Serializable transactions. HTTP-level API tests verify 401/403/allowed-role behavior. MySQL 8 integration now verifies migrations, unique constraints and simultaneous picking reservation invariants. | Add rate-limit and customer-data scoping tests; complete security review and broader multi-connection coverage |

## Immediate priority: warehouse operations

1. Master data: warehouses, zones, locations and capacity rules.
2. Cargo and inbound receipt validation.
3. Putaway: assign received cargo to warehouse locations, enforce configured weight/volume capacity, and update stock atomically.
4. Stock: on-hand, reserved, available and movement ledger.
5. Transfers: source/destination validation, destination capacity checks, and atomic stock movement.
6. Counting: system snapshot, actual count, variance approval and adjustment ledger.
7. Outbound: reservation, picking, inspection, release and handover.
8. Traceability: search by cargo, shipment, receipt, location and reference.

## MySQL deployment preflight

Before applying `20261212000000_InventoryCountUniqueness` to an existing database, run `scripts/preflight_inventory_count_uniqueness.sql`. It reports duplicate count codes, count codes longer than 50 characters, and duplicate cargo/location lines within a count sheet. The script is read-only; operators must reconcile any returned records and preserve the inventory audit trail before migration. A clean-database CI migration pass does not prove an existing production database is free of these conflicts.

## Quality gates before calling a module complete

- Backend and frontend build pass.
- DTOs, routes and UI payloads match exactly.
- Invalid quantities and unavailable stock are rejected.
- Multi-step stock changes are transactional.
- Duplicate submissions do not create duplicate stock movements.
- Authorization is tested for allowed and denied roles.
- Integration tests cover the complete business workflow.

## Latest verification evidence

The latest consolidated CI run for commit `b2a6d764` passed frontend build, backend build and all **43 relational SQLite tests** (0 failed, 0 skipped). It includes tests for inventory transfer ledger integrity, reserved-stock protection, and database uniqueness of inventory count codes and cargo/location lines. The related migration and EF model snapshot compile successfully. MySQL migration execution and concurrent multi-connection behavior remain unverified.


The end-to-end warehouse workflow CI run for commit `c7dfff338448673376f4d25cdf174543f736c97e` passed frontend build, backend build and all **24 relational SQLite tests** (0 failed, 0 skipped). It executes shipment/customer setup, cargo and container registration, bill of lading, receipt creation, putaway, stock-in movement, outbound order approval, reservation, picking, outbound inspection, release checks, stock deduction, OUT movement and cargo handover. It verifies that 10 received units become 4 on hand after 6 are released, with zero remaining reserved and exactly one IN and one OUT movement.

The subsequent consolidated CI run for commit `b0acba40` passed frontend build, backend build and all **39 tests** (0 failed, 0 skipped). This includes the 24 warehouse tests, identity safety tests, customer registration/inactive-login tests and controller authorization metadata tests. The controller tests verify declared role attributes by reflection; they are not a substitute for HTTP requests against a running API host.

Inbound hardening is also verified by the consolidated CI run: cargo referenced by holds, discrepancies, documents, inventory counts or picking tasks is protected from deletion; reassignment is blocked when picking history exists; and identifying/quantity/weight/volume fields are frozen once operational records (including inspections and holds) exist. A regression test confirms held cargo cannot be deleted, moved to another shipment or have its quantity changed. The consolidated run passed all 39 tests.

The unused public WeatherForecast sample controller and model were removed so the API no longer exposes an unrelated unprotected template endpoint.

These tests run on SQLite and do not replace MySQL integration, real API-host authorization tests or production acceptance. Overall source-code progress remains an implementation-breadth estimate, not a verified completion score. Remaining work includes MySQL integration/concurrency, API-host authorization, full partial-receipt rules, object-storage integration and real AI inference.


The API-host authorization test suite is now verified in CI on commit `6e974ce9`: the API builds successfully, the frontend build succeeds, and all **47 tests pass** (0 failed, 0 skipped). Four HTTP-level checks now exercise anonymous denial (401), CUSTOMER denial from operational APIs (403), STAFF access reaching inventory controller validation (400 for intentionally invalid date range), and MANAGER denial from ADMIN-only audit API (403). The API test host uses an isolated `Testing` environment with test-only fallback configuration; normal environments still require explicit database and JWT configuration. MySQL integration and concurrency remain unverified.


MySQL 8 integration runs in GitHub Actions against a dedicated disposable service database. The initial migration test passed on commit `7955b54b`. The strengthened integration test passed on commit `437583ff`: it verifies both migrations on a fresh database, exact ordered columns and `NON_UNIQUE = 0` for the `InventoryCounts.CountCode` and `InventoryCountDetails(InventoryCountId, CargoId, LocationId)` indexes, actual rejection of duplicate CountCode and duplicate cargo/location lines by MySQL, and idempotence of a second migration pass. The same CI run passed frontend build, backend build, all **47 SQLite/API tests** and **1 MySQL integration test** (0 failed, 0 skipped). This confirms database-level uniqueness and migration behavior on MySQL 8; concurrent stock-write safety under simultaneous multi-connection load remains unverified.


The latest MySQL 8 integration run for commit `ab287875` passed frontend build, backend build, all **47 SQLite/API tests** and **2 MySQL integration tests** (0 failed, 0 skipped). In addition to the migration/unique-index checks above, the new two-connection picking test starts two simultaneous reservations of 6 units against 10 available units. Exactly one reservation succeeds; the persisted balance remains 10 on hand, 6 reserved and 4 available, with exactly one picking task. This is focused concurrency evidence for picking reservations on MySQL 8, not a general load test or proof that every stock-writing path is race-free.

A non-functional test cleanup also replaces a filtered LINQ call to `Assert.Single` with xUnit's predicate overload to remove analyzer warning xUnit2031.


**Status clarification (2026-12-12):** Earlier entries in this document describe the state at their respective commits. The latest evidence supersedes earlier notes that MySQL integration or concurrent picking behavior was unverified: commit `ab287875` passed 2 MySQL integration tests, including the focused simultaneous-picking reservation test. The source-code estimate remains 57%; this test increases verification confidence, not implementation breadth.


## AI inference implementation update (2026-12-12)

A pluggable local Ollama HTTP integration has been added to the AI module. The API exposes `POST /api/ai/requests/{id}/run`; requests transition from Pending/Failed to Running and then Completed/Failed. Successful model output is persisted as an AIResult, while failures are stored on the request. The frontend now exposes a **Chạy AI** action. Configure `AI:Ollama:BaseUrl` through User Secrets/environment variables and set each request's ModelName to an installed Ollama model. This is implementation work, not yet verified against a live Ollama instance; model quality, structured outputs and the end-to-end AI workflow remain acceptance work.


## Document file storage implementation update (2026-12-12)

The Documents module now supports authenticated multipart upload and download. Files are stored outside the web root under a generated per-document directory and random filename; the database stores the relative storage key, original filename, content type, size and uploader. Upload is limited to 20 MB and a defined extension allowlist. Every upload creates the next document version and returns the document to Pending verification. The default local root is `App_Data/documents` under the API runtime directory; `Documents:StorageRoot` can override it. The storage directory is excluded from Git. This implementation is local-disk storage, not object storage; multi-instance deployments require a shared storage backend and backup policy. It has not yet been build- or integration-tested.


## Billing pricing update (2026-12-12)

Charge creation now applies the latest active, effective general service rate when the operator leaves unit price blank; otherwise it preserves the explicit manual price. If no general rate applies, the service default price is used. The selected rate's currency is carried into the charge, and invoice UI choices are scoped to pending charges for the selected customer. Customer-tier-specific rates are not auto-selected because the current Customer entity has no tier/classification field. This implementation has not yet been build- or integration-tested.


## Invoice detail and reconciliation view (2026-12-12)

Billing now exposes `GET /api/billing/invoices/{invoiceId}` with invoice header, line snapshots joined to service/charge labels, and recorded payment history. The invoice list includes a detail dialog for line items and payment reconciliation. Missing invoice IDs return 404. This code has not yet been build- or integration-tested.

## Inbound container identity protection (2026-12-12)

Container number, type and maximum weight can no longer be changed after an inbound receipt references the container. Seal number, operational status and arrival date remain editable because they can legitimately change during operations. A regression test verifies that attempted identity changes are rejected without altering the stored container and that an operational seal/status update remains allowed. The new test is committed but awaits CI execution.

## Inbound bill-of-lading history protection (2026-12-12)

After an inbound receipt exists for a shipment, the bill of lading's number and shipment association can no longer be changed. Bill-of-lading deletion is also blocked once the shipment has receipts, cargo, service charges, or shipment documents. Regression tests cover attempted identity changes and deletion after receipt creation. These changes are committed and await CI results.


---

## Chu kỳ 02 – OpenAI-ready OCR, schema và bàn giao liên tục

**Ngày:** 12/12/2026 (UTC+7)  
**Mục tiêu:** đưa OCR chứng từ CFS/LCL sang kiến trúc kết hợp PaddleOCR + rule fallback + OpenAI tùy chọn; bảo đảm khi chat bị gián đoạn AI khác có thể tiếp tục mà không mất bối cảnh.

### Đã triển khai
- PaddleOCR tiếp tục đọc PDF/ảnh và tạo OCR text.
- Rule-based extraction được giữ làm fallback khi thiếu `OPENAI_API_KEY` hoặc OpenAI gặp lỗi.
- Thêm provider OpenAI tùy chọn tại `ai-services/document-ocr/ocr_ai.py`.
- Cấu hình bằng secret môi trường `OPENAI_API_KEY`; `OPENAI_MODEL` có thể thay đổi, mặc định code hiện tại là `gpt-4.1-mini`.
- Structured output dùng strict JSON Schema; validate bằng Pydantic trước khi trả về.
- Trường hiện tại: B/L number, container numbers, shipper, consignee, package count, gross/net weight, volume và confidence theo field.
- Giữ human review bắt buộc; AI không tự tạo Shipment/Cargo/Receipt hoặc ghi tồn kho.
- UI hiển thị provider/model, confidence và cảnh báo khi fallback.
- Sửa JSX warning map sau khi CI phát hiện lỗi frontend; source fix commit `ecc35d319c840d817a3505a3c4213a99c7d57c36`.
- Không đưa API key vào Git, frontend, appsettings hoặc log.

### Bằng chứng kiểm thử
- CI #517: https://github.com/kimkhanhduy28/UI-SmartCFS/actions/runs/48897809226
- CI #518: https://github.com/kimkhanhduy28/UI-SmartCFS/actions/runs/48897814240
- Python OCR: 12/12 tests SUCCESS ở cả hai run.
- React frontend build: SUCCESS ở cả hai run.
- CI #517: .NET restore và build SUCCESS; .NET test đang chạy ở lần kiểm tra gần nhất; MySQL migration integration chưa bắt đầu.
- CI #518: backend build đang chạy ở lần kiểm tra gần nhất.
- OpenAI API thật chưa được gọi vì chưa có secret trong CI/runtime.
- Chưa đánh giá accuracy trên bộ chứng từ CFS/LCL có ground-truth.

### Việc còn mở
1. Poll CI #517/#518 tới kết quả cuối, đặc biệt .NET test và MySQL migration integration.
2. Kiểm thử endpoint với PDF scan, ảnh chụp, multi-page, file hỏng, ảnh xoay và OCR text rỗng.
3. Kiểm tra toàn luồng Python → .NET AIRequest/AIResult → UI/history.
4. OCR text hiện giới hạn 50.000 ký tự; thiết kế page-aware/chunked extraction để không mất nội dung cuối tài liệu.
5. Bổ sung schema theo chứng từ thực tế: marks & numbers, commodity, seal, package type, dimensions, notify party, vessel/voyage, POL/POD, ETD/ETA.
6. Chuẩn bị chứng từ CFS/LCL đã ẩn dữ liệu nhạy cảm cùng ground-truth để đo OCR/field extraction.
7. Khi key được cấu hình an toàn, kiểm tra OpenAI thật: auth, timeout, rate limit, refusal/empty/malformed output, outage và retry policy.
8. Model tự khai confidence chưa được calibration; không coi là xác suất thống kê đã kiểm chứng.

### Bước tiếp theo theo thứ tự
1. Hoàn tất CI #517/#518 và sửa mọi lỗi.
2. Test endpoint OCR và đường đi Python → .NET → UI bằng fixtures.
3. Thiết kế page-aware/chunked extraction + schema versioning.
4. Mở rộng field schema theo từng loại chứng từ CFS/LCL.
5. Chỉ sau đó cấu hình secret OpenAI và chạy integration test có kiểm soát.

### Handoff / quy tắc chu kỳ từ nay
- Mỗi chu kỳ phải ghi ngày, mục tiêu, files/commits, bằng chứng build/test/CI, việc còn mở và bước tiếp theo.
- Không ghi "pass" nếu chưa có log/run kết thúc thành công; tách rõ code/build/test/real-document acceptance.
- Sau mỗi nhóm việc đáng kể hoặc trước nguy cơ gián đoạn, cập nhật cả `docs/PROJECT_PROGRESS.md` và `docs/CONTINUATION_NOTES.md`.
- AI tiếp quản phải đọc hai file, fetch HEAD/PR thật và poll CI mới nhất trước khi thay đổi code.
- Giữ PR #3 Open + Draft; không merge hoặc đổi trạng thái khi chưa được yêu cầu.


### Bổ sung trong Chu kỳ 02 – kiểm thử provider fallback (12/12/2026)

- Tách orchestration OpenAI/fallback thành `extract_with_fallback` trong `ocr_ai.py`, để kiểm thử độc lập và bảo đảm rule-based extraction luôn sẵn sàng.
- `app.py` dùng hàm chung này thay vì tự điều phối provider trong endpoint.
- Bổ sung 3 async tests:
  1. Không có key: dùng rules và không gọi OpenAI.
  2. OpenAI timeout: giữ kết quả rules, warning chỉ nêu loại exception, không leak exception message.
  3. OpenAI thành công: trả kết quả AI đã validate, provider/model chính xác.
- Commits: `ea84b48` (provider helper), `808621c` (app integration), `c4584e2` (tests).
- Trạng thái xác minh: chưa có CI run gắn với HEAD `c4584e25db7b59efb376d023f32f6c0e5525a012` tại lần kiểm tra. Không ghi nhận các test mới là pass trước khi CI chạy.
- Bước tiếp: xác nhận workflow run mới; nếu chưa được trigger thì kiểm tra trigger/branch và kích hoạt lại theo cơ chế GitHub Actions được phép. Sau đó tiếp tục endpoint-level tests.


### Bổ sung xác minh và trạng thái bàn giao sau provider fallback

- Chu kỳ 02 có thêm source commits `ea84b48`, `808621c`, `c4584e2`, `8807e9d`: tách fallback orchestration, nối endpoint sang helper và thêm 3 async tests cho no-key, OpenAI timeout, OpenAI success.
- HEAD hiện tại lúc cập nhật: `8807e9d06079bf4bdf03dc447aba6d64481e07a9`.
- Các CI đã pass nhưng chạy trên commit cũ hơn phần provider fallback:
  - CI #520 (run `48897955443`, commit `f2ed6ffc`): React, .NET build/test/MySQL và Python OCR đều SUCCESS.
  - CI #517/#518 (runs `48897809226` / `48897814240`): React, .NET/MySQL và Python OCR 12/12 đều SUCCESS trên source trước phần tách fallback.
- CI #522 (run `48898102694`, commit `531ebb4`) và #524 (run `48898133743`, commit `31bf4ee`) là các commit tài liệu trước provider fallback. #524 frontend + Python 12 tests SUCCESS; backend còn chạy ở lần poll gần nhất.
- **Quan trọng:** chưa có CI run gắn với HEAD `8807e9d`; do đó 3 async tests mới và endpoint refactor chưa được CI xác nhận. Không dùng #520/#522/#524 để khẳng định code mới đã pass.
- Cần trigger/xác nhận CI trên HEAD mới nhất hoặc kiểm tra vì sao commit source mới chưa có workflow run. Sau khi có run mới, xác nhận Python test count tăng từ 12 lên 15, cùng React, .NET, MySQL.


### Trạng thái CI mới nhất sau khi thêm async fallback tests

- Source code tip cần kiểm chứng: `8807e9d06079bf4bdf03dc447aba6d64481e07a9`; tài liệu handoff được cập nhật sau đó ở `6e34dbb` và `991c660`.
- Không có workflow run/status check được trả về cho source HEAD `8807e9d` hoặc các commit tài liệu sau đó tại lần kiểm tra. Vì vậy 3 async fallback tests mới vẫn **chưa được CI chạy**.
- CI #524 (run `48898133743`, commit `31bf4ee`, trước source fallback changes): React SUCCESS; Python OCR SUCCESS (12 tests); .NET restore/build SUCCESS, .NET Test đang chạy, MySQL migration chưa bắt đầu ở lần poll gần nhất.
- CI #522 (run `48898102694`, commit `531ebb4`, trước source fallback changes): React + Python SUCCESS; backend đang chạy ở lần poll gần nhất.
- CI #520 (run `48897955443`, commit `f2ed6fc`, trước source fallback changes): cả React, .NET build/test/MySQL và Python OCR SUCCESS.
- **Không lấy CI #520/#522/#524 làm bằng chứng cho commits `ea84b48`–`8807e9d`.** Cần trigger CI đúng HEAD và xác nhận test count 15.


### Kết quả cuối CI #533 – source fallback tests đã được xác nhận

- Run: https://github.com/kimkhanhduy28/UI-SmartCFS/actions/runs/48898262658
- Commit được kiểm tra: `8807e9d06079bf4bdf03dc447aba6d64481e07a9`.
- React frontend: SUCCESS.
- Python OCR: SUCCESS, **15/15 tests**. Log xác nhận ba test mới:
  - `test_missing_key_uses_rules_without_calling_openai`
  - `test_openai_success_returns_validated_ai_extraction`
  - `test_openai_timeout_preserves_rule_result_and_safe_warning`
- .NET backend: Restore, Build, Test và MySQL migration integration đều SUCCESS.
- Như vậy provider fallback refactor và 3 async tests đã được CI xác nhận trên source HEAD `8807e9d`. Các commit sau đó chỉ cập nhật tài liệu bàn giao.
- OpenAI API call thật và OCR accuracy trên chứng từ CFS/LCL thực tế vẫn chưa được kiểm chứng.


## Chu kỳ 03 – OCR endpoint integration tests và xử lý tài liệu nhiều trang

**Ngày:** 12/12/2026 (UTC+7)  
**Mục tiêu:** chuyển kiểm thử OCR từ helper/schema sang HTTP endpoint thực tế; xử lý TIFF nhiều frame và tệp lỗi an toàn.

### Thay đổi đã commit
- `ai-services/document-ocr/app.py`:
  - Chuyển import PaddleOCR vào `get_engine()` để API có thể được import/test trong môi trường CI nhẹ; runtime PaddleOCR chỉ nạp khi có request OCR.
  - TIFF nhiều frame được xử lý từng frame, giới hạn tối đa 15 frame tương tự PDF.
  - Ảnh hỏng/không nhận dạng được trả HTTP 422 thay vì lỗi 500 không rõ nguyên nhân.
  - PDF hỏng được chuyển thành HTTP 422.
- Thêm `tests/test_ocr_api.py`: test HTTP endpoint với TestClient và OCR engine giả lập; bao phủ PDF nhiều trang, TIFF nhiều frame, ảnh đơn, ảnh/PDF hỏng, extension không hỗ trợ và upload rỗng.
- `.github/workflows/ci.yml`: cài dependencies nhẹ cần cho API tests (FastAPI, Pillow, PyMuPDF, multipart, httpx); không cài PaddleOCR nặng vào CI.
- Commits:
  - `a338af9d1694f76dced927ae307f595c05759ea8` – lazy-load PaddleOCR, TIFF multi-frame và file validation.
  - `0dd9d1d905e1869a8eed78bd6e88916ad3be5cb8` – CI dependencies.
  - `8e3ec7257ea7fbb0038528e57388bf7e7d464d26` – endpoint test suite.
  - `d067908d131f5d425733ed9c6e624487327f9a7f` – sửa fixture test gọi đúng `local_extraction` từ module `ocr_ai`.

### Bằng chứng CI
- CI #547, run `48898593113`, commit `748ad406`: frontend, .NET build/test/MySQL integration và Python helper tests đều SUCCESS; đây là baseline trước endpoint test suite.
- CI #550, run `48899033857`, commit `8e3ec725`: compile và dependency installation SUCCESS; 7 endpoint tests lỗi do test fixture gọi nhầm `local_extraction` qua module `app`. Đã sửa trong commit `d067908`; **chưa có CI run xác nhận bản sửa tại thời điểm ghi log này**.
- Không coi endpoint suite là pass cho đến khi CI chạy lại trên HEAD mới.

### Còn mở – làm theo thứ tự
1. Xác nhận CI trên HEAD `d067908d131f5d425733ed9c6e624487327f9a7f`; sửa mọi lỗi test còn lại.
2. Thêm test giới hạn 15 trang/frame và OCR rỗng; sau đó kiểm tra OpenAI input truncation/chunk strategy.
3. Kiểm thử mapping Python response → .NET AIRequest/AIResult → OCR history/review UI, đặc biệt response HTTP lỗi, timeout và provider/model/warnings.
4. Kiểm thử bằng chứng từ CFS/LCL đã ẩn danh; ghi accuracy/field-level precision-recall khi có ground truth.
5. Tiếp tục inbound/traceability acceptance và storage/finance/deployment; không dừng ở việc chỉ tăng số test OCR.

**Tiến độ tổng thể:** giữ mốc nguồn-code 57% làm baseline tạm thời. Chu kỳ này chưa tự ý thay đổi %; chỉ cập nhật sau audit trọng số toàn repo. Đây không phải mức nghiệm thu hoặc production readiness.


## Chu kỳ 03 – chốt CI và giảm vòng lặp kiểm tra (12/12/2026 UTC+7)

### Bằng chứng đã hoàn tất
- CI #552 – run `48899096568`, source commit `d067908d131f5d425733ed9c6e624487327f9a7f`: **cả 3 jobs SUCCESS**.
  - React frontend build: SUCCESS.
  - Python OCR: **22 tests PASS**, gồm 7 endpoint tests và 15 helper/provider tests.
  - .NET restore/build/test và MySQL migration integration: SUCCESS.
- Link: https://github.com/kimkhanhduy28/UI-SmartCFS/actions/runs/48899096568
- Đây là bằng chứng cho source tại `d067908`; không tự động áp kết quả này cho commit source mới hơn.

### Bổ sung test sau CI #552
- Commit `151f5abd673916e2f70172e0d0110ff4f980bda4`: thêm 3 test endpoint:
  - PDF vượt 15 trang bị từ chối trước khi gọi OCR.
  - TIFF vượt 15 frame bị từ chối trước khi gọi OCR.
  - Ảnh không có text OCR trả HTTP 422.
- Các test này chưa có CI run xác nhận tại thời điểm ghi log; không tuyên bố pass. Chỉ cần xác nhận một lần trên commit mới, không chạy lặp lại test cũ nếu không có source change ảnh hưởng.

### Quy tắc chống lặp kiểm tra – yêu cầu vận hành từ user
1. Duy trì một bảng bằng chứng: hạng mục, commit SHA, CI run ID, job/test count, kết quả, phạm vi source được kiểm tra.
2. Không chạy lại test/CI đã pass nếu source liên quan không thay đổi. Khi thay đổi test-only, ưu tiên Python OCR job; khi thay đổi React-only, ưu tiên frontend; khi thay đổi .NET-only, ưu tiên .NET + MySQL nếu migration/DB bị ảnh hưởng.
3. Chạy full CI khi có thay đổi cross-module, shared contract, dependencies, workflow, migration hoặc tích hợp end-to-end; không chạy full suite chỉ để kiểm tra lại trạng thái.
4. Khi workflow chưa trigger, kiểm tra đúng SHA/event một lần, ghi rõ thiếu bằng chứng và xử lý trigger; không liên tục poll những SHA cũ hay diễn giải một run cũ thành kết quả mới.
5. Trước khi dừng, cập nhật cả progress và continuation notes; ghi rõ HEAD mới nhất và test nào cần chạy tiếp. Khi quay lại, đọc hai file, kiểm tra HEAD và chỉ xử lý việc chưa có bằng chứng.
6. Mỗi nhóm nghiệp vụ có Definition of Done riêng. Đạt DoD và có bằng chứng thì đóng hạng mục, không mở lại chỉ vì bắt đầu chu kỳ/chat mới.

### Trạng thái
- PR #3: Open + Draft, chưa merge.
- HEAD tại lần cập nhật này: `151f5abd673916e2f70172e0d0110ff4f980bda4`.
- PR mergeable: true tại lần kiểm tra gần nhất.
- Việc kế tiếp: xác nhận 3 test giới hạn trang/TIFF và OCR rỗng trên HEAD mới; sau đó chuyển trọng tâm sang kiểm thử hợp đồng Python → .NET → UI, không lặp lại các test đã pass ở CI #552 nếu không có thay đổi ảnh hưởng.


## Chu kỳ 03 – cảnh báo cắt ngắn OCR và trạng thái bàn giao (12/12/2026)

### Source changes
- `ai-services/document-ocr/tests/test_ocr_api.py`, commit `151f5abd673916e2f70172e0d0110ff4f980bda4`: bổ sung kiểm thử giới hạn 15 trang PDF, 15 frame TIFF và OCR không có text.
- `ai-services/document-ocr/app.py`, commit `f5ee7f627b7b89b3ecfffefe920bbdf88f0578da`: phát hiện khi OCR text vượt 50.000 ký tự và thêm warning thay vì âm thầm trả nội dung bị cắt.
- `ai-services/document-ocr/ocr_schema.py`, commit `1b8a347aadc4d791b59025c8ce272e80727bb31f`: thêm `fullTextTruncated` vào response contract.
- `ai-services/document-ocr/tests/test_ocr_api.py`, commit `b10056ba08470ede102c388118eda681cf98d092`: thêm test long OCR text, xác nhận output được giới hạn 50.000 ký tự và có warning.
- `frontend/victor-smart-cfs/src/modules/documents/DocumentOcrPanel.tsx`, commit `075db1ab4e36160762446694e1d354c6ef11dab1`: UI thể hiện rõ nội dung OCR đã bị cắt giới hạn.
- HEAD source hiện tại: `075db1ab4e36160762446694e1d354c6ef11dab1`.

### Kiểm thử – tuyệt đối không overclaim
- CI #552 / run `48899096568` trên `d067908`: React SUCCESS, Python 22/22 PASS, .NET build/test + MySQL migration SUCCESS.
- CI #552 không bao gồm commit `151f5ab` hoặc các thay đổi cắt ngắn OCR sau đó.
- Tại lần kiểm tra cuối, chưa có workflow run/status được trả về cho HEAD `075db1a`. Vì vậy 4 test mới sau #552 và frontend thay đổi metadata chưa được CI xác nhận.
- Không lặp lại #552 hoặc báo source mới đã pass. Cần trigger/kiểm chứng một run mới trên source HEAD; nếu hệ thống GitHub connector không thể dispatch workflow thì ghi rõ cần workflow run từ push/PR thay vì poll các SHA cũ.

### Hành động tiếp theo
1. Chạy xác nhận mới cho source HEAD `075db1a` (full CI vì thay đổi Python contract + React UI).
2. Sau khi pass, chốt OCR endpoint contract; chuyển sang kiểm thử đầu-cuối lịch sử OCR/review/reconciliation/inbound draft.
3. Sau đó chuyển sang các hạng mục còn lại trong phạm vi dự án, không tiếp tục chỉnh OCR nhỏ lẻ trừ khi phát hiện lỗi thực tế.


### CI #565 – xác nhận source OCR mới nhất (đang chạy tại thời điểm ghi nhận)
- Run: https://github.com/kimkhanhduy28/UI-SmartCFS/actions/runs/48899546344
- Source commit được kiểm tra: `5d332ff363fac64fc8df6fad8b6dea5436c3e3e5` (bao gồm source OCR tại `075db1a` và hai file nhật ký cập nhật).
- React frontend: SUCCESS.
- Python OCR: SUCCESS, **26/26 tests**; log xác nhận test giới hạn trang PDF/TIFF, blank OCR và long text truncation đều pass.
- .NET backend: Restore SUCCESS; Build đang chạy; Test và MySQL migration chưa bắt đầu tại thời điểm ghi nhận.
- Có thêm run #568 được GitHub báo trên cùng SHA; không theo dõi song song để tránh lặp poll. Dùng run #565 làm run chính cho lần xác minh này.
- Không được kết luận full CI pass cho tới khi job .NET kết thúc. Nếu phiên bị ngắt, chỉ tiếp tục poll run #565, không khởi chạy lại toàn bộ CI.


## Checkpoint tiếp quản – CI #565 hoàn tất (12/12/2026 UTC+7)

- CI run: [#565](https://github.com/kimkhanhduy28/UI-SmartCFS/actions/runs/48899546344), run ID `48899546344`.
- Source SHA được CI kiểm chứng: `5d332ff363fac64fc8df6fad8b6dea5436c3e3e5`.
- Kết quả cuối: React frontend PASS; Python OCR **26/26 tests PASS**; .NET Restore PASS, Build PASS, Test PASS; MySQL migration integration PASS.
- Đây là bằng chứng cho source SHA nêu trên. PR #3 HEAD tại checkpoint: `79bcb3cc4311a95bcbfcdfe9dae0f839e68293e2`; các commit docs-only sau source SHA không thay đổi phạm vi source đã kiểm thử.
- PR #3: Open, Draft, mergeable=true, merged=false. Không merge và không bỏ Draft.
- Không chạy lại CI #565 hoặc các test tương ứng khi source trong phạm vi không đổi.
- Quy tắc checkpoint bổ sung theo yêu cầu user: sau mỗi **2–3 bước công việc có ý nghĩa**, cập nhật cả `docs/PROJECT_PROGRESS.md` và `docs/CONTINUATION_NOTES.md`; luôn cập nhật trước khi dừng phiên. Mỗi checkpoint ghi HEAD/source SHA, việc vừa làm, CI/test evidence, trạng thái chưa xong và bước kế tiếp.
- Bước tiếp theo: kiểm tra tích hợp OCR Python → .NET DocumentOcrController/AIRequest/AIResult → history/review/reconciliation/inbound draft. Chỉ đọc và truy vết code trước; chưa thay đổi source cho đến khi xác định rõ contract gap.


## Checkpoint – sửa contract review OCR containerNumbers (12/12/2026 UTC+7)

- Phát hiện: UI biểu diễn `containerNumbers` dạng chuỗi phân tách bằng dấu phẩy; endpoint review trước đây ghi chuỗi vào JSON. Reconciliation và inbound-draft chỉ đọc mảng JSON nên container đã rà soát có thể biến mất khỏi bước đối chiếu/lập phiếu.
- Đã sửa: `OcrReviewFieldNormalizer` chuyển giá trị containerNumbers thành mảng JSON, hỗ trợ dấu phẩy/chấm phẩy/xuống dòng, trim và loại trùng không phân biệt hoa thường; các field scalar vẫn là string.
- Đã thêm 3 tests: container list giữ kiểu array và loại trùng; scalar giữ string; list rỗng vẫn là array rỗng.
- Source commits liên quan: controller `a07dc17c8fedef86357b0abf40d22333c2395863`; helper cuối `e2ecc88a1f0e10ae5fc675b37fbccdfdd3297c6d`; test cuối `6016b4f0655a262a170cfaabd849db60e329f83a`. CI phải đánh giá source commit cuối này.
- CI #575 / run `48900426146`: đã được trigger trên commit `6016b4f0655a262a170cfaabd849db60e329f83a`. Lần poll đầu: Python, .NET và React đều in_progress; Python đang cài Pydantic, .NET đang khởi tạo container, React đang cài dependencies. Chưa có kết quả PASS/FAIL.
- CI #565 vẫn là bằng chứng PASS trước thay đổi contract; không thay thế CI #575.
- PR #3 vẫn Open + Draft, chưa merge. Không merge hoặc bỏ Draft.
- Bước tiếp theo: chỉ poll run #575 đến kết quả cuối; nếu .NET fail, xem đúng job/step/log rồi sửa lỗi thực tế. Sau CI, bổ sung endpoint-level tests cho review → reconciliation → inbound draft và kiểm tra history mapping; không lặp test Python/React cũ nếu không đổi source tương ứng.
- Quy tắc checkpoint: cập nhật cả hai file sau 2–3 bước công việc có ý nghĩa và trước khi dừng phiên.


## Checkpoint – cập nhật tiến trình CI #575 (12/12/2026 UTC+7)

- Source đang được kiểm chứng: `6016b4f0655a262a170cfaabd849db60e329f83a`; PR HEAD trước checkpoint docs: `9b5e3062d25fc226cc9f73d0b1763506942249e6`.
- Run #575 / `48900426146`: Python OCR job SUCCESS; React frontend job SUCCESS; .NET backend job đang chạy ở bước Build (Restore đã hoàn tất); .NET Test và MySQL migration integration chưa bắt đầu tại lần kiểm tra này.
- Chưa kết luận CI tổng thể. Chỉ tiếp tục theo dõi run #575; không tạo run khác và không chạy lại test đã PASS.
- Rà soát nhanh `InboundService.CreateReceiptAsync`: endpoint draft OCR tạo receipt theo quy tắc đang dùng là chỉ yêu cầu shipment/container tồn tại, mã receipt hợp lệ và không trùng; draft OCR tạo mã `OCR-{requestId:N}` và status Pending. Không ghi tồn kho; physical inspection/putaway vẫn là bước riêng.
- Bước tiếp theo: đợi .NET Build/Test/MySQL của run #575 hoàn tất. Sau đó ưu tiên test tích hợp thực tế cho review → reconciliation → inbound draft và bảo đảm AIResult history/status mapping đúng.


## Checkpoint – CI #575 PASS toàn bộ, xác nhận log chi tiết (12/12/2026 UTC+7)

- Run #575: `48900426146`, kết quả workflow completed/success trên source SHA `6016b4f0655a262a170cfaabd849db60e329f83a`.
- Bằng chứng job logs: Python OCR `Ran 26 tests`; React `npm run build` chạy TypeScript `tsc -b` + Vite production build thành công; .NET build `Build succeeded`, `0 Error(s)`; .NET unit tests **89 passed, 0 failed, 0 skipped**; MySQL integration **3 passed, 0 failed, 0 skipped**.
- Tổng hợp test có số đếm: Python 26 + .NET 89 + MySQL integration 3 = **118 tests PASS**; React là build check, không cộng vào test count.
- Cảnh báo không làm fail: nullable warning CS8604 ở hai vị trí trong `MySqlMigrationTests.cs`; Node.js 20 deprecation từ GitHub Actions; Vite chunk-size warning; Node punycode/url deprecation. Theo dõi riêng, không thay đổi phạm vi OCR.
- Sửa contract containerNumbers (UI string → JSON array) đã được CI xác nhận trên SHA `6016b4f...`; không chạy lại CI #575 khi source không đổi.
- Rà soát UI: lịch sử hiển thị `result.status ?? request.status`, vì vậy request vẫn Completed nhưng AIResult chuyển Reviewed được thể hiện đúng; luồng UI tải history và lấy requestId từ request Completed có outputData.
- Rà soát endpoint: history gắn theo documentId trong AIRequest.InputData; review kiểm tra document ownership; reconciliation yêu cầu review Reviewed; inbound draft yêu cầu reviewed output, B/L match shipment, container thuộc danh sách OCR và idempotency theo `OCR-{requestId:N}`; draft status Pending và không tự ghi inventory.
- Hạng mục còn thiếu: endpoint-level automated tests xuyên review → reconciliation → inbound draft và lỗi/timeout/provider response; chưa có bằng chứng E2E cho cả luồng này. Không đánh dấu DoD tích hợp OCR cho tới khi có test.
- PR #3 vẫn Open + Draft, merged=false; không merge hoặc bỏ Draft. HEAD cần lấy lại khi tiếp tục, vì docs checkpoint có thể tạo commit mới.
- Bước tiếp theo: bổ sung test controller/integration cho review/reconciliation/draft với dữ liệu SQLite hoặc MySQL test fixture hiện có; kiểm tra AIRequest/AIResult history mapping và failure/timeout mapping. Không chạy lại 26 Python hoặc React build nếu không đổi các module đó.
- Quy tắc bàn giao: sau mỗi 2–3 bước có ý nghĩa và trước khi dừng, cập nhật đồng thời hai file tiến độ.


## Checkpoint – thêm controller workflow tests cho OCR (12/12/2026 UTC+7)

- Đã thêm `tests/UI.SmartCFS.Tests/DocumentOcrWorkflowTests.cs` để kiểm tra trực tiếp controller với SQLite in-memory và stub document service/storage.
- 3 scenario mới: (1) review lưu containerNumbers dạng JSON array và history trả request Completed + AIResult Reviewed; (2) reconciliation bị chặn trước review, sau review đọc đúng danh sách container; (3) inbound draft tạo phiếu Pending, retry idempotent chỉ có một receipt và không phát sinh InventoryBalance/InventoryMovement.
- Commits: file test `035125f641eb292ea40204eaa8b36ddc8f8070b0`; bổ sung using JsonNode `7ef55fd15c4a6a3c96f2355f6525135a9a58c5b2`.
- CI #579 / run `48901004316` đã trigger trên source SHA `7ef55fd15c4a6a3c96f2355f6525135a9a58c5b2`. Lần poll đầu: Python OCR PASS; React đang Build; .NET đang Initialize containers. Chưa có kết luận cho .NET Build/Test hoặc frontend.
- CI #575 trên source trước đó đã PASS: Python 26, .NET 89, MySQL integration 3; React production build PASS. Không dùng #575 để xác nhận test mới.
- Bước tiếp theo: theo dõi riêng run #579; nếu compile/test fail, lấy log lỗi cụ thể rồi sửa. Không chạy lại Python nếu source Python không đổi.
- PR #3 vẫn Open + Draft, merged=false; không merge hoặc bỏ Draft.
- Checkpoint tiếp theo sau khi có kết quả cuối CI #579 hoặc sau 2–3 bước công việc có ý nghĩa; luôn cập nhật cả hai file trước khi dừng.


## Checkpoint – CI #579 đang ở .NET Build (12/12/2026 UTC+7)

- Run #579 / `48901004316`, source test commit `7ef55fd15c4a6a3c96f2355f6525135a9a58c5b2`.
- Lần poll mới nhất: Python OCR job SUCCESS; React frontend job SUCCESS; .NET backend job IN_PROGRESS tại step `Build`. Restore đã qua. .NET Test và MySQL integration chưa chạy/chưa có kết quả.
- Không có log job hoàn tất để đọc cho .NET tại checkpoint này; chưa kết luận test mới pass/fail. Chỉ theo dõi run #579, không tạo run khác.
- PR #3 HEAD hiện là docs-only commit `eb1cbd97457fc7766c27a5aab68de48bbc91c31f`; source tests được CI #579 kiểm chứng vẫn là `7ef55fd...`. PR Open + Draft, chưa merge.
- Bước tiếp theo khi tiếp quản: poll run #579; sau khi .NET Build xong xem Test và MySQL integration. Nếu compile/test lỗi, đọc log job rồi sửa đúng lỗi. Nếu PASS, ghi test count từ logs và tiếp tục đóng DoD OCR integration.


## Checkpoint – CI #579 phát hiện và sửa assertion history OCR (12/12/2026 UTC+7)

- CI #579 / run `48901004316` xác minh source `7ef55fd15c4a6a3c96f2355f6525135a9a58c5b2`: React PASS; Python OCR PASS; .NET Build PASS (0 warning, 0 error); .NET tests **91 passed, 1 failed / 92 total**; MySQL migration integration bị skip do .NET test fail.
- Failure duy nhất: `DocumentOcrWorkflowTests.ReviewPersistsContainerArrayAndHistoryShowsReviewedResult`, `KeyNotFoundException` khi đọc JSON property ở assertion history. Build thành công, lỗi nằm trong test serialization/assertion, chưa phải bằng chứng lỗi nghiệp vụ.
- Nguyên nhân: test serialize anonymous history payload bằng JSON serializer mặc định (giữ PascalCase), trong khi API JSON dùng Web defaults (camelCase). Đã sửa test dùng `new JsonSerializerOptions(JsonSerializerDefaults.Web)` để mô phỏng serialization của ASP.NET Core.
- Fix commit: `2a9be80bb878e3c1dace011931a955ac823dcfa2` (test-only). Tra cứu workflow runs theo SHA mới ở cả push và pull_request chưa trả run; chưa có bằng chứng CI mới đã trigger. Không dùng CI #579 để xác nhận fix.
- Không chạy lại React/Python thủ công: source tương ứng không đổi. Khi workflow cho SHA fix xuất hiện, chỉ cần theo dõi job liên quan và MySQL integration (sẽ được chạy sau khi .NET tests pass).
- PR #3 cần giữ Open + Draft, chưa merge. Bước kế tiếp: xác nhận workflow run cho commit fix; nếu không trigger, kiểm tra event/PR head một lần rồi xử lý nguyên nhân, không poll các run cũ.


## Bổ sung – CI #582 cho assertion fix (12/12/2026 UTC+7)

- Fix test đã được CI trigger: run #582 / `48901451705`, pull_request event, PR HEAD lúc kiểm tra `4dc52417c33f7c1540c3002e69345cf8d99c9a03` (source fix `2a9be80bb878e3c1dace011931a955ac823dcfa2` cộng checkpoint docs).
- Trạng thái job lần kiểm tra: Python OCR job SUCCESS; React đang Build; .NET backend đang Initialize containers, các bước Restore/Build/Test/MySQL pending. Chưa kết luận workflow.
- Chỉ theo dõi run #582; không chạy lại riêng Python/React và không dùng run #579 để xác nhận fix.


## Checkpoint – CI #582 PASS và bổ sung test timeout/unavailable cho OCR (12/12/2026 UTC+7)

- CI #582 / run `48901451705` hoàn tất SUCCESS: React production build PASS; Python OCR **26/26**; .NET Build PASS (0 warning, 0 error); .NET unit tests **92/92**; MySQL migration integration **3/3**. Test fix camelCase history đã được xác nhận. CI #579 fail trước đó không còn là trạng thái mới nhất.
- Audit `DocumentOcrController.SendToOcrAsync`: lỗi kết nối HTTP được map 503 + AIRequest Failed/ErrorMessage/CompletedAt; timeout (khi request token không bị cancel) được map 504 và cập nhật AIRequest Failed; HTTP lỗi từ OCR service được trả nguyên status/body và đánh dấu request Failed. Python provider tests hiện có case OpenAI timeout fallback an toàn.
- Đã bổ sung 2 controller tests trong `DocumentOcrWorkflowTests.cs`: HttpRequestException → 503 + persisted Failed request; TaskCanceledException → 504 + persisted Failed request. Source commit `56f50f76a9b8a7c4b1954710e40443125db806b3`.
- CI #583 / run `48903288475` đã trigger trên commit source này (push event). Lần kiểm tra đầu: .NET đang Initialize containers; Python đang Install Pydantic; React đang Setup Node. Chưa có kết quả test cho 2 case mới. Chỉ theo dõi run #583; không lấy CI #582 làm bằng chứng cho tests mới.
- PR #3 vẫn Open + Draft, merged=false. GitHub metadata tạm báo mergeable=false ở lần kiểm tra sau commit; chưa xác định nguyên nhân, không thực hiện merge/rebase tự động. Cần kiểm tra lại trạng thái sau CI #583 nếu cần.
- Hạn chế còn lại: chưa chạy OCR bằng bộ chứng từ CFS/LCL thật đã ẩn danh; PaddleOCR runtime/dependency compatibility trong môi trường deploy chưa được xác nhận; chưa có kiểm thử HTTP integration end-to-end qua host ASP.NET + Python service.
- Bước tiếp theo: theo dõi run #583 đến kết quả cuối; nếu test mới fail, đọc đúng log và sửa. Nếu pass, chốt controller error mapping và chuyển sang kiểm thử end-to-end với bộ chứng từ mẫu ẩn danh.


## Checkpoint OCR – CI #583 PASS toàn bộ (12/12/2026 UTC+7)

- CI run #583: [48903288475](https://github.com/kimkhanhduy28/UI-SmartCFS/actions/runs/48903288475), trigger push.
- Source SHA được chạy: `56f50f76a9b8a7c4b1954710e40443125db806b3`; PR #3 HEAD tại lần đối chiếu: `123b696afbb9c9840e72efc7274c70390228b0c9` (docs-only commit sau source SHA).
- Kết quả: React production build PASS; Python OCR **26/26 tests PASS**; .NET Build PASS (**0 Warning, 0 Error**); .NET unit tests **94/94 PASS**; MySQL migration integration **3/3 PASS**.
- Tổng số test có số đếm: **123 PASS, 0 FAIL, 0 SKIP** (26 Python + 94 .NET + 3 MySQL); React là build check, không cộng vào test count.
- Hai test mới đã được xác nhận: OCR service unavailable → HTTP 503 và persisted AIRequest Failed; OCR timeout → HTTP 504 và persisted AIRequest Failed.
- Warnings không làm fail: CS8604 nullable warnings tại MySQL integration tests; Node.js 20 action deprecation; Vite chunk-size warning; punycode/url deprecation; MySQL test-container configuration warnings.
- PR #3: Open + Draft, merged=false; mergeable=true tại lần kiểm tra này. Không merge hoặc bỏ Draft.
- Không chạy lại Python/React/.NET/MySQL cho cùng source nếu không có thay đổi tương ứng.
- Việc còn mở: HTTP E2E xuyên ASP.NET host + Python OCR service; OCR trên chứng từ CFS/LCL thật đã ẩn danh và ground-truth; kiểm tra PaddleOCR runtime/dependency trên môi trường deploy; page-aware/chunk extraction; kiểm tra cancellation khi client chủ động hủy request.
- Bước tiếp theo: đóng nhóm test controller error mapping; ưu tiên xây fixture E2E với tài liệu mẫu ẩn danh và đo chất lượng field extraction. Giữ PR Draft cho tới khi các acceptance còn lại được chứng minh.


## Nghiệm thu nhập kho CFS – bổ sung test putaway nhiều đợt (12/12/2026 UTC+7)

- Rà soát `InboundService.PutawayReceiptAsync`: backend đã hỗ trợ putaway nhiều đợt; tổng IN theo receipt/cargo không được vượt ActualQuantity của lần kiểm đếm Completed mới nhất; receipt ở trạng thái Partial cho đến khi putaway đủ số lượng kiểm đếm, sau đó Stored. OCR/declaration quantity không được dùng thay số lượng thực nhận. Discrepancy chưa xử lý và CargoHold Active chặn putaway.
- Phát hiện khoảng trống kiểm thử: `EndToEndWarehouseWorkflowTests.InboundPutawayToOutboundHandoverMaintainsStockLedger` chỉ cover một lần putaway toàn bộ 10 units vào một location; chưa có regression test nhiều batch/multiple locations.
- Đã thêm test-only `InboundReceiptSupportsMultiplePartialPutawaysAcrossLocations` trong `tests/UI.SmartCFS.Tests/EndToEndWarehouseWorkflowTests.cs`: khai báo 10, kiểm đếm thực tế thiếu còn 8; putaway đợt 1 là 3 vào P-01 → Partial; đợt 2 là 5 vào P-02 → Stored; tổng tồn và ledger IN phải bằng 8, tách đúng 3/5 theo location.
- Commit test: `e51978fa39c01853e04dfcc6037f6374ce151653`.
- Kiểm tra workflow runs cho commit trên cả push và pull_request: chưa có run được trả về tại thời điểm checkpoint. Vì vậy test mới **chưa được CI xác nhận**; không tuyên bố pass và không dùng CI #583 để xác nhận source commit mới.
- PR #3 HEAD: `e51978fa39c01853e04dfcc6037f6374ce151653`; Open + Draft, merged=false. Metadata hiện báo mergeable=false; không tự merge/rebase.
- Nghiệp vụ CFS chưa được đánh dấu hoàn tất: còn thiếu acceptance nhiều đợt/multi-location, thiếu-thừa/đối chiếu, nhiều receipt trên cùng shipment, concurrency MySQL cho putaway/movement/count, và UI/API E2E với role thực tế.
- Việc tiếp theo: xác nhận CI chạy trên commit test mới; sau đó bổ sung kiểm thử MySQL concurrency cho putaway/transfer/count và rà soát nghiệp vụ thiếu/thừa/hold/discrepancy trước khi tuyên bố inbound hoàn tất.


## Phạm vi MVP kho CFS và kiểm thử putaway đồng thời (12/12/2026 UTC+7)

- Phạm vi MVP để tuyên bố hoàn thiện nghiệp vụ kho: (1) master data kho/khu/vị trí/sức chứa; (2) shipment/container/B-L/cargo và receipt; (3) kiểm đếm thực tế + discrepancy/hold; (4) putaway nhiều đợt/nhiều vị trí; (5) tồn on-hand/reserved/available + movement ledger; (6) transfer; (7) inventory count + approval/adjustment; (8) outbound order/reservation/picking/inspection/release/handover; (9) cargo traceability; (10) authorization, audit và báo cáo tồn cơ bản.
- Đối chiếu test hiện có: SQLite InboundWorkflowTests đã có partial putaway 2 batch, shortage reconciliation, declared-vs-actual/open discrepancy, latest reinspection, hold/discrepancy gate, receipt-specific reconciliation, cargo traceability. EndToEndWarehouseWorkflowTests cover inbound → outbound → handover. MySQL integration đã có concurrent picking và concurrent transfer.
- Đã bổ sung MySQL test `ConcurrentInboundPutawaysCannotReceiveMoreThanPhysicallyInspectedQuantity` vào `tests/UI.SmartCFS.MySqlIntegrationTests/MySqlMigrationTests.cs`: hai context đồng thời putaway 6 + 6 trên inspection 10; yêu cầu chỉ một transaction thành công, on-hand=6, đúng một IN movement, receipt Partial.
- Commit test MySQL: `179145e0b0573f3e9f64ab2d335d4d18725ff199`. Commit test multi-location: `e51978fa39c01853e04dfcc6037f6374ce151653`.
- Kiểm tra workflow runs và combined status cho commit MySQL mới: chưa có run/status. Do đó cả test mới multi-location và concurrent putaway **đang chờ CI**, chưa được đánh dấu PASS. Không dùng CI #583 (source cũ) làm bằng chứng.
- MySQL integration hiện có migration/unique-index, concurrent picking, concurrent transfer. Test concurrent putaway mới cần CI xác nhận; concurrent count-vs-movement và count approval vẫn là acceptance tiếp theo.
- Đề xuất đưa OCR/AI nâng cao, customer-tier pricing, dashboard nâng cao/export tùy biến, storage object multi-instance và tự động hóa nâng cao sang phase 2. Không chặn MVP kho nếu không có yêu cầu hợp đồng cụ thể; vẫn giữ nhập/xuất, kiểm kê, sai lệch, traceability, role/audit là bắt buộc.
- PR #3 vẫn Open + Draft, merged=false. Không merge hoặc đổi Draft.


## CI cập nhật – MySQL concurrent inbound putaway (12/12/2026)

- Test multi-batch putaway nhiều vị trí trên source `e51978fa39c01853e04dfcc6037f6374ce151653` đã PASS cả push CI #585 và pull_request CI #586. Hai run xác nhận workflow xanh cho source SHA này.
- Test MySQL concurrent inbound putaway trên source `179145e0b0573f3e9f64ab2d335d4d18725ff199` hiện có push CI #587 (run ID `48904816391`) và pull_request CI #588 (run ID `48904825301`), cả hai đang chạy tại thời điểm checkpoint. Frontend build và Python OCR job đã PASS; backend build đã PASS; .NET Test đang chạy; MySQL integration chưa bắt đầu. Chưa có kết quả cuối.
- Kiểm tra service hiện tại: putaway và inventory movement đều dùng transaction Serializable; movement kiểm tra pending count và available stock; count create/approve/cancel cũng dùng Serializable và count pending freeze các cargo/location line. Cần CI MySQL mới để xác nhận race handling của inbound putaway trên DB thật.
- Không thêm concurrency test count-vs-movement ở thời điểm này: kết quả hợp lệ phụ thuộc thứ tự tuần tự hóa (movement trước count hoặc count trước movement), cần thiết kế đồng bộ có thể chứng minh invariant, không chỉ assert một giao dịch luôn bị từ chối.


## MySQL concurrency acceptance update (12/12/2026)

- MySQL integration CI #587 (push) and #588 (pull_request) both PASS on source `179145e0b0573f3e9f64ab2d335d4d18725ff199`. Backend build PASS; SQLite/API test suite 95/95 PASS; MySQL integration 4/4 PASS. New `ConcurrentInboundPutawaysCannotReceiveMoreThanPhysicallyInspectedQuantity` passed on MySQL 8: simultaneous 6+6 against actual 10 yields one accepted putaway, stock 6, one IN movement, receipt Partial. Frontend build and Python OCR helper tests also PASS.
- MySQL concurrency coverage now includes picking reservation, stock transfer, and inbound putaway, in addition to migrations and unique-index enforcement.
- Added a further MySQL test `ConcurrentCountApprovalsApplyStockAdjustmentExactlyOnce` in source commit `443b5ecf1f4ac32871d5399f4aa24a87f218c34d`: concurrent approvals of one pending count should apply one adjustment only. Follow-up commit `5a2ee29704d001a34a0cdcbade327af49b70fd23` removes nullable warnings in concurrency assertions. At checkpoint, no CI runs were returned for these newer SHAs; test remains pending verification.
- PR #3 remains Open + Draft, not merged. Latest observed PR head at this checkpoint should be refreshed after docs commits.


## Checkpoint 2026-12-12 — outbound release concurrency

- Source commit: `1e32cdbf3fadaed007055dcca46ee1b2df2306b2`.
- PR #3 HEAD at checkpoint: `1e32cdbf3fadaed007055dcca46ee1b2df2306b2`; PR remains Open + Draft, not merged.
- Added MySQL integration test `ConcurrentOutboundReleaseDeductsStockAndWritesOutboundMovementExactlyOnce`.
- Scenario seeds a fully eligible ReadyForRelease order with completed inspection, passed release check, completed picking task, and reserved stock; two independent DbContexts concurrently request Released.
- Assertions require one successful transition, one expected concurrency conflict, stock and reservation deducted once, ReleasedQuantity finalized once, and exactly one OUT movement.
- CI #593 (push run 48906787859) and #594 (PR run 48906793348) were in progress when this checkpoint was written. Do not count this new test as passed until both relevant jobs complete.
- Existing validated baseline immediately before this test: CI #591/#592 succeeded on source `5a2ee29704d001a34a0cdcbade327af49b70fd23`; 95/95 .NET tests, 4/4 MySQL integration tests, frontend build and OCR helper tests passed at that source.
- Next: inspect CI #593/#594, fix any compile/fixture issue, then add or validate concurrent handover uniqueness and continue outbound traceability acceptance. Do not merge PR or remove Draft.


## Checkpoint 2026-12-12 — MySQL outbound release concurrency PASS

- Source tested: `1e32cdbf3fadaed007055dcca46ee1b2df2306b2`.
- CI #593 (push run `48906787859`) and #594 (pull_request run `48906793348`) completed successfully.
- Evidence from both backend job logs: .NET build succeeded with 0 errors; SQLite/API suite 95/95 passed; MySQL integration suite 6/6 passed. React production build and Python OCR helper validation also passed in both runs.
- New MySQL test `ConcurrentOutboundReleaseDeductsStockAndWritesOutboundMovementExactlyOnce` passed: concurrent release requests on separate DbContexts result in one accepted transition, one expected concurrency conflict, stock/reservation deducted once, ReleasedQuantity finalized, and exactly one OUT movement.
- xUnit emitted one analyzer warning (xUnit2013) for collection-count assertion. Replaced it with `Assert.Single(movement)` in follow-up commit `762dc5bf6de41778384c3b0e5588bf2869b4c61a`; follow-up CI has not yet appeared in Actions at checkpoint time.
- Progress estimate remains **57%**. This is source-coverage planning estimate, not UAT/production readiness; no percentage increase until additional workflows and acceptance evidence are validated.
- PR #3 remains Open + Draft, not merged. Current branch includes the warning cleanup commit.
- Next: confirm CI for cleanup commit; continue MySQL concurrent handover uniqueness test and outbound-to-handover traceability; retain real OCR/CFS sample and deployment acceptance as outstanding.


## Checkpoint 2026-12-12 — handover concurrency test added

- Latest source commit: `a46f5990876d49846269e64b54b2f3e19732ab6d`.
- Outbound release test evidence remains PASS on source `1e32cdbf3fadaed007055dcca46ee1b2df2306b2`: CI #593/#594 both succeeded; .NET 95/95, MySQL 6/6, React and OCR helper jobs passed.
- Follow-up commit `762dc5bf6de41778384c3b0e5588bf2869b4c61a` cleans xUnit2013 collection assertion warning. CI #595/#596 is running for this cleanup commit; frontend and Python jobs passed, backend job was still running at checkpoint.
- Added MySQL concurrency test `ConcurrentHandoverCreationProducesOnlyOneRecordForReleasedOrder` to verify two independent DbContexts cannot create two handover records for one Released order. Updated expected conflict classifier to include MySQL duplicate-key 1062 as well as deadlock/lock-timeout.
- The handover test and conflict-classifier commits `5c14c435...` / `a46f599...` are newer than CI #595/#596 and have not yet been validated by CI at checkpoint.
- Progress estimate remains **57%**; no increase until broader acceptance evidence is completed. PR #3 remains Open + Draft and is not merged.
- Next: wait for CI on latest source; if CI fails, inspect backend logs and adjust fixture/conflict expectations. Continue with full outbound traceability and real OCR sample/deployment acceptance.


## 2026-12-12 — CI #599 xác nhận test bàn giao đồng thời

- Source test commit: `a46f5990876d49846269e64b54b2f3e19732ab6d`; CI #599 push run `48907804205` completed SUCCESS.
- Backend: build 0 Warning / 0 Error; .NET tests 95/95 PASS; MySQL integration 7/7 PASS.
- React production build PASS; Python OCR helper compile/tests PASS. CI job summary xác nhận cả ba jobs completed/success.
- Test MySQL mới `ConcurrentHandoverCreationProducesOnlyOneRecordForReleasedOrder` nằm trong source được CI #599 kiểm tra; MySQL integration tăng từ 6 lên 7 test và cả suite PASS. Đây là bằng chứng chống tạo hai biên bản bàn giao cho cùng đơn xuất khi có hai DbContext đồng thời.
- CI #595 push run `48907726534` và #596 pull_request run `48907731136` cũng đã hoàn tất SUCCESS cho commit dọn cảnh báo xUnit `762dc5bf6de41778384c3b0e5588bf2869b4c61a`.
- PR #3 được kiểm tra lại: Open, Draft, merged=false, mergeable=true; HEAD docs checkpoint trước cập nhật là `1dba82f61d4d0636a0f3030cf0938d11545dedac`. Giữ nguyên Open + Draft, không merge.
- Tiến độ ước lượng giữ ở **57%**; CI mới tăng độ tin cậy kiểm thử, không làm thay đổi độ bao phủ chức năng hay chứng cứ nghiệm thu thực tế.
- Trọng tâm tiếp theo chuyển sang ổn định/đóng MVP, không mở rộng chức năng mới nếu không có lỗi hoặc yêu cầu bắt buộc: rà soát UAT theo luồng nhập → putaway → tồn/kiểm kê → xuất → bàn giao → truy vết; kiểm thử OCR với chứng từ CFS/LCL đã ẩn danh; rà soát quyền, cấu hình triển khai và backup/storage.


## 2026-12-12 — Làm mới giao diện tổng thể Smart CFS

- Làm mới khung ứng dụng tại `frontend/victor-smart-cfs/src/App.tsx`: menu trái được nhóm theo Tổng quan / Vận hành kho / Hồ sơ & Phân tích / Hệ thống; đổi nhãn điều hướng rõ nghĩa hơn; thêm thanh tìm nhanh phân hệ; tiêu đề trang theo workspace; menu tài khoản có thao tác đăng xuất; thu gọn/mở rộng sidebar.
- Thiết kế lại `src/index.css` theo giao diện quản trị hiện đại: nền sáng trung tính, sidebar navy, điểm nhấn xanh, typography đồng bộ, khoảng cách và bo góc thống nhất, trạng thái hover/focus, bảng và form Ant Design, responsive cho tablet/mobile.
- Tinh gọn `src/App.css` thành style bổ trợ dashboard, không thay đổi logic API hoặc nghiệp vụ.
- Các phân hệ nghiệp vụ hiện có vẫn được giữ nguyên component và client API; thay đổi tập trung ở app shell, điều hướng và lớp thiết kế dùng chung.
- Commits UI: `58526cfe20bdc37daccba6e9c2528166672554a3` (App shell/navigation), `de5062699e99bc7e804505b59b7cdccce285f40b` (design system), `ad31ca17f8750e06937faff67b7080e918a31a7c` (dashboard styling).
- CI #606 / run `48908460326` đã trigger cho PR #3; tại checkpoint, React đang cài dependencies, Python đang cài Pydantic và .NET đang khởi tạo MySQL container. Chưa có kết quả build frontend; cần chờ job React và xử lý lỗi compile/CSS nếu có.
- PR #3 vẫn Open + Draft, merged=false. Giữ nguyên, không merge.
- Tiếp theo: kiểm tra CI #606, sửa lỗi giao diện/TypeScript nếu có; sau đó rà soát từng phân hệ để thống nhất tiêu đề, toolbar, filter, nút chính/phụ, modal/form và bảng mà không đổi nghiệp vụ.


## Bổ sung checkpoint UI — xử lý lỗi TypeScript sau CI #606

- CI #606 / run `48908460326` đã phát hiện lỗi build frontend do bốn import không còn sử dụng trong `App.tsx` (`Space`, `BoxPlotOutlined`, `CreditCardOutlined`, `FileProtectOutlined`). Đây là lỗi compile do thay đổi menu, không phải lỗi nghiệp vụ.
- Đã loại bỏ các import dư trong commit `b56d55ebf832aa7be8867bebd478ff3070f002d2`.
- CI #607 / run `48908534527` đã được trigger trên source fix; Python OCR job PASS, React đang Build, .NET đang khởi tạo MySQL container ở lần kiểm tra gần nhất. Chưa tuyên bố build giao diện đã PASS; cần theo dõi React job.
- Hạng mục giao diện đã thay đổi: điều hướng theo nhóm, thanh tìm nhanh phân hệ, header workspace và menu tài khoản, sidebar thu gọn, hệ thống màu sắc/khoảng cách/nút/bảng/form dùng chung và responsive.
- PR #3 tiếp tục Open + Draft, chưa merge.


## UI styling follow-up — module controls

- Bổ sung style dùng chung cho toolbar, tiêu đề phân hệ, Tabs, bộ lọc, bảng dữ liệu, phân trang, modal/form và nút thao tác từng dòng trong `src/index.css`. Mục tiêu là làm rõ nút chính/phụ và tăng khả năng nhận biết thao tác sửa/xóa mà không đổi handler nghiệp vụ.
- Commit style bổ sung: `c5985573e2509eb25e01e720b609b8f01eac5992`.
- CI #607 / run `48908534527` xác nhận React production build PASS và Python OCR job PASS sau khi sửa import dư tại commit `b56d55e...`; .NET backend vẫn in_progress ở lần kiểm tra cuối. Style bổ sung `c598557...` được commit sau đó và chưa có CI riêng được trả về.
- PR #3 hiện tại: state `open`, draft=`true`, merged=`false`, mergeable=`true`, HEAD `c5985573e2509eb25e01e720b609b8f01eac5992`. Không merge và không bỏ Draft.
- Bước tiếp theo: kiểm tra backend CI #607 kết thúc; xác nhận build cho commit style mới nhất nếu workflow kích hoạt. Sau đó xem giao diện thực tế từng phân hệ và tinh chỉnh các điểm còn chật/tràn trên mobile.


## 2026-12-12 — Hoàn tất CI giao diện và bổ sung responsive safeguards

- CI #607 / run `48908534527` đã hoàn tất SUCCESS trên source sau sửa import: .NET build + tests + MySQL migration integration PASS, React production build PASS, Python OCR helper checks PASS.
- CI #609 / run `48908649725` (push) và CI #610 / run `48908656352` (pull_request) đều SUCCESS cho commit UI `c5985573e2509eb25e01e720b609b8f01eac5992`.
- Rà soát nhanh `InventoryPage.tsx`, `OutboundPage.tsx`, `DocumentsPage.tsx`: các bảng có nhiều cột, tab và bộ lọc có nguy cơ chật/tràn trên màn hình nhỏ; biểu mẫu và modal cũng cần giới hạn kích thước theo viewport.
- Bổ sung CSS responsive dùng chung tại `frontend/victor-smart-cfs/src/index.css`: cuộn ngang tabs/bảng trên mobile, giới hạn chiều rộng controls, ngắt dòng nội dung cell dài, điều chỉnh modal và chiều cao vùng nội dung theo viewport. Không thay đổi API, handler hoặc logic nghiệp vụ.
- Commit mới nhất: `0e3989d803c575e1231641ac12f828fcb381ff1f`. Chưa thấy workflow run push/pull_request gắn với commit này tại thời điểm kiểm tra; không tuyên bố CSS mới đã được CI xác nhận.
- PR #3: Open, Draft=true, merged=false, mergeable=true; HEAD `0e3989d803c575e1231641ac12f828fcb381ff1f`. Giữ nguyên Open + Draft, tuyệt đối không merge.
- Tiến độ dự án giữ **57%**. Việc CI pass và polish UI không thay thế UAT thực tế, OCR benchmark tài liệu CFS/LCL đã ẩn danh, xác nhận triển khai và kiểm tra backup/storage.
- Tiếp theo: xác nhận CI cho commit `0e3989d...`; tiếp tục rà soát các module UI còn lại (kiểm tra hàng, danh mục kho, báo cáo, phân quyền) và chuẩn bị checklist UAT xuyên suốt nhập → putaway → tồn/kiểm kê → xuất → bàn giao → truy vết.


## 2026-12-12 — Xác nhận responsive UI và rà soát các phân hệ còn lại

- Commit CSS responsive `0e3989d803c575e1231641ac12f828fcb381ff1f` đã được CI #611 push run `48909420046` và CI #612 pull_request run `48909425875` xác nhận SUCCESS.
- Cả hai lượt đều PASS đủ 3 jobs: .NET build/tests/MySQL migration integration, React production build và Python OCR helper compile/tests.
- Rà soát giao diện các module `InspectionPage.tsx`, `MasterDataPage.tsx`, `ReportsPage.tsx`, `IdentityAdminPage.tsx`: các bảng nhiều cột đều đã khai báo horizontal scroll; các trang có tabs/forms/modals được hưởng responsive safeguards dùng chung. Không phát hiện lý do đủ mạnh để sửa handler/API hoặc mở rộng nghiệp vụ trong lượt UI audit này.
- Kết luận giai đoạn UI polish: app shell/menu, design system, toolbar/table/form controls và responsive cho mobile/tablet đã có CI build evidence. Chưa thay đổi nghiệp vụ và chưa coi đây là UAT giao diện trên thiết bị thực tế.
- PR #3 vẫn Open + Draft, merged=false; không merge.
- Tiến độ tổng thể giữ **57%** do còn thiếu UAT dữ liệu thực, OCR benchmark CFS/LCL và xác nhận triển khai.
- Hạng mục kế tiếp sau khi chốt UI: chuẩn bị bộ dữ liệu demo liên kết xuyên suốt và script nạp database có thể chạy lặp an toàn (không nhân đôi bản ghi), bao gồm master data, inbound/shipment/container/cargo/receipt, kiểm tra, putaway/tồn, outbound/picking/release/handover, chứng từ và billing. Chỉ chạy trên database demo/dev được xác nhận; không nạp vào production và không ghi đè dữ liệu người dùng.


## 2026-12-12 — Tạo bộ dữ liệu mẫu CFS và kiểm tra seed qua CI

- Thêm `database/seed/demo-cfs-sample.sql`: dữ liệu DEMO có liên kết khách hàng → kho/khu/vị trí → shipment/container/B/L → receipt/cargo → inspection/discrepancy/hold → inventory balance/movement → document metadata → service type/rate/charge.
- Bộ mẫu có 2 khách hàng, 1 kho, 2 khu, 3 vị trí, 2 shipment, 2 container, 2 B/L, 2 phiếu nhập, 3 cargo, 3 phiếu kiểm tra, 1 sai lệch thiếu 2 thùng, 1 hold đang Active, 2 inventory balances (tổng 160 CTN), 2 movements IN, 2 document metadata và 1 service charge Pending.
- Hàng thiếu được giữ và không ghi tồn; hai cargo đạt kiểm tra mới có tồn/movement IN. Không seed outbound release/handover hoặc payment đã hoàn tất vì cần đi qua API để giữ đúng reservation, trạng thái và ledger.
- Script chỉ INSERT khi tên database có segment `_demo` hoặc `_dev`; không xóa/cập nhật dữ liệu hiện có, dùng mã `DEMO-` để chạy lặp idempotent. Có truy vấn kiểm tra số lượng sau seed.
- Thêm `database/seed/README.md` hướng dẫn chạy sau migration, nhấn mạnh chỉ chạy trên database demo/dev riêng và không chạy production.
- Bổ sung CI job kiểm tra seed hai lần trên MySQL disposable database `uiscfs_demo`; kiểm tra số lượng bản ghi trước/sau lần chạy thứ hai phải giống nhau. Commit workflow + seed: `d45f6d7e370f064a2ff6613f2742b23a1440a40e` (workflow) cùng `dab84d8...` (SQL) và `1bdfd2e...` (README).
- Tại thời điểm checkpoint chưa nhận được workflow run gắn với commit workflow mới; chưa tuyên bố SQL đã chạy thành công trên MySQL. CI phải xác nhận trước khi hướng dẫn nạp vào database người dùng.
- Chưa kết nối/không có thông tin truy cập database demo của người dùng nên không có thao tác ghi dữ liệu trực tiếp vào DB thật. Script đã sẵn sàng trong repo để chạy sau khi có database DEV/DEMO.
- PR #3 tiếp tục Open + Draft, không merge. Tiến độ giữ **57%** cho đến khi seed CI, UAT và OCR benchmark thực tế được xác nhận.
- Tiếp theo: kiểm tra CI seed script; nếu pass, chuẩn bị dữ liệu outbound thông qua API/UI hoặc bộ request mẫu thay vì INSERT trạng thái hoàn tất trực tiếp bằng SQL; sau đó có thể nạp vào database demo khi có kết nối/đích DB xác nhận.


### Bổ sung dữ liệu demo cho màn hình Xuất kho

- Mở rộng seed thêm `DEMO-OUT-001` và một dòng `OutboundOrderDetails`: yêu cầu xuất 20 CTN từ `DEMO-CGO-001`, trạng thái `Pending`, `ApprovedQuantity=0`, `ReleasedQuantity=0`. Đây chỉ là yêu cầu chờ duyệt; không reserve hoặc trừ tồn kho.
- Cập nhật hướng dẫn seed và README gốc để tìm thấy quy trình nạp dữ liệu.
- CI #617 push run `48910411499` và #618 pull_request run `48910419315` đã chạy cho thay đổi seed ban đầu: React PASS, Python PASS; .NET đang chạy test ở lần kiểm tra cuối. Job MySQL seed idempotency chưa đến bước thực thi. Các chỉnh sửa sau đó (scope location theo đúng kho DEMO và bổ sung outbound mẫu) chưa có kết quả CI riêng được xác nhận.
- Source cập nhật sau cùng gồm seed `e94147b...`, workflow `50de924...`, README `be91093...`; tiếp tục theo dõi CI, không khẳng định seed đã chạy thành công trên MySQL cho tới khi job seed hoàn tất trên commit tương ứng.
- Bộ seed chưa được thực thi trên database người dùng; không có quyền/kết nối DB được cung cấp trong phiên này. Không tự ý ghi vào bất kỳ database nào.


### Xử lý lỗi môi trường CI khi kiểm tra seed MySQL

- CI #617 / run `48910411499` và #618 / run `48910419315`: .NET build, .NET tests, MySQL migration integration, React build và Python OCR đều PASS.
- Riêng bước seed CI thất bại trước khi chạy SQL do `apt-get install mysql-client` kéo thêm gói `mysql-server`, xung đột dịch vụ MySQL runner. Log xác nhận đây là lỗi cài client trên runner, chưa phải lỗi cú pháp/khóa ngoại của seed SQL.
- Đã bỏ cài MySQL client trên host và chuyển bước seed sang dùng CLI từ image `mysql:8.0` đã được pull sẵn cho service container; commit sửa CI `d99f9de0bad6d587019f3eaefcd245e607cfe3fd`.
- Lần kiểm tra cuối chưa có workflow run mới cho commit sửa CI. Vì vậy bước seed SQL vẫn **chưa được xác nhận PASS**; cần workflow mới chạy và kiểm tra cả lần nạp thứ nhất lẫn lần chạy lặp.
- Seed SQL đã được mở rộng có đơn xuất Pending `DEMO-OUT-001` (20 CTN), không giữ tồn; phần duyệt/picking/release/handover phải thực hiện qua API/UI để đảm bảo ledger.
- PR #3 vẫn Open + Draft, merged=false; không merge. Tiến độ tổng thể giữ **57%**.


- CI wrapper follow-up: chuyển MySQL client sang image `mysql:8.0` có sẵn trong job service và thêm cờ `-i` để Docker chuyển stdin của file SQL vào mysql client. Commit mới nhất của workflow: `f21d648fdcd29b8666584b92ee68f92a1f50861f`.
- Chưa có workflow run gắn với commit mới nhất tại lần kiểm tra; bước seed vẫn chờ CI thực thi lại. Hai lần CI trước đã chứng minh backend build/test và migration integration PASS, nhưng seed job dừng ở khâu cài mysql-client trên runner trước khi đọc SQL.


### Đổi nhận diện thương hiệu và rà soát tích hợp OpenAI

- Đã đổi nhãn thương hiệu hiển thị từ `Victor Smart CFS` sang `Victor Smart CFS` trong màn hình đăng nhập, sidebar, footer; đổi brand mark từ `UI` sang `V`; cập nhật tiêu đề tab trình duyệt, README và tiêu đề tài liệu tiến độ.
- Commit thương hiệu gần nhất: `d931de36621ce6e8cfade12a514878d1cad9f1a3`. Chưa có CI mới gắn với head này; cần xác nhận React build sau thay đổi branding.
- Rà soát backend cho thấy AI inference hiện đăng ký `OllamaInferenceProvider` và gọi endpoint `AI:Ollama:BaseUrl`; OCR tài liệu là dịch vụ Python PaddleOCR riêng. Chưa có OpenAI SDK/provider, chưa đọc `OPENAI_API_KEY`, nên chỉ thêm key OpenAI vào môi trường hiện tại sẽ **không tự làm hệ thống gọi OpenAI**.
- Khi người dùng sẵn sàng, bước tích hợp tiếp theo là bổ sung OpenAI provider phía backend (không đặt key trong React/frontend, không commit key vào Git), cấu hình bằng environment/secret store, chọn provider/model qua cấu hình, xử lý timeout/rate limit/chi phí và kiểm thử API thật. PaddleOCR vẫn có thể tiếp tục làm OCR; OpenAI có thể được dùng cho bước diễn giải/chuẩn hóa/trích xuất có cấu trúc nếu cần.
- Hướng dẫn chạy sau cùng sẽ bao gồm DB MySQL, migrations, JWT secret, dịch vụ OCR Python, cấu hình AI provider, backend và frontend; cần health-check và chạy smoke test/UAT, không thể khẳng định chỉ dán key rồi chạy là hoàn tất.
- PR #3 vẫn Open + Draft, merged=false; chưa merge. Giữ tiến độ tổng thể 57% cho tới khi CI, seed, UAT và OCR benchmark được xác nhận.


### Đồng bộ tên thư mục frontend

- Đổi đường dẫn ứng dụng React từ `frontend/victor-smart-cfs` sang `frontend/victor-smart-cfs`.
- Đồng bộ `package.json` và `package-lock.json` sang tên package `victor-smart-cfs`.
- Cập nhật `.github/workflows/ci.yml` (working-directory và cache-dependency-path), README chạy frontend, và tiêu đề HTML.
- Namespace .NET, solution, database, schema và các API contract được giữ nguyên để tránh rủi ro tương thích.
- Việc đổi tên đã được ghi vào Git tree trên branch `feature/document-ai-ocr`; cần xác nhận CI frontend build sau commit.


### CI feedback – OpenAI backend provider

- CI #48912489733 phát hiện lỗi compile CS0246 trong `AIInferenceService.cs`: thiếu using `Microsoft.Extensions.Configuration` cho IConfiguration. Đây là lỗi compile, không phải lỗi API key hay OpenAI endpoint.
- Đã bổ sung namespace còn thiếu ở commit kế tiếp; cần xác nhận CI mới pass .NET build và test provider.


### Trạng thái kiểm thử OpenAI provider và CI

- Lỗi compile CS0246 do thiếu `using Microsoft.Extensions.Configuration;` đã được sửa ở commit `94e9a43c26acaf729827f71fa89c7f52156e0abb`.
- Run #48912489733 được tạo trước commit sửa namespace nên vẫn báo lỗi cũ; không dùng run này để đánh giá bản sửa.
- Run #48912918150 và lần rerun attempt 2 kết thúc failure trước khi runner khởi chạy: GitHub trả `runner_id=0`, `steps=[]` cho cả ba jobs. Đây là run không có log thực thi, chưa phải bằng chứng code build/test fail.
- Commit code mới nhất trước checkpoint: `36a72199e4b2045bf4748f6c9525b023bfbc09cd`; cần trigger lại CI khi runner hoạt động để xác nhận .NET build, unit tests OpenAI provider, React build và Python OCR tests.
- Chưa có API key trong môi trường kiểm thử; chưa gọi OpenAI thật hoặc xác nhận billing/model access.
