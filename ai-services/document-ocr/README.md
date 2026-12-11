# U&I Smart CFS – Document OCR

Dịch vụ OCR nội bộ dùng PaddleOCR, nhận PDF/hình ảnh chứng từ và trả về văn bản cùng trường dữ liệu gợi ý. Kết quả chỉ là dữ liệu AI trích xuất, luôn cần nhân viên kiểm tra trước khi ghi vào nghiệp vụ kho.

## Chạy trên Windows

Yêu cầu Python 3.10–3.12. Từ thư mục `ai-services/document-ocr`:

```powershell
py -3.11 -m venv .venv
.\.venv\Scripts\Activate.ps1
python -m pip install --upgrade pip
pip install -r requirements.txt
uvicorn app:app --host 127.0.0.1 --port 8001
```

Kiểm tra: `http://127.0.0.1:8001/health`.

## Cấu hình API .NET

```powershell
dotnet user-secrets set "DocumentOcr:BaseUrl" "http://127.0.0.1:8001" --project src/UI.SmartCFS.API
```

Khởi động lại API sau khi cấu hình. OCR hỗ trợ PDF tối đa 15 trang, ảnh PNG/JPG/TIFF, tệp tối đa 20 MB. Bản đầu nhận diện tiếng Anh; tài liệu đa ngôn ngữ và bố cục phức tạp cần kiểm tra thủ công.

## Giới hạn an toàn nghiệp vụ

- Không tự tạo lô hàng, hàng hóa, tồn kho hoặc xác minh chứng từ.
- Không tự động xác nhận trường OCR.
- Người dùng phải kiểm tra và xác nhận dữ liệu trước khi nhập vào hồ sơ chứng từ.
- Trường không nhận diện được trả về null; không tự suy đoán.
