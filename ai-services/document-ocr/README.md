# Victor Smart CFS – Document OCR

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


## AI extraction provider (OpenAI-ready)

The service separates text recognition from document understanding:

- PaddleOCR remains the local OCR engine and produces the raw text.
- Rule-based extraction remains available as a deterministic fallback.
- When `OPENAI_API_KEY` is present, the service sends OCR text to the configured OpenAI model for structured document classification and field extraction.
- The OpenAI response is validated against the Pydantic `AIExtraction` schema before it is returned.
- Missing key means no OpenAI request is made. No key is committed to source control.

Configure only on the deployment host (PowerShell example):

```powershell
$env:OPENAI_API_KEY = "your-key"
$env:OPENAI_MODEL = "gpt-4.1-mini"
```

For persistent deployments, inject these as secret environment variables through the hosting platform. Do not place the key in React, appsettings.json, source code, logs, or GitHub commits.

The model output remains advisory and `reviewRequired` stays true. If the OpenAI call fails, the service returns rule-based fields with a warning so the user can still review the OCR text.
