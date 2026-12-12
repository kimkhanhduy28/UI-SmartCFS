# Victor Smart CFS

Hệ thống quản lý vận hành Container Freight Station (CFS), định hướng Modular Monolith.

## Công nghệ

- Backend: ASP.NET Core Web API trên .NET 10
- Kiến trúc: Clean Architecture + Modular Monolith
- ORM: Entity Framework Core
- Database: MySQL 8
- Frontend: React, TypeScript, Vite, Ant Design
- Authentication: JWT + BCrypt
- CI: GitHub Actions (build backend và frontend)

## Cấu trúc

```text
src/
  UI.SmartCFS.API/             # HTTP API, authentication, middleware
  UI.SmartCFS.Application/     # DTOs và service contracts
  UI.SmartCFS.Domain/          # Domain entities
  UI.SmartCFS.Infrastructure/  # EF Core, persistence, service implementations
frontend/victor-smart-cfs/         # React application
ai-services/                   # Future AI model services
docs/                          # Architecture and requirements
```

## Tiến độ dự án

Theo dõi tiến độ triển khai và các tiêu chí nghiệm thu tại [docs/PROJECT_PROGRESS.md](docs/PROJECT_PROGRESS.md). Tỷ lệ trên dashboard là ước tính phát triển, không thay thế kết quả build và kiểm thử.

Khi cần tiếp tục công việc sau khi cuộc hội thoại bị gián đoạn, hãy đọc [docs/CONTINUATION_NOTES.md](docs/CONTINUATION_NOTES.md) để xem branch/PR, commit gần nhất, CI, phần đã hoàn thành và kế hoạch tiếp theo.

## Phân hệ

- Identity & RBAC: đăng ký, đăng nhập, vai trò, quyền và quản trị người dùng.
- Master Data: khách hàng, kho, khu vực và vị trí kho.
- Inbound: shipment, container, bill of lading, phiếu nhập và cargo.
- Inventory: tồn kho, giao dịch nhập/xuất/điều chuyển và kiểm kê.
- Inspection: kiểm tra hàng, sai lệch và cargo hold.
- Outbound: đơn xuất, picking, kiểm tra, release checks và bàn giao.
- Documents: hồ sơ chứng từ, xác minh và lịch sử phiên bản.
- Billing: danh mục dịch vụ, bảng giá, phí, hóa đơn và thanh toán.
- AI: quản lý yêu cầu AI, kết quả và cảnh báo.
- Reports & Audit: báo cáo tồn kho/sức chứa theo kho và vị trí, nhật ký thao tác ADMIN.

## Cấu hình bí mật

Không commit connection string, JWT signing key hoặc mật khẩu quản trị vào Git.

Backend đọc các cấu hình sau từ .NET User Secrets hoặc environment variables:

- `ConnectionStrings:DefaultConnection`
- `Jwt:Key` (Base64, tối thiểu 32 bytes)
- `Jwt:Issuer`
- `Jwt:Audience`
- `BootstrapAdmin:Username` (tùy chọn)
- `BootstrapAdmin:Email` (tùy chọn)
- `BootstrapAdmin:FullName` (tùy chọn)
- `BootstrapAdmin:Password` (tùy chọn, tối thiểu 12 ký tự)

Bootstrap admin chỉ tạo tài khoản ADMIN nếu đủ bốn cấu hình BootstrapAdmin và hệ thống chưa có thành viên ADMIN. Seeder không ghi đè mật khẩu của tài khoản hiện có. Nếu không cấu hình BootstrapAdmin, hệ thống chỉ tạo role và permission; cần thiết lập tài khoản quản trị qua quy trình triển khai an toàn trước khi vận hành.

## Chạy backend

1. Cài .NET 10 SDK và MySQL 8.
2. Tạo database riêng cho ứng dụng.
3. Thiết lập các giá trị bí mật bằng .NET User Secrets trong project API.
4. Chạy:

```bash
dotnet restore UISmartCFS.slnx
dotnet build UISmartCFS.slnx
dotnet run --project src/UI.SmartCFS.API
```

Swagger được bật trong Development. Health endpoint: `/health`.

## Chạy frontend

```bash
cd frontend/victor-smart-cfs
npm ci
npm run dev
```

Mặc định frontend gọi API tại `http://localhost:5298/api`. Có thể ghi đè bằng biến môi trường `VITE_API_URL`.

## Lưu trữ chứng từ\n\nMặc định tệp được lưu tại `App_Data/documents` dưới thư mục chạy API, không được phục vụ trực tiếp như static files. Có thể đổi vị trí bằng cấu hình `Documents:StorageRoot` trong User Secrets/environment variables. Thư mục này đã được thêm vào `.gitignore`; cần cấu hình backup và quyền ghi thư mục khi triển khai. API upload: `POST /api/documents/{id}/file` (multipart field `file`); tải xuống: `GET /api/documents/{id}/file`. Mỗi lần upload tạo một phiên bản chứng từ và đưa trạng thái xác minh về Pending.\n\n## Dữ liệu mẫu DEV/DEMO

Sau khi tạo database riêng có tên chứa `_demo` hoặc `_dev` và áp dụng migrations, có thể nạp bộ dữ liệu mẫu bằng script [database/seed/demo-cfs-sample.sql](database/seed/demo-cfs-sample.sql). Đọc [hướng dẫn seed](database/seed/README.md) trước khi chạy. Script không xóa hoặc ghi đè dữ liệu hiện có; tuyệt đối không chạy trên production.

## Tích hợp AI qua OpenAI API hoặc Ollama

Backend hỗ trợ chọn một provider bằng cấu hình `AI:Provider`:

**OpenAI API** (khuyến nghị khi muốn dùng model trên nền tảng OpenAI):

PowerShell:
```powershell
setx OPENAI_API_KEY "YOUR_OPENAI_API_KEY"
dotnet user-secrets set "AI:Provider" "openai" --project src/UI.SmartCFS.API
dotnet user-secrets set "AI:OpenAI:Model" "gpt-4.1-mini" --project src/UI.SmartCFS.API
```

Mở terminal mới sau khi chạy `setx`. Có thể dùng `$env:OPENAI_API_KEY="..." ` cho phiên PowerShell hiện tại. Key chỉ được đọc ở backend, không đặt trong frontend hoặc commit vào Git. OpenAI provider gọi Responses API và không lưu response phía nhà cung cấp (`store=false`).

**Ollama local** (không cần OpenAI key):
```bash
dotnet user-secrets set "AI:Provider" "ollama" --project src/UI.SmartCFS.API
dotnet user-secrets set "AI:Ollama:BaseUrl" "http://localhost:11434" --project src/UI.SmartCFS.API
```

Sau khi cấu hình, khởi động lại backend. Khi tạo yêu cầu AI, nhập đúng tên model của provider đang chọn (ví dụ `gpt-4.1-mini` với OpenAI hoặc `qwen2.5:3b` với Ollama), loại tác vụ và dữ liệu đầu vào rồi chọn **Chạy AI**. Kết quả được lưu vào AIResult; các quyết định nghiệp vụ vẫn cần nhân viên rà soát.

Nếu backend và Ollama chạy trên hai máy/containers khác nhau, thay `localhost` bằng địa chỉ mà backend có thể truy cập. Không expose Ollama trực tiếp ra Internet. Kết quả AI chỉ có tính hỗ trợ, không tự động quyết định phân loại, giữ hàng, xuất hàng hoặc tính phí.

## Lưu ý triển khai

- Các API nghiệp vụ yêu cầu JWT.
- API quản trị Identity và Audit giới hạn ADMIN.
- AI hỗ trợ chạy suy luận qua Ollama API tương thích local; cấu hình endpoint bằng User Secrets/environment variables. Kết quả được lưu vào AIResult và phải được nhân viên rà soát trước khi áp dụng.
- Documents hỗ trợ upload/download tệp tối đa 20 MB với các định dạng PDF, ảnh, Office và CSV; tệp lưu ngoài web root trong local storage, metadata và lịch sử phiên bản lưu trong MySQL. Có thể cấu hình `Documents:StorageRoot`; cần dùng shared/object storage khi triển khai nhiều API instances.
- Báo cáo tải trọng/thể tích hiện ước tính theo tỷ lệ số lượng hàng, không phải dữ liệu cảm biến thực tế.
- Cần chạy build, integration tests, security review và kiểm thử nghiệp vụ với dữ liệu mẫu trước khi triển khai production.
