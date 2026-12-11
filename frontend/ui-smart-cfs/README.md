# U&I Smart CFS — Quản lý kho thông minh

## Phạm vi demo kho
- Dashboard: tổng số kho, mã hàng, tồn thực tế/khả dụng, giao dịch trong ngày và hàng đang hold.
- Danh mục: tạo kho, khu vực, vị trí, khách hàng, lô hàng và mã hàng qua API.
- Nhập kho, xuất kho, điều chuyển giữa các vị trí.
- Tồn kho theo mã hàng/vị trí và nhật ký giao dịch.
- Cảnh báo tồn thấp và hàng đang bị giữ.
- Kiểm kê: tạo phiếu, ghi nhận số thực tế, chốt phiếu và tự động điều chỉnh tồn.

## Chạy backend
1. Mở solution `UISmartCFS.slnx`.
2. Đặt connection string trong User Secrets của project API:
   `dotnet user-secrets set "ConnectionStrings:DefaultConnection" "<MYSQL_CONNECTION_STRING>" --project src/UI.SmartCFS.API`
3. Chạy migration hiện có:
   `dotnet ef database update --project src/UI.SmartCFS.Infrastructure --startup-project src/UI.SmartCFS.API`
4. Chạy API:
   `dotnet run --project src/UI.SmartCFS.API --launch-profile http`
5. Swagger: `http://localhost:5298/swagger`

## Chạy frontend
1. `cd frontend/ui-smart-cfs`
2. `npm install`
3. `npm run dev`
4. Mở địa chỉ Vite hiển thị trên terminal (mặc định http://localhost:5173).

Vite proxy chuyển các request `/api` tới API ở `http://localhost:5298`. Nếu đổi cổng backend, cập nhật `server.proxy` trong `vite.config.ts`.

## API nghiệp vụ kho
- `GET /api/dashboard/warehouse`
- `GET /api/warehouse-operations/balances`
- `GET /api/warehouse-operations/movements`
- `POST /api/warehouse-operations/receive`
- `POST /api/warehouse-operations/transfer`
- `POST /api/warehouse-operations/issue`
- `GET /api/warehouse-operations/smart-alerts`
- `GET /api/warehouse-catalog/cargoes|locations|warehouses`
- `POST /api/warehouse-admin/warehouses|zones|locations|customers|shipments|cargoes`
- `GET/POST /api/inventory-counts`, `POST /api/inventory-counts/{id}/details`, `POST /api/inventory-counts/{id}/complete`

## Lưu ý
- Cần có dữ liệu danh mục ban đầu (khách hàng, kho, khu, vị trí, shipment, cargo) trước khi ghi nhận nhập kho.
- Cấu hình kết nối MySQL bằng User Secrets; không đưa mật khẩu vào Git.
- Các luồng nghiệp vụ mới được triển khai trên nhánh `feature/warehouse-management`; chưa gộp vào `main`.
