# Backend

ASP.NET Core trên .NET 10. Các lệnh chạy bằng PowerShell từ thư mục gốc của dự án.

## Cài đặt

Cài .NET SDK 10. Nếu không muốn cài vào máy, có thể đặt SDK trong thư mục `.dotnet` của dự án (Git bỏ qua thư mục này) rồi thay `dotnet` bằng `.\.dotnet\dotnet.exe`.

## Chạy

```powershell
dotnet run --project backend/Fms.Api --launch-profile Fms.Api
```

## Tài khoản mẫu

Hai lệnh chỉ chạy trong môi trường Development với PostgreSQL cục bộ. Lệnh đầu tạo bộ tài khoản mẫu. Lệnh thứ hai cập nhật bộ tài khoản mẫu đã có và giữ nguyên ID. Chọn một lệnh phù hợp với cơ sở dữ liệu hiện tại.

```powershell
$accountFile = Join-Path ([System.IO.Path]::GetTempPath()) 'fms-sample-accounts.txt'
dotnet run --project backend/Fms.Api --launch-profile Fms.Api -- --seed-local-accounts $accountFile
dotnet run --project backend/Fms.Api --launch-profile Fms.Api -- --reset-local-passwords $accountFile
```

Mật khẩu là tên đăng nhập ghép với hậu tố `123`. Xem mật khẩu trong tệp đầu ra.

| Tên đăng nhập | Tên hiển thị | Vai trò | Khoa | Phạm vi |
| --- | --- | --- | --- | --- |
| `superadmin` | Super Admin (mẫu) | Super Admin | Toàn trường | |
| `truongkhoa.khmt` | Trưởng khoa KHMT (mẫu) | Trưởng khoa | Khoa học máy tính | |
| `photruongkhoa.khmt` | Phó Trưởng khoa KHMT (mẫu) | Phó Trưởng khoa | Khoa học máy tính | `training` |
| `truongbomon.khmt` | Trưởng Bộ môn KHMT (mẫu) | Trưởng Bộ môn | Khoa học máy tính | Công nghệ thông tin |
| `giangvien.khmt` | Giảng viên KHMT (mẫu) | Giảng viên | Khoa học máy tính | |
| `giaovu.khmt` | Giáo vụ Khoa KHMT (mẫu) | Giáo vụ Khoa | Khoa học máy tính | |
| `adminit.khmt` | Admin IT KHMT (mẫu) | Admin IT | Khoa học máy tính | |
| `truongkhoa.ttnt` | Trưởng khoa TTNT (mẫu) | Trưởng khoa | Trí tuệ nhân tạo và khoa học dữ liệu | |

## Cấu trúc

| Dự án | Trách nhiệm | Schema |
| --- | --- | --- |
| `Fms.Api/` | Khởi động, cấu hình và đăng ký các module | |
| `Fms.Shared/` | Migration, kiểm tra PostgreSQL, kiểm tra header, phản hồi lỗi và hợp đồng người dùng hiện tại | `fms_migrations` |
| `Modules/Faculties/` | Khoa và bộ môn | `fms_faculties` |
| `Modules/Accounts/` | Tài khoản, đăng nhập và phân quyền | `fms_access` |
| `Modules/Dashboard/` | Số liệu, cảnh báo, hồ sơ chờ xử lý và báo cáo | `fms_dashboard` |
| `Tests/` | Kiểm thử API, migration và ranh giới giữa các module | |

## Thêm module

1. Tạo dự án trong `backend/Modules/<Tên>/` và thêm vào `backend/Fms.slnx`. Chỉ tạo các thư mục cần dùng như `Endpoints/`, `Services/`, `Models/`, `Data/`, `Interfaces/`, `Migrations/`. Đặt namespace theo thư mục.
2. Để các kiểu nội bộ ở mức `internal`. Công khai hợp đồng trong `Interfaces/` và lớp tĩnh `<Tên>Module` để đăng ký dịch vụ và định tuyến. Thêm tham chiếu dự án theo các hợp đồng module cần dùng.
3. Cấp schema riêng cho module. Khi cần dữ liệu của module khác, lưu ID và đọc qua hợp đồng công khai. Khai báo tệp SQL trong `Migrations/` là tài nguyên nhúng với tên logic `Fms.Migrations/%(Filename)%(Extension)`.
4. Gọi đăng ký dịch vụ và định tuyến trong `Fms.Api/Program.cs`, đồng thời thêm assembly của module vào lệnh gọi migrator.
5. Bổ sung kiểm thử phân quyền theo vai trò và phạm vi. Cập nhật danh sách dự án trong `Architecture.Tests` và thêm `AGENTS.md` theo mẫu ở `handoff/MODULE_TEMPLATE.md`.

## Migration cơ sở dữ liệu

Thêm tệp SQL vào `backend/Modules/<Tên>/Migrations/`. Đặt tên theo mẫu `yyyyMMddHHmm_ten.sql` và chọn phiên bản lớn hơn các phiên bản hiện có, duy nhất trong toàn bộ ứng dụng.

Khi khởi động với cấu hình PostgreSQL, migrator gom các tệp từ các assembly đã đăng ký và chạy migration chưa được ghi nhận theo thứ tự phiên bản, mỗi tệp trong một giao dịch. Khi cần thay đổi tiếp, hãy thêm tệp mới để giữ nguyên checksum của các tệp đã áp dụng.

## Kiểm tra

```powershell
dotnet format backend/Fms.slnx --verify-no-changes
dotnet build backend/Fms.slnx -warnaserror
dotnet test --solution backend/Fms.slnx
```

Các bài kiểm thử cần PostgreSQL sẽ được bỏ qua nếu chưa đặt `FMS_TEST_DB`. Chúng tự tạo và xóa database tạm.

```powershell
$env:FMS_TEST_DB = 'Host=127.0.0.1;Port=5432;Database=postgres;Username=fms;Password=mat_khau_local'
```
