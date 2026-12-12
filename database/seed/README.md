# Dữ liệu mẫu Smart CFS

Bộ seed này tạo dữ liệu demo có liên kết khóa ngoại để kiểm tra các màn hình danh mục, nhập kho, kiểm tra hàng, tồn kho, chứng từ và phí dịch vụ.

## An toàn trước khi chạy

- Chỉ chạy trên database DEV/DEMO đã tạo riêng, ví dụ `smartcfs_demo` hoặc `ui_smartcfs_dev`.
- Script chỉ thực hiện INSERT khi tên database có một segment `_demo` hoặc `_dev`. Nếu không khớp, toàn bộ INSERT được bỏ qua.
- Chạy migration trước khi seed.
- Script không xóa dữ liệu, không cập nhật bản ghi hiện có và có thể chạy lại nhiều lần. Bản ghi được nhận diện bằng mã `DEMO-`.
- Không chạy trên production. Không dùng dữ liệu cá nhân thật; email/số điện thoại là dữ liệu giả dành cho demo.
- Script chỉ tạo metadata chứng từ, không tạo file đính kèm thật.

## Nội dung được tạo

| Nhóm | Mã mẫu | Mục đích |
|---|---|---|
| Khách hàng | `DEMO-CUS-001..002` | Hai khách hàng demo |
| Kho / khu / vị trí | `DEMO-WH-01`, `DEMO-A`, `DEMO-Q` | Khu hàng đạt và khu cách ly |
| Shipment / container / B/L | `DEMO-SHP-001..002`, `DEMO-CONT-001..002`, `DEMO-BL-001..002` | Hai lô LCL |
| Phiếu nhập / cargo | `DEMO-RCV-001..002`, `DEMO-CGO-001..003` | Ba dòng hàng liên kết hai phiếu nhập |
| Kiểm tra / sai lệch / hold | `DEMO-INSP-001..003`, `DEMO-DIS-001`, `DEMO-HOLD-001` | Hai dòng đạt, một dòng thiếu 2 thùng đang bị giữ |
| Tồn / movement | `DEMO-RCV-001..002` | 160 thùng đã putaway tại hai vị trí |
| Đơn xuất | `DEMO-OUT-001` | Đơn Pending 20 thùng; chưa reserve tồn, cần duyệt/picking qua UI/API |
| Chứng từ | `DEMO-DOC-001..002` | Metadata B/L và Packing List, chưa có file |
| Billing | `DEMO-STO`, `DEMO-RATE-STO-001`, `DEMO-CHG-001` | Phí lưu kho mẫu ở trạng thái Pending |

Cargo thiếu số lượng được giữ ở trạng thái Active và không có tồn khả dụng. Hai cargo đạt kiểm tra được ghi nhận tồn kho và movement IN tương ứng.

## Cách chạy

1. Tạo database riêng, ví dụ `smartcfs_demo`.
2. Cấu hình `ConnectionStrings:DefaultConnection` trỏ đúng database demo và chạy backend một lần để EF Core áp dụng migrations (hoặc chạy lệnh `dotnet ef database update` với đúng startup project/configuration).
3. Từ thư mục gốc repository, chạy:

```bash
mysql -h 127.0.0.1 -u YOUR_DB_USER -p smartcfs_demo < database/seed/demo-cfs-sample.sql
```

Nhập mật khẩu khi MySQL hỏi; không ghi mật khẩu vào file script hoặc Git.

4. Đọc bảng kết quả cuối script để kiểm tra số bản ghi theo từng nhóm. Chạy lại script lần nữa; số lượng phải giữ nguyên. CI của repository cũng kiểm tra việc chạy seed hai lần trên MySQL disposable để phát hiện bản ghi trùng.

## Giới hạn có chủ đích

Không seed đơn xuất, picking, release, bàn giao hoặc thanh toán đã hoàn tất. Những nghiệp vụ này cần được tạo qua API/UI để backend thực hiện kiểm tra tồn, giữ hàng, trạng thái, reservation và ledger. Tạo trực tiếp các bản ghi đó bằng SQL sẽ dễ tạo ra trạng thái không nhất quán và làm sai kết quả demo.
