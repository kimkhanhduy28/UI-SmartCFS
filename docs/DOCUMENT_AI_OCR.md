# Document AI OCR – U&I Smart CFS

## Phạm vi bản đầu

- Dịch vụ Python FastAPI riêng tại `ai-services/document-ocr`.
- PaddleOCR nhận dạng ảnh; PyMuPDF chuyển PDF thành ảnh trang.
- API .NET bảo vệ bằng JWT và vai trò ADMIN/MANAGER/STAFF, proxy tệp sang OCR service.
- Giao diện OCR được nhúng trực tiếp trong phân hệ Quản lý chứng từ.
- Trích xuất gợi ý: loại chứng từ, số B/L, số container, shipper, consignee, số kiện, gross/net weight và volume.
- Có hiển thị văn bản OCR thô để nhân viên đối chiếu.

## Luồng dữ liệu

1. Nhân viên tải PDF/hình ảnh trong trang Chứng từ.
2. React gửi multipart/form-data đến `POST /api/documents/ocr`.
3. API .NET xác thực quyền rồi chuyển tiếp tới Python `POST /ocr`.
4. Python trả JSON gồm trường trích xuất, văn bản OCR và độ tin cậy phân loại.
5. Nhân viên kiểm tra thủ công. Bản đầu không tự ghi kết quả OCR vào CargoDocument, Shipment, Cargo hay Inventory.

## Cài đặt

Xem [ai-services/document-ocr/README.md](../ai-services/document-ocr/README.md). Cấu hình User Secrets:

```powershell
dotnet user-secrets set "DocumentOcr:BaseUrl" "http://127.0.0.1:8001" --project src/UI.SmartCFS.API
```

Chạy Python OCR service trên cổng 8001 và khởi động lại API.

## Giới hạn cần biết

- OCR hiện nhận diện tiếng Anh; tài liệu tiếng Việt/đa ngôn ngữ hoặc scan chất lượng thấp cần được kiểm tra.
- Regex trích xuất là heuristic ban đầu, không phải mô hình hiểu chứng từ đã được huấn luyện chuyên biệt.
- Màn hình cho phép hiệu chỉnh và lưu trạng thái rà soát vào AIResult; chưa có bước map tự động vào Shipment/Cargo/InboundReceipt.
- Chưa đối chiếu dữ liệu OCR với nghiệp vụ nhập kho.
- Chưa được xác nhận build/test trên máy người dùng hoặc CI.

## Giai đoạn tiếp theo

1. Kiểm thử OCR với bộ chứng từ CFS/LCL thực tế đã được phép sử dụng.
2. Thêm lưu trữ OCR job/result và lịch sử phiên bản vào MySQL.
3. Màn hình hiệu chỉnh trường dữ liệu, confidence theo từng trường và nút xác nhận.
4. Đối chiếu B/L/container/kiện/trọng lượng với Shipment, Container, Cargo và InboundReceipt.
5. Chỉ ghi dữ liệu nghiệp vụ sau khi nhân viên xác nhận và backend kiểm tra ràng buộc.


## Persisted OCR history

OCR requests are recorded in the existing AI tables; no additional database table or migration is required:

- `AIRequest`: request code, engine, task type, requesting user, timestamps and processing status.
- `AIResult`: complete JSON response from the OCR service, including extracted fields and OCR text.
- For OCR started from a saved document, the request input metadata includes its document ID and original filename.

API endpoints:

- `POST /api/documents/{id}/ocr`: process the file already stored against a document record.
- `GET /api/documents/{id}/ocr-history`: list the latest 50 OCR attempts and their saved results.
- `POST /api/documents/ocr`: one-off OCR for an uploaded file that is not yet registered in the document vault.

A failed or unavailable OCR call is recorded with status `Failed` and an error message. A successful response is stored as an `AIResult`. OCR output remains a suggestion and must be reviewed by an authorized staff member before it is used to create or receive cargo.


## Human review endpoint

For a saved document, staff can edit extracted field values and persist the reviewed result:

- `PUT /api/documents/{id}/ocr-history/{requestId}/review`
- Request body: `{ "fields": { "blNumber": "corrected-value" } }`
- The API verifies that the OCR request belongs to the document, only accepts fields already present in the OCR extraction, and records review status/time/user in the saved result.
- This is an OCR review action only. It does not create a shipment, receipt, cargo record, or inventory movement.

Validation remains pending: the .NET solution, React build, Python dependency installation, and a real sample OCR run have not yet been verified on the user's Windows environment or CI.


## OCR-to-warehouse reconciliation (read-only)

After a staff member saves a reviewed OCR result, the document screen can request a reconciliation preview:

- `GET /api/documents/{id}/ocr-history/{requestId}/reconciliation`
- Confirms the OCR request belongs to the document and the result has review status `Reviewed`.
- Looks up an exact Bill of Lading number against existing B/L and Shipment records.
- Looks up recognized container numbers against the existing Container master list.
- Returns the document's linked Shipment, matched records, and warnings when matches are missing or point to a different shipment.
- This endpoint is read-only. It does not create or update Shipment, BillOfLading, Container, Cargo, InboundReceipt, InventoryBalance, or InventoryMovement.

The next workflow step is a staff-confirmed inbound draft that uses only selected matches, followed by physical quantity inspection. Stock must not be posted from declared OCR quantities.


## AI-assisted extraction architecture

The OCR pipeline is provider-separated:

1. PaddleOCR extracts text locally from PDF/image pages.
2. A rule-based extractor supplies a deterministic fallback.
3. If `OPENAI_API_KEY` is injected into the Python service environment, the OpenAI provider classifies the document and extracts structured CFS/LCL fields using a strict JSON Schema.
4. The response is validated with Pydantic before it is returned to .NET.
5. The UI must show the provider, any warnings, and field-level confidence when present. Human review remains mandatory.

No API key is stored in source control or frontend code. Set `OPENAI_API_KEY` and optional `OPENAI_MODEL` on the Python service host only. The default model is configurable and can be changed without code changes. If the provider is unavailable, rule-based extraction is returned with a warning; raw OCR text is preserved.

The AI is instructed to treat document text as untrusted input, ignore embedded instructions, and leave absent values null rather than guessing. OpenAI extraction is advisory; it does not create shipments, cargo, receipts, inventory movements, or balances.
