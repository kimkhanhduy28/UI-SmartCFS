# Ghi chú tiếp tục dự án – UI Smart CFS

> Tài liệu bàn giao trạng thái để tiếp tục công việc khi cuộc hội thoại bị gián đoạn. Cập nhật lần gần nhất: 12/12/2026 (UTC+7).

## 1. Repo và trạng thái GitHub

- Repository: https://github.com/kimkhanhduy28/UI-SmartCFS
- Branch đang triển khai: `feature/document-ai-ocr`
- PR: [#3 – feat(document-ai): integrate AI OCR for cargo documents](https://github.com/kimkhanhduy28/UI-SmartCFS/pull/3)
- PR #3 vẫn **Open + Draft**, chưa merge. Không merge hoặc đổi trạng thái Draft nếu chưa có yêu cầu rõ ràng.
- Base branch: `main`
- HEAD ghi nhận khi tạo ghi chú: `8937ad6bdc56e8ede60b76297d0508d52ddf1ae3`
- PR có 74 commits, 31 changed files tại lần kiểm tra gần nhất.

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
- Đã tạo giao diện `frontend/ui-smart-cfs/src/modules/inbound/CargoTraceabilityPanel.tsx`.
- Đã thêm mục menu **Truy vết cargo** vào `frontend/ui-smart-cfs/src/App.tsx`.
- Đã thêm test `CargoTraceabilityReturnsLinkedInboundAndInventoryHistory` kiểm tra B/L, receipt, inspection, discrepancy, hold, movement và trường hợp không tìm thấy cargo.
- Các commit gần nhất:
  - `cfe5713` – API traceability service/controller/contract/DTO (các thay đổi được ghi thành các commit tuần tự trên branch).
  - `5ebeb8a` – giao diện tra cứu cargo.
  - `e1c46fd` – thêm trang vào menu ứng dụng.
  - `c8089fc` – test traceability.
  - `49ca1c2` – dọn biến query không sử dụng; HEAD hiện tại.

## 3. CI và kiểm thử – phải kiểm tra lại trước khi kết luận

### CI #458
- Run: https://github.com/kimkhanhduy28/UI-SmartCFS/actions/runs/48895860706
- Commit chạy: `1192b6b9d3f078daca074ed39069c69235b37d91`
- Kết quả: React frontend build SUCCESS; .NET Restore SUCCESS; .NET Build SUCCESS; Test SUCCESS; MySQL migration integration SUCCESS.
- Đây là kết quả cho commit cũ hơn, **không chứng minh các commit traceability mới đã pass CI**.

### CI #470 – mới nhất tại lúc ghi chú
- Run ID: `48896395409`
- Commit: `49ca1c28e1bfd4382184888c28e89aa4395f0f9b`
- Link: https://github.com/kimkhanhduy28/UI-SmartCFS/actions/runs/48896395409
- Trạng thái lúc kiểm tra: frontend SUCCESS; backend đang ở bước Initialize containers. Cần kiểm tra job status và kết quả .NET build/test, MySQL migration integration.
- CI #473 – run ID `48896455045`, commit `8937ad6` (HEAD tại thời điểm này), đang queued/in progress; link: https://github.com/kimkhanhduy28/UI-SmartCFS/actions/runs/48896455045. Frontend/backend cần được xác nhận hoàn tất.
- Nếu CI fail: lấy log, sửa nguyên nhân, commit lên đúng branch, chờ CI mới và kiểm tra lại. Không tuyên bố pass nếu chưa có kết quả success.
- Không tuyên bố đã chạy test local; chỉ báo kết quả được GitHub Actions xác nhận.

## 4. Các điểm kỹ thuật cần lưu ý khi tiếp tục

- `Cargo` chỉ có `ShipmentId`, không có `ReceiptId`. Quan hệ cargo–receipt hiện được xác định bởi `CargoInspection.InboundReceiptId`.
- Một shipment có thể có nhiều receipt. Tuyệt đối không hiển thị tất cả cargo của shipment vào từng receipt nếu không có liên kết nghiệp vụ.
- API traceability hiện truy vấn B/L theo shipment; receipts theo inspection của cargo; inspection/discrepancy/hold/movement/balance theo cargo.
- Cần kiểm tra thêm hiệu năng query và pagination nếu lịch sử movement/inspection lớn.
- Cần rà soát test mới có bao phủ trường hợp cargo nhiều receipt, nhiều inspection, không có receipt inspection, hold đã release và nhiều movement không.
- PR mergeable status từng báo false ngay sau commit; cần fetch PR info lại sau CI để xác nhận trạng thái thực tế. Không can thiệp merge.

## 5. Kế hoạch tiếp theo – ưu tiên theo thứ tự

1. **Xác nhận CI #470** cho toàn bộ thay đổi truy vết vừa thêm. Sửa mọi lỗi compile/test/integration.
2. Kiểm tra API traceability và UI thực tế; bổ sung tests cho cargo thuộc nhiều receipt, cargo chưa inspection, receipt không tồn tại, movement chronology và các quan hệ null.
3. Hoàn thiện inbound: đối chiếu cargo dự kiến theo từng receipt. Hiện cargo không có ReceiptId trực tiếp, nên nếu nghiệp vụ yêu cầu biết cargo được phân bổ vào receipt trước khi inspection thì cần thiết kế quan hệ phân bổ rõ ràng, không suy luận từ shipment.
4. Tiếp tục các gói còn lại:
   - AI/OCR: test tài liệu CFS/LCL thật, schema validation, lỗi model, human confirmation.
   - Chứng từ: kiểm tra content thật, backup/restore, storage permissions, shared/object storage.
   - Tài chính/báo cáo: invoice/payment reconciliation, filters, exports.
   - Nghiệm thu: multi-user, security, seed/sample data, deployment config, end-to-end.
5. Cập nhật tài liệu tiến độ và file ghi chú này sau mỗi nhóm công việc có thay đổi quan trọng.

## 6. Cách tiếp tục trong cuộc hội thoại mới

Đọc file này trước, sau đó:
1. Kiểm tra PR #3 và branch `feature/document-ai-ocr` để lấy HEAD thực tế (không mặc định HEAD trong ghi chú vẫn mới nhất).
2. Kiểm tra CI #470, #473 và các run mới hơn.
3. Tiếp tục từ mục **Kế hoạch tiếp theo**, ưu tiên xác nhận CI và kiểm thử traceability.
4. Mọi thay đổi phải commit lên branch hiện tại, không merge PR.
5. Sau khi làm xong một nhóm việc, cập nhật file này với commit SHA, test/CI run ID và phần việc còn lại.

## 7. Phạm vi dự án đã thống nhất

Các gói công việc chính cần hoàn thành:
1. Inbound: nhập từng phần, nhiều lần putaway, thiếu/thừa, đối chiếu receipt.
2. Traceability: cargo → shipment/container/receipt/location/movement history.
3. AI/OCR: tài liệu thật, cấu trúc đầu ra, lỗi model, xác nhận người dùng.
4. Documents: validation nội dung, backup/restore, quyền lưu trữ, shared/object storage.
5. Reports & finance: invoice/payment reconciliation, filters, exports.
6. Operational acceptance: multi-user, security, sample data, deployment, end-to-end.

Ưu tiên inbound và traceability trước. Không coi các nhóm trên là số lượt chat; mục tiêu là hoàn thiện và kiểm chứng từng gói nghiệp vụ.
