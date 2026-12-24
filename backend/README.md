# Backend FMS

Backend dùng ASP.NET Core trên .NET 10 và PostgreSQL 16. Chạy các lệnh từ thư mục gốc của dự án. Có thể thay `dotnet` bằng `.\.dotnet\dotnet.exe` nếu dùng SDK cục bộ.

```powershell
dotnet run --project backend/Fms.Api --launch-profile Fms.Api
```

Cấu hình PostgreSQL bằng `ConnectionStrings:Fms`. Các migration chạy khi khởi động. Dùng cơ sở dữ liệu mới cho bộ migration này.

## Đăng nhập

Cấu hình `Sso:ClientId`, `Sso:ClientSecret` và `Sso:AllowedHostedDomains` cho Google. Người dùng cần có phân quyền để mở phiên. Người dùng mới được ghi nhận khi đăng nhập lần đầu.

## Tài khoản mẫu

Bảy tài khoản dùng để thử trên máy lập trình, không có mật khẩu. Chúng chỉ được tạo trong `Development`, khi bật `Auth:EnableSampleAccounts` và PostgreSQL nằm trên máy (`localhost`, `127.0.0.1` hoặc `::1`). Profile `Fms.Api` đã bật cờ này.

| Mã | Vai trò | Phạm vi |
| --- | --- | --- |
| `adminit` | Admin IT | Toàn trường |
| `truongkhoa.khmt` | Trưởng khoa | Khoa học máy tính |
| `photruongkhoa.khmt` | Phó Trưởng khoa | Khoa học máy tính, mảng Đào tạo |
| `truongbomon.khmt` | Trưởng Bộ môn | Khoa học máy tính, Bộ môn mẫu |
| `giangvien.khmt` | Giảng viên | Khoa học máy tính |
| `giaovu.khmt` | Giáo vụ Khoa | Khoa học máy tính |
| `truongkhoa.ttnt` | Trưởng khoa | Trí tuệ nhân tạo và khoa học dữ liệu |

## Bảng nền tảng

Trong schema `public`, module Faculties sở hữu `faculties` và `departments`. Module Accounts sở hữu `users`, `assignments` và `audit_logs`. Mỗi module ghi vào bảng của mình. Các module có thể đọc và tham chiếu năm bảng nền tảng.

Đặt migration trong `backend/Modules/<Tên>/Migrations/` theo mẫu `yyyyMMddHHmm_ten.sql`, dùng phiên bản lớn hơn các phiên bản hiện có. Giữ nguyên các tệp đã áp dụng để checksum còn hiệu lực.

## Kiểm tra

```powershell
dotnet build backend/Fms.slnx -warnaserror
dotnet format backend/Fms.slnx --verify-no-changes
dotnet test --solution backend/Fms.slnx
```

Các bài kiểm thử PostgreSQL tạo cơ sở dữ liệu tạm và tự dọn dẹp. Chúng được bỏ qua khi chưa đặt `FMS_TEST_DB`.
