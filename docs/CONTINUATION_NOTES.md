# Ghi chú tiếp tục dự án – Victor Smart CFS

> Tài liệu bàn giao trạng thái để tiếp tục công việc khi cuộc hội thoại bị gián đoạn. Cập nhật lần gần nhất: 12/12/2026 (UTC+7).

## 1. Repo và trạng thái GitHub

- Repository: https://github.com/kimkhanhduy28/UI-SmartCFS
- Branch đang triển khai: `feature/document-ai-ocr`
- PR: [#3 – feat(document-ai): integrate AI OCR for cargo documents](https://github.com/kimkhanhduy28/UI-SmartCFS/pull/3)
- PR #3 vẫn **Open + Draft**, chưa merge. Không merge hoặc đổi trạng thái Draft nếu chưa có yêu cầu rõ ràng.
- HEAD lúc cập nhật: `d067908d131f5d425733ed9c6e624487327f9a7f`.
- PR hiện có 121 commits, 38 changed files tại lần kiểm tra trước commit test fixture mới; cần refresh metadata sau khi CI hoàn tất.
- CI gần nhất trên source trước endpoint suite: #547 / run `48898593113` SUCCESS cả 3 jobs.
- CI #550 / run `48899033857` trên commit `8e3ec725`: Python endpoint tests lỗi 7 case do fixture gọi nhầm module; đã sửa tại HEAD `d067908`, chờ CI xác nhận.

## 2. Công việc vừa hoàn thành

### Inbound / đối chiếu phiếu nhập
- Hỗ trợ nhiều lần putaway/nhập từng phần, tổng lượng putaway không vượt số lượng kiểm tra đã xác nhận.
- Reinspection mới nhất được dùng làm cơ sở; kiểm tra Pending mới có thể làm mất hiệu lực kết quả Completed trước đó.
- Chặn putaway khi có sai lệch chưa xử lý hoặc Cargo Hold đang Active.
- Cập nhật tồn kho và InventoryMovement trong transaction.
- Đối chiếu phiếu nhập là read-only, không tự ghi tồn kho.
- Đã sửa lỗi reconciliation lấy nhầm cargo thuộc receipt khác trong cùng shipment. Query hiện chỉ lấy cargo có inspection liên kết receipt đang đối chiếu.
- Regression test: `ReceiptReconciliationOnlyIncludesCargoInspectedOnThatReceipt`.

### Truy vết cargo
- Đã thêm API:
  - `GET /api/inbound/cargo/{cargoCode}/traceability`
  - Role được phép: `ADMIN,MANAGER,STAFF` (theo InboundController).
- Kết quả bao gồm cargo, shipment/customer, B/L của shipment, receipt có liên kết qua cargo inspection, inspection history, discrepancies, cargo holds, inventory balances và inventory movements.
- Receipt được liên kết thông qua `CargoInspection.InboundReceiptId`. Không suy luận cargo thuộc mọi receipt của shipment; điều này tránh hiển thị receipt sai khi shipment được chia thành nhiều phiếu.
- Đã tạo giao diện `frontend/victor-smart-cfs/src/modules/inbound/CargoTraceabilityPanel.tsx`.
- Đã thêm mục menu **Truy vết cargo** vào `frontend/victor-smart-cfs/src/App.tsx`.
- Đã bổ sung test `CargoTraceabilityReturnsOnlyLinkedReceiptsAndChronologicalHistory` trong `InboundWorkflowTests.cs`: cargo có hai receipt được liên kết qua inspection, B/L, container, discrepancy, hold đã release, movement theo thời gian và cargo không tồn tại. Commit test: `3b3a07a`. CI #481 (run `48897039134`) xác nhận frontend, .NET build/test và MySQL migration integration SUCCESS.
- Các commit gần nhất:
  - `cfe5713` – API traceability service/controller/contract/DTO (các thay đổi được ghi thành các commit tuần tự trên branch).
  - `5ebeb8a` – giao diện tra cứu cargo.
  - `e1c46fd` – thêm trang vào menu ứng dụng.
  - `49ca1c2` – dọn biến query không sử dụng.
  - `50c0bc7` – sửa lỗi compile do thiếu khai báo `inspectionIds` trong receipt reconciliation.
  - `3b3a07a` – bổ sung regression test truy vết cargo; HEAD hiện tại.

## 3. CI và kiểm thử – phải kiểm tra lại trước khi kết luận

### CI #458
- Run: https://github.com/kimkhanhduy28/UI-SmartCFS/actions/runs/48895860706
- Commit chạy: `1192b6b9d3f078daca074ed39069c69235b37d91`
- Kết quả: React frontend build SUCCESS; .NET Restore SUCCESS; .NET Build SUCCESS; Test SUCCESS; MySQL migration integration SUCCESS.
- Đây là kết quả cho commit cũ hơn, **không chứng minh các commit traceability mới đã pass CI**.

### CI #470 và #473 – phát hiện lỗi compile
- CI #470: https://github.com/kimkhanhduy28/UI-SmartCFS/actions/runs/48896395409
- CI #473: https://github.com/kimkhanhduy28/UI-SmartCFS/actions/runs/48896455045
- Cả hai run đều phát hiện lỗi CS0103: thiếu biến `inspectionIds` trong `InboundService.GetReceiptReconciliationAsync`. Đã lấy log xác nhận, sửa trong commit `50c0bc7`.

### CI #477 và #478 – xác nhận bản sửa
- CI #477: https://github.com/kimkhanhduy28/UI-SmartCFS/actions/runs/48896630581
- CI #478: https://github.com/kimkhanhduy28/UI-SmartCFS/actions/runs/48896636462
- Cả hai run trên commit `50c0bc7` đều SUCCESS: React build, .NET restore/build/test và MySQL migration integration.

### CI #481 – traceability regression
- Run: https://github.com/kimkhanhduy28/UI-SmartCFS/actions/runs/48897039134
- Frontend, .NET Restore/Build/Test và MySQL migration integration đều SUCCESS. Test traceability bổ sung đã được kiểm tra trong .NET Test của run này.

### CI #488 – Python OCR helper baseline
- Run: https://github.com/kimkhanhduy28/UI-SmartCFS/actions/runs/48897251059
- Frontend, .NET build/test/MySQL migration integration và Python OCR helper job đều SUCCESS trên commit trước khi bổ sung OpenAI provider. Không dùng run này để khẳng định provider OpenAI đã được kiểm thử.

### CI #510 / #512 – OpenAI-ready OCR pipeline
- CI #510: https://github.com/kimkhanhduy28/UI-SmartCFS/actions/runs/48897634479
- CI #512: https://github.com/kimkhanhduy28/UI-SmartCFS/actions/runs/48897643725
- CI #512: frontend FAIL do JSX thiếu dấu đóng ở warnings map; Python job SUCCESS (11 test), backend còn đang chạy ở thời điểm kiểm tra. Lỗi JSX đã được sửa ở `ecc35d3`.
- CI #517: https://github.com/kimkhanhduy28/UI-SmartCFS/actions/runs/48897809226. Frontend SUCCESS; Python OCR SUCCESS với 12/12 tests (bao gồm strict OpenAI JSON schema); backend restore/build/test/MySQL vẫn đang chạy ở lần kiểm tra cuối.
- CI #518: https://github.com/kimkhanhduy28/UI-SmartCFS/actions/runs/48897814240. Frontend SUCCESS; Python OCR SUCCESS với 12 tests; backend còn đang chạy.
- Không có API key trong CI; OpenAI call thật chưa chạy. CI chỉ kiểm tra schema/provider code, fallback và frontend/backend.

## 4. Kiến trúc AI/OCR đã triển khai tiếp

Mục tiêu hiện tại: OCR chứng từ CFS/LCL theo pipeline kết hợp, không chỉ OCR chữ:
1. PaddleOCR đọc PDF/ảnh và tạo văn bản OCR thô.
2. Rule-based extractor là fallback deterministic.
3. Nếu Python service có biến môi trường `OPENAI_API_KEY`, provider OpenAI phân loại chứng từ và trích xuất dữ liệu có cấu trúc.
4. Structured response bị giới hạn bằng strict JSON Schema và validate bằng Pydantic trước khi trả về .NET.
5. UI hiển thị provider, model, cảnh báo fallback và confidence theo từng trường nếu provider cung cấp.
6. Human review luôn bắt buộc; AI không được tự tạo Shipment/Cargo/Receipt hoặc cộng tồn kho.

Files:
- `ai-services/document-ocr/ocr_ai.py`: provider OpenAI tùy chọn; không cần key để chạy local rule fallback.
- `ai-services/document-ocr/ocr_schema.py`: Pydantic schema cho document type, extracted fields, confidence và response.
- `ai-services/document-ocr/app.py`: kết hợp OCR engine, rule fallback và OpenAI provider.
- `ai-services/document-ocr/tests/test_ocr_helpers.py`: unit tests cho document classification, fields, null handling, response schema, fallback và strict OpenAI JSON schema.
- `frontend/victor-smart-cfs/src/modules/documents/DocumentOcrPanel.tsx`: hiển thị provider/model, warnings và field confidence.

Cấu hình sau này trên máy chủ Python (không đưa key vào Git, React hoặc appsettings):
- `OPENAI_API_KEY`: secret environment variable.
- `OPENAI_MODEL`: tùy chọn, mặc định hiện tại `gpt-4.1-mini`.
- Khi thiếu key: không gọi OpenAI, dùng rule-based extraction.
- Khi OpenAI lỗi: vẫn trả OCR text + rule extraction, kèm warning; không làm mất dữ liệu OCR.

Chưa xác nhận OpenAI API call thật vì chưa có key trong môi trường CI. Chưa kiểm thử bằng bộ chứng từ CFS/LCL thực tế; confidence AI chưa được calibration trên dữ liệu gán nhãn. Cần lưu ý model confidence là ước lượng, không phải xác suất đã được hiệu chuẩn.
## 5. Nhật ký chu kỳ và bàn giao

- Nhật ký chi tiết theo chu kỳ: [`docs/PROJECT_PROGRESS.md`](PROJECT_PROGRESS.md).
- Chu kỳ mới nhất: **Chu kỳ 02 – OpenAI-ready OCR, schema và bàn giao liên tục** (12/12/2026 UTC+7).
- CI #517 (`48897809226`) và #518 (`48897814240`) đều SUCCESS toàn bộ 3 job: React, .NET build/test/MySQL migration và Python OCR 12/12 tests; hai run này chạy trước phần tách provider fallback.
- CI #520 (`48897955443`) cũng SUCCESS cả 3 job trên commit `f2ed6fc`, trước phần provider fallback.
- CI #522 (`48898102694`) và #524 (`48898133743`) được trigger từ các commit tài liệu trước phần provider fallback. #524 React + Python 12 tests SUCCESS; .NET restore/build SUCCESS, .NET Test đang chạy và MySQL migration chưa bắt đầu ở lần poll gần nhất.
- Source commits mới sau đó: `ea84b48`, `808621c`, `c4584e2`, `8807e9d` – tách fallback, đổi endpoint sang helper và thêm 3 async tests. **Không có workflow run/status check gắn với HEAD `8807e9d` hoặc các commit tài liệu sau đó; 3 tests mới chưa được xác nhận pass.**
- Bước kế tiếp: tìm cách trigger CI trên HEAD mới nhất hoặc xác định vì sao workflow không được tạo; xác nhận Python tests tăng từ 12 lên 15, cùng React/.NET/MySQL. Sau đó test OCR endpoint và Python → .NET AIRequest/AIResult → UI bằng chứng từ CFS/LCL ẩn danh.
- Quy tắc: sau mỗi nhóm việc quan trọng hoặc trước khi có nguy cơ gián đoạn, cập nhật cả `docs/PROJECT_PROGRESS.md` và file này. Ghi rõ commit SHA, CI run ID, test result, phần còn dang dở và bước tiếp theo. AI tiếp quản phải đọc hai file trước khi hỏi user hoặc sửa code.

## 6. Các điểm kỹ thuật cần lưu ý khi tiếp tục

- `Cargo` chỉ có `ShipmentId`, không có `ReceiptId`. Quan hệ cargo–receipt hiện được xác định bởi `CargoInspection.InboundReceiptId`.
- Một shipment có thể có nhiều receipt. Tuyệt đối không hiển thị tất cả cargo của shipment vào từng receipt nếu không có liên kết nghiệp vụ.
- API traceability hiện truy vấn B/L theo shipment; receipts theo inspection của cargo; inspection/discrepancy/hold/movement/balance theo cargo.
- Cần kiểm tra thêm hiệu năng query và pagination nếu lịch sử movement/inspection lớn.
- Cần rà soát test mới có bao phủ trường hợp cargo nhiều receipt, nhiều inspection, không có receipt inspection, hold đã release và nhiều movement không.
- PR mergeable status từng báo false ngay sau commit; cần fetch PR info lại sau CI để xác nhận trạng thái thực tế. Không can thiệp merge.

## 7. Kế hoạch tiếp theo – ưu tiên theo thứ tự

1. **CI #533 đã pass trên source HEAD `8807e9d`**: React, Python 15/15, .NET build/test và MySQL migration. Không cần chạy lại trừ khi có source change mới.
2. Kiểm tra API traceability và UI thực tế; bổ sung tests cho cargo chưa inspection, receipt không tồn tại, inventory balance/location và các quan hệ null.
3. Hoàn thiện inbound: đối chiếu cargo dự kiến theo từng receipt. Hiện cargo không có ReceiptId trực tiếp, nên nếu nghiệp vụ yêu cầu biết cargo được phân bổ vào receipt trước khi inspection thì cần thiết kế quan hệ phân bổ rõ ràng, không suy luận từ shipment.
4. Tiếp tục các gói còn lại:
   - AI/OCR: test tài liệu CFS/LCL thật, schema validation, lỗi model, human confirmation.
   - Chứng từ: kiểm tra content thật, backup/restore, storage permissions, shared/object storage.
   - Tài chính/báo cáo: invoice/payment reconciliation, filters, exports.
   - Nghiệm thu: multi-user, security, seed/sample data, deployment config, end-to-end.
5. Cập nhật tài liệu tiến độ và file ghi chú này sau mỗi nhóm công việc có thay đổi quan trọng.

## 8. Cách tiếp tục trong cuộc hội thoại mới

Đọc file này trước, sau đó:
1. Kiểm tra PR #3 và branch `feature/document-ai-ocr` để lấy HEAD thực tế (không mặc định HEAD trong ghi chú vẫn mới nhất).
2. Bắt đầu test OCR endpoint và đường đi Python → .NET AIRequest/AIResult → UI bằng bộ chứng từ CFS/LCL đã ẩn danh.
3. Tiếp tục từ mục **Kế hoạch tiếp theo**, ưu tiên xác nhận CI và kiểm thử traceability.
4. Mọi thay đổi phải commit lên branch hiện tại, không merge PR.
5. Sau khi làm xong một nhóm việc, cập nhật file này với commit SHA, test/CI run ID và phần việc còn lại.

## 9. Phạm vi dự án đã thống nhất

Các gói công việc chính cần hoàn thành:
1. Inbound: nhập từng phần, nhiều lần putaway, thiếu/thừa, đối chiếu receipt.
2. Traceability: cargo → shipment/container/receipt/location/movement history.
3. AI/OCR: tài liệu thật, cấu trúc đầu ra, lỗi model, xác nhận người dùng.
4. Documents: validation nội dung, backup/restore, quyền lưu trữ, shared/object storage.
5. Reports & finance: invoice/payment reconciliation, filters, exports.
6. Operational acceptance: multi-user, security, sample data, deployment, end-to-end.

Ưu tiên inbound và traceability trước. Không coi các nhóm trên là số lượt chat; mục tiêu là hoàn thiện và kiểm chứng từng gói nghiệp vụ.


## Chu kỳ 03 – OCR endpoint integration tests (12/12/2026 UTC+7)

- Lazy-load PaddleOCR trong `get_engine()`, để import FastAPI app không đòi runtime PaddleOCR nặng.
- TIFF nhiều frame được xử lý theo từng frame; giới hạn 15 frame. PDF vẫn giới hạn 15 trang.
- File ảnh/PDF hỏng trả HTTP 422; extension không hỗ trợ và upload rỗng được kiểm tra trước khi chạy OCR.
- Thêm `ai-services/document-ocr/tests/test_ocr_api.py` với TestClient + fake OCR engine, bao phủ PDF multi-page, TIFF multi-frame, ảnh đơn, file hỏng, extension sai và upload rỗng.
- CI cài các dependency test nhẹ, không cài PaddleOCR runtime trong job test.
- Commits: `a338af9`, `0dd9d1d`, `8e3ec72`, `d067908`.
- CI #550 run `48899033857` tìm thấy fixture lỗi: `app` không export `local_extraction`; đã sửa import fixture từ `ocr_ai` trong commit `d067908`. Bắt buộc đợi CI chạy lại trước khi coi test pass.
- Việc tiếp theo: kiểm chứng CI trên HEAD; sửa test nếu còn lỗi; sau đó kiểm tra mapping Python → .NET AIRequest/AIResult → UI, rồi xử lý page-aware extraction và bộ chứng từ CFS/LCL ẩn danh.
- Không dùng % tổng thể để đo tiến độ chu kỳ; giữ mốc 57% tạm thời đến khi audit trọng số. Không merge PR #3.


## Bổ sung vận hành bắt buộc – chống lặp kiểm tra (12/12/2026 UTC+7)

User phản ánh nhiều giờ bị tiêu tốn vì mỗi lần bị ngắt quãng lại phải lặp lại các bước kiểm tra, làm dự án không tiến đến hoàn thành. Từ đây AI tiếp quản phải tuân thủ:
- Không chạy lại CI/test đã pass nếu source trong phạm vi đó không thay đổi.
- Lưu bằng chứng theo cặp commit SHA + CI run ID; test pass trên SHA cũ không chứng minh SHA mới.
- Test-only change: ưu tiên job test liên quan; frontend-only: frontend; backend-only: .NET và MySQL nếu có thay đổi DB; full CI chỉ khi thay đổi cross-module/contract/dependency/migration/workflow/integration.
- Chỉ poll run hiện hành và dừng khi có kết quả cuối; không lặp poll các run cũ.
- Nếu workflow không trigger, xác minh event/SHA một lần, ghi rõ trạng thái và xử lý nguyên nhân; không tạo vòng kiểm tra vô tận.
- Mỗi luồng nghiệp vụ phải có Definition of Done, bằng chứng pass, rồi đánh dấu đóng và chuyển việc tiếp theo.
- Mỗi lần kết thúc phải cập nhật cả hai file, bao gồm HEAD, run ID, test count, kết quả, việc chưa xong và hành động kế tiếp.

### Bằng chứng CI gần nhất
- CI #552 / run `48899096568`, commit `d067908d131f5d425733ed9c6e624487327f9a7f`: React PASS; Python 22 tests PASS; .NET restore/build/test + MySQL migration PASS.
- Commit mới hơn `151f5abd673916e2f70172e0d0110ff4f980bda4` bổ sung 3 test: PDF >15 pages, TIFF >15 frames, blank OCR -> HTTP 422. Chưa có CI run xác nhận các test mới.
- PR #3 vẫn Open + Draft, chưa merge; HEAD `151f5abd673916e2f70172e0d0110ff4f980bda4`, mergeable true ở lần kiểm tra gần nhất.

### Kế hoạch tiếp theo
1. Chỉ xác nhận test Python mới trên commit `151f5ab`; không chạy lại .NET/React trừ khi CI cần do trigger toàn workflow.
2. Sau khi test pass, chuyển sang hợp đồng OCR Python → DocumentOcrController/AIRequest/AIResult → DocumentOcrPanel. Ưu tiên kiểm tra response HTTP lỗi, provider/model/warnings, history requestId và review linkage.
3. Tiếp theo mới xử lý chunk/page-aware extraction; tránh thay đổi nhiều tầng cùng lúc.
4. Giữ các bằng chứng CI #552 cho `d067908`; không xóa hoặc thay thế bằng kết quả mới không cùng SHA.


## Chu kỳ 03 – cập nhật tiếp sau khi thêm cảnh báo truncation (12/12/2026)

- Source HEAD mới nhất: `075db1ab4e36160762446694e1d354c6ef11dab1`.
- Đã thêm 3 endpoint tests ở `151f5ab`: PDF >15 trang, TIFF >15 frame, OCR text rỗng.
- Đã sửa contract để không âm thầm cắt OCR text:
  - API trả `fullTextTruncated`.
  - Khi vượt 50.000 ký tự, response có warning rõ rằng nội dung gửi AI/hiển thị bị giới hạn và cần xem các trang cuối.
  - UI hiển thị nhãn "Đã cắt ở 50.000 ký tự".
  - Thêm test cho văn bản OCR dài để xác nhận fullText giới hạn 50.000 ký tự + warning.
- Commits theo thứ tự: `151f5ab`, `f5ee7f6`, `1b8a347`, `b10056b`, `075db1a`.
- CI #552 / `48899096568` pass toàn bộ trên `d067908` (Python 22 tests, React, .NET/MySQL); đây là bằng chứng cho SHA đó, KHÔNG bao gồm các commit mới.
- Chưa có CI run/status mới trên `075db1a`. Không tự lặp lại CI #552 và không coi thay đổi mới đã pass. Do có thay đổi contract Python + UI, cần một CI run mới để nghiệm thu.
- Việc kế tiếp: trigger/xác nhận CI trên HEAD mới; sau đó kiểm tra luồng OCR history/review/reconciliation và tạo inbound draft. Khi CI pass thì đánh dấu gói OCR endpoint đã đóng, chỉ mở lại khi có bug/sample chứng từ thực tế.
- Quy tắc tiết kiệm thời gian: không poll các run cũ; không chạy lại nhóm test đã pass nếu source tương ứng không đổi; full CI chỉ khi có cross-module contract change như lần này. Cập nhật cả hai file trước khi dừng.


## CI #565 – trạng thái mới nhất để tiếp quản
- Run chính: `48899546344` – https://github.com/kimkhanhduy28/UI-SmartCFS/actions/runs/48899546344
- Source SHA: `5d332ff363fac64fc8df6fad8b6dea5436c3e3e5`, PR HEAD tại lần kiểm tra.
- React frontend SUCCESS.
- Python OCR SUCCESS **26/26 tests**; test long text truncation, blank OCR, PDF/TIFF page limit đều pass.
- .NET Restore SUCCESS; Build đang chạy; Test/MySQL migration pending.
- Có run #568 trên cùng SHA; không poll lặp. Tiếp quản chỉ kiểm tra run #565 đến khi kết thúc.
- Khi full CI pass, ghi kết quả cuối vào đây. Nếu .NET fail, chỉ sửa lỗi thực tế và chạy lại phần liên quan khi có khả năng; không chạy lại Python/React nếu source không đổi.

## Quy tắc cập nhật nhật ký không kích hoạt CI thừa
- Khi chỉ cập nhật tài liệu tiến độ/bàn giao, dùng commit message có `[skip ci]` để tránh tạo thêm một vòng full CI chỉ vì ghi nhật ký.
- Khi source hoặc workflow thay đổi, không dùng skip CI.
- HEAD hiện tại có thể tiến thêm do commit tài liệu; source SHA cần đối chiếu riêng trong log và CI.


### CI #565 – cập nhật bước hiện hành
- Sau lần ghi chú trước, .NET Build đã hoàn tất và bước **.NET Test đang chạy**.
- MySQL migration integration vẫn pending.
- Tiếp quản chỉ cần poll run `48899546344` đến kết quả cuối; không tạo run mới.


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


## Checkpoint tiếp quản – CI #583 PASS toàn bộ (12/12/2026 UTC+7)

- Run #583 / `48903288475`: https://github.com/kimkhanhduy28/UI-SmartCFS/actions/runs/48903288475
- Source SHA: `56f50f76a9b8a7c4b1954710e40443125db806b3`; PR HEAD lúc kiểm tra: `123b696afbb9c9840e72efc7274c70390228b0c9`.
- Cả ba jobs completed/success: React frontend, Python OCR, .NET backend.
- Log chi tiết: Python **26 tests PASS**; React `npm run build` PASS; .NET Build **0 Warning / 0 Error**; .NET unit tests **94 passed, 0 failed, 0 skipped**; MySQL migration integration **3 passed, 0 failed, 0 skipped**. Tổng **123 tests PASS** (không tính React build).
- Hai test mới 503/unavailable và 504/timeout đã pass; AIRequest được xác nhận persisted ở trạng thái Failed trong cả hai trường hợp.
- PR #3 vẫn Open + Draft, merged=false, mergeable=true ở lần kiểm tra. Không merge/đổi Draft.
- Cảnh báo không chặn: CS8604 nullable ở hai assertion MySQL integration; Node.js 20 deprecation, punycode/url deprecation, Vite chunk-size và warning cấu hình MySQL test container.
- Source và các test liên quan đã có bằng chứng; không chạy lại CI/test cùng phạm vi nếu không có source change.
- Các giới hạn chưa đóng: chưa có HTTP E2E qua ASP.NET host và Python OCR service; chưa có benchmark trên chứng từ CFS/LCL thật đã ẩn danh + ground-truth; PaddleOCR deployment runtime compatibility chưa xác nhận; page-aware/chunk extraction chưa triển khai; cancellation khi client chủ động hủy request cần thiết kế/test riêng.
- Việc kế tiếp: thiết lập bộ fixture chứng từ ẩn danh có ground-truth, sau đó kiểm thử E2E OCR → AIRequest/AIResult → review → reconciliation → inbound draft; giữ nguyên nguyên tắc không tự ghi tồn kho từ OCR. Trước khi đổi source, xác định rõ acceptance và chỉ chạy nhóm test bị ảnh hưởng.


## Checkpoint tiếp quản – CFS partial putaway test (12/12/2026 UTC+7)

- Source commit mới: `e51978fa39c01853e04dfcc6037f6374ce151653` – chỉ thay đổi test `EndToEndWarehouseWorkflowTests.cs`.
- Đã rà soát `InboundService.PutawayReceiptAsync`: có transaction Serializable; bắt buộc inspection mới nhất Completed; kiểm tra tổng putaway đã có + batch hiện tại không vượt ActualQuantity; chặn discrepancy chưa Resolved/CargoHold Active; kiểm tra cargo thuộc shipment, location active, pending count, capacity; ghi InventoryBalance + InventoryMovement; Partial cho tới khi mọi cargo kiểm đếm đủ số lượng thực tế, rồi Stored.
- Test E2E cũ chỉ putaway một lần toàn bộ; test mới `InboundReceiptSupportsMultiplePartialPutawaysAcrossLocations` cover receipt khai báo 10 nhưng actual 8, putaway 3 rồi 5 qua hai location; kỳ vọng Partial → Stored và ledger/tồn đúng 8 (3 + 5).
- Run lookup cho commit `e51978f...` theo push và pull_request đều trả rỗng. Chưa có CI evidence cho test mới; không chạy lặp test cũ, không diễn giải CI #583 trên source trước đó thành pass.
- PR #3 hiện Open + Draft, merged=false; mergeable=false tại lần kiểm tra. Giữ nguyên trạng thái, không rebase/merge tự động.
- Đánh giá tiến độ nghiệp vụ CFS: core workflows đã triển khai rộng nhưng chưa thể gọi hoàn thiện; còn thiếu acceptance E2E thật, MySQL concurrency cho putaway/transfer/count, đối chiếu thiếu/thừa và multi-receipt/multi-batch trên dữ liệu thực tế, role/permission UAT và triển khai storage/OCR.
- Bước tiếp: kiểm tra trigger CI đúng source SHA một lần nữa; nếu không có run, ghi rõ cần push/PR event từ GitHub để workflow kích hoạt (connector hiện không có dispatch workflow). Sau khi CI xác nhận test, tiếp tục test concurrency MySQL và discrepancy reconciliation.


## Checkpoint tiếp quản – xác định MVP kho CFS, thêm MySQL concurrent putaway (12/12/2026 UTC+7)

- Hai test commit chưa có CI evidence: `e51978fa39c01853e04dfcc6037f6374ce151653` (multi-batch across locations) và `179145e0b0573f3e9f64ab2d335d4d18725ff199` (MySQL concurrent putaway). Fetch workflow runs theo push/pull_request và combined status cho SHA mới trả rỗng. Không tuyên bố pass.
- MySQL test mới seed shipment/container/cargo/receipt/inspection + location, sau đó chạy hai DbContext đồng thời putaway 6+6 trên actual 10; mong một lệnh thành công, lệnh còn lại conflict, tồn 6, một IN movement, receipt Partial.
- Test hiện có đã cover nhiều điểm: InboundWorkflowTests có multi-batch, shortage reconciliation, declared-vs-actual discrepancy, latest reinspection, active hold/unresolved discrepancy gate, receipt-specific reconciliation và traceability. EndToEndWarehouseWorkflowTests cover inbound → outbound → handover. MySQL integration cover migration/index, concurrent picking, concurrent transfer.
- MVP kho CFS đề xuất bắt buộc: master data + capacity; shipment/container/BOL/cargo/receipt; inspection + discrepancy/hold; putaway; stock ledger/reservation; transfer; count/adjustment; outbound/picking/release/handover; traceability; role authorization/audit + basic stock reports.
- Phase 2 có thể lược/để sau nếu không thuộc yêu cầu hợp đồng: OCR/AI nâng cao, customer-tier pricing, dashboard/export tùy biến, object storage multi-instance, automation nâng cao. Billing/invoice chỉ cần MVP nếu vận hành CFS cần thu phí/lưu công nợ ngay trong hệ thống; nếu không có thể tích hợp/để phase 2.
- Chưa kết luận kho hoàn thiện. Việc tiếp: lấy CI cho hai test mới; thêm MySQL concurrent count-vs-transfer / count approval; chạy UAT theo vai trò trên luồng nhập → putaway → kiểm kê → xuất → bàn giao. Giữ PR Open + Draft.


## Checkpoint tiếp quản – CI #587/#588 đang chạy (12/12/2026)

- CI #585 push và #586 pull_request đã PASS cho source `e51978fa39c01853e04dfcc6037f6374ce151653`, bao gồm test partial putaway hai batch / nhiều vị trí.
- CI #587 push run `48904816391` và #588 pull_request run `48904825301` cho source `179145e0b0573f3e9f64ab2d335d4d18725ff199` đang in_progress. Frontend + Python job PASS, backend build PASS, .NET Test đang chạy, MySQL integration pending. Chưa kết luận source này PASS.
- Service audit: InventoryCountService Create/Approve/Cancel và InboundService Putaway, InventoryService CreateMovement đều mở Serializable transaction. Pending count blocks movement; available stock and reservation invariant are checked. Race behavior needs MySQL integration evidence.
- Tránh test concurrency count-vs-movement với kỳ vọng cố định một bên fail: tuần tự hóa hợp lệ có thể cho movement commit trước khi count snapshot hoặc count commit trước và block movement. Nếu thêm test, phải xác minh đúng trạng thái cuối và lịch sử theo thứ tự thực thi được điều khiển.
- Tiếp tục sau checkpoint: nhận kết quả #587/#588; nếu fail, xem job log và sửa đúng lỗi source; nếu pass, đánh dấu MySQL concurrent inbound putaway hoàn tất. Sau đó tập trung UAT end-to-end warehouse và quyền theo vai trò; giữ PR Open + Draft.


## Checkpoint – MySQL inbound concurrency PASS; count approval test awaits CI (12/12/2026)

- CI #587 push and #588 pull_request passed for source `179145e0b0573f3e9f64ab2d335d4d18725ff199`: backend build PASS, SQLite/API tests 95/95 PASS, MySQL integration 4/4 PASS, frontend build PASS, Python OCR tests PASS. The MySQL concurrent inbound putaway test verified only one of two simultaneous putaways of 6 against inspected quantity 10 commits; resulting on-hand 6, one IN movement, receipt Partial.
- The MySQL suite now covers migration/unique constraints, concurrent picking reservations, concurrent transfers and concurrent inbound putaway.
- Added MySQL concurrent count approval idempotency test in commit `443b5ecf1f4ac32871d5399f4aa24a87f218c34d`; then normalized nullable concurrency assertion values in commit `5a2ee29704d001a34a0cdcbade327af49b70fd23`. Workflow runs for these newer commits returned empty at this check; do not claim the new test passed until CI evidence arrives.
- Continue with count approval CI. If green, inventory-count approval now has direct MySQL concurrent coverage. Then focus on broader outbound MySQL release/cancel concurrency and complete operational UAT. PR #3 must remain Open + Draft, never merge automatically.


## 2026-12-12 — Tiếp tục kiểm thử đồng thời xuất kho

- Source commit mới: `1e32cdbf3fadaed007055dcca46ee1b2df2306b2`.
- PR #3 HEAD đã cập nhật tới commit này; PR vẫn Open + Draft, chưa merge.
- Bổ sung test MySQL `ConcurrentOutboundReleaseDeductsStockAndWritesOutboundMovementExactlyOnce` trong `tests/UI.SmartCFS.MySqlIntegrationTests/MySqlMigrationTests.cs`.
- Test tạo dữ liệu xuất kho hợp lệ: đơn ReadyForRelease, inspection Completed/Passed, release check Passed, picking task Completed đủ lượng, tồn kho đã giữ đủ. Hai DbContext độc lập gọi Released đồng thời.
- Kỳ vọng: đúng một request thành công, request còn lại nhận xung đột cạnh tranh hợp lệ; on-hand/reserved về 0 một lần; ReleasedQuantity = 10; chỉ có một movement OUT.
- CI #593 (push, run `48906787859`) và #594 (pull_request, run `48906793348`) đang chạy tại thời điểm ghi chú. Chưa xác nhận test mới PASS.
- Baseline trước thay đổi: CI #591/#592 PASS trên source `5a2ee29704d001a34a0cdcbade327af49b70fd23`; .NET 95/95, MySQL 4/4, React build và Python OCR helper đều PASS.
- Việc tiếp theo: đọc kết quả CI #593/#594; xử lý lỗi nếu có; sau đó kiểm thử đồng thời tạo biên bản bàn giao và tiếp tục kiểm thử truy vết outbound. Giữ PR Open + Draft.


## 2026-12-12 — Kết quả CI test đồng thời giải phóng đơn xuất

- Commit kiểm thử: `1e32cdbf3fadaed007055dcca46ee1b2df2306b2`.
- CI #593 (push, run `48906787859`) và #594 (pull_request, run `48906793348`) đã hoàn tất SUCCESS.
- Log backend ở cả hai run xác nhận: .NET build 0 lỗi; bộ test .NET 95/95 PASS; MySQL integration 6/6 PASS. React production build và Python OCR helper cũng PASS.
- Test mới `ConcurrentOutboundReleaseDeductsStockAndWritesOutboundMovementExactlyOnce` PASS trên MySQL: hai DbContext gọi giải phóng cùng lúc, chỉ một request thành công; tồn thực tế và giữ chỗ chỉ trừ một lần; ReleasedQuantity cập nhật đúng; chỉ có một movement OUT.
- Phát hiện một cảnh báo analyzer xUnit2013 do dùng Assert.Equal để kiểm tra số phần tử. Đã sửa thành `Assert.Single(movement)` trong commit `762dc5bf6de41778384c3b0e5588bf2869b4c61a`. CI cho commit dọn cảnh báo chưa xuất hiện tại thời điểm cập nhật.
- Tiến độ ước lượng giữ ở **57%** (ước lượng độ bao phủ code, không phải % nghiệm thu hoặc production-ready). Chưa tăng % khi các luồng nghiệp vụ và UAT thực tế còn cần xác minh.
- PR #3 vẫn Open + Draft, chưa merge.
- Tiếp theo: xác nhận CI commit cleanup; bổ sung kiểm thử MySQL chống tạo hai biên bản bàn giao đồng thời và hoàn thiện truy vết từ đơn xuất tới bàn giao; OCR mẫu CFS/LCL thật và kiểm thử triển khai vẫn là hạng mục mở.


## 2026-12-12 — Thêm test đồng thời tạo biên bản bàn giao

- Source mới nhất: `a46f5990876d49846269e64b54b2f3e19732ab6d`.
- Test đồng thời giải phóng đơn xuất đã PASS trên source `1e32cdbf3fadaed007055dcca46ee1b2df2306b2`: CI #593/#594 thành công; .NET 95/95, MySQL 6/6, React và OCR helper đều PASS.
- Commit `762dc5bf6de41778384c3b0e5588bf2869b4c61a` dọn cảnh báo xUnit2013. CI #595/#596 đang chạy cho commit cleanup; frontend và Python đã PASS, backend còn chạy tại thời điểm ghi chú.
- Bổ sung test MySQL `ConcurrentHandoverCreationProducesOnlyOneRecordForReleasedOrder`: hai DbContext độc lập cùng tạo biên bản cho một đơn Released, kỳ vọng chỉ có một bản ghi bàn giao.
- Bộ nhận diện xung đột mong đợi được mở rộng để nhận mã MySQL duplicate-key 1062 bên cạnh deadlock/lock-timeout. Test bàn giao ở các commit `5c14c435...` và `a46f599...` mới hơn CI #595/#596, chưa có bằng chứng CI xác nhận.
- Tiến độ giữ **57%**; chưa tăng khi còn thiếu nghiệm thu rộng hơn. PR #3 vẫn Open + Draft, chưa merge.
- Tiếp theo: chờ CI cho source mới nhất, đọc log backend nếu lỗi; tiếp tục truy vết outbound và kiểm thử OCR bằng tài liệu CFS/LCL thật cùng kiểm thử triển khai.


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

 
### Tích hợp OpenAI cho phân hệ AI backend

- Đã bổ sung `OpenAIInferenceProvider` dùng OpenAI Responses API (`POST /v1/responses`), giữ nguyên Ollama provider.
- Chọn provider bằng `AI:Provider` (`openai` hoặc `ollama`); mặc định `ollama` để không làm thay đổi môi trường đang chạy.
- OpenAI API key đọc từ `AI:OpenAI:ApiKey` hoặc environment variable `OPENAI_API_KEY`; tuyệt đối không đưa key vào frontend hoặc Git.
- Model dùng tên model của yêu cầu AI; nếu tên trống thì fallback `AI:OpenAI:Model` hoặc `gpt-4.1-mini`.
- Responses request dùng `store=false`; response parser chỉ nhận nội dung `output_text`; lỗi API không trả lại response body nhạy cảm và giữ HTTP status/request ID.
- Đã thêm unit tests cho request/auth/parse, thiếu key và lỗi HTTP; cần chờ CI chạy và xác nhận .NET build/test.
- README cập nhật hướng dẫn PowerShell/User Secrets. OpenAI OCR trong Python OCR service là một pipeline riêng; thay đổi này tích hợp OpenAI vào chức năng chạy AI requests trong backend.
- Chưa có API key của người dùng và chưa thực hiện API call thật, chưa xác nhận usage/billing/model access; sau khi CI pass sẽ hướng dẫn người dùng cấu hình key tại máy.
- PR #3 tiếp tục Open + Draft; không merge vào main ở bước này.


### CI feedback – OpenAI backend provider

- CI #48912489733 phát hiện lỗi compile CS0246 trong `AIInferenceService.cs`: thiếu using `Microsoft.Extensions.Configuration` cho IConfiguration. Đây là lỗi compile, không phải lỗi API key hay OpenAI endpoint.
- Đã bổ sung namespace còn thiếu ở commit kế tiếp; cần xác nhận CI mới pass .NET build và test provider.


### Trạng thái kiểm thử OpenAI provider và CI

- Lỗi compile CS0246 do thiếu `using Microsoft.Extensions.Configuration;` đã được sửa ở commit `94e9a43c26acaf729827f71fa89c7f52156e0abb`.
- Run #48912489733 được tạo trước commit sửa namespace nên vẫn báo lỗi cũ; không dùng run này để đánh giá bản sửa.
- Run #48912918150 và lần rerun attempt 2 kết thúc failure trước khi runner khởi chạy: GitHub trả `runner_id=0`, `steps=[]` cho cả ba jobs. Đây là run không có log thực thi, chưa phải bằng chứng code build/test fail.
- Commit code mới nhất trước checkpoint: `36a72199e4b2045bf4748f6c9525b023bfbc09cd`; cần trigger lại CI khi runner hoạt động để xác nhận .NET build, unit tests OpenAI provider, React build và Python OCR tests.
- Chưa có API key trong môi trường kiểm thử; chưa gọi OpenAI thật hoặc xác nhận billing/model access.
