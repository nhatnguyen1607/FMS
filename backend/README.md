# Backend

ASP.NET Core trên .NET 10. Các lệnh chạy bằng PowerShell từ thư mục gốc của dự án.

## Cài đặt

Cài .NET SDK 10. Nếu không muốn cài vào máy, có thể đặt SDK trong thư mục `.dotnet` của dự án (Git bỏ qua thư mục này) rồi thay `dotnet` bằng `.\.dotnet\dotnet.exe`.

## Chạy

```powershell
dotnet run --project backend/Fms.Api --launch-profile Fms.Api
```

## Migration cơ sở dữ liệu

Thêm tệp SQL vào thư mục `backend/Fms.Api/Features/<tính năng>/Migrations/`. Đặt tên theo mẫu `yyyyMMddHHmm_ten.sql` và chọn phiên bản lớn hơn các phiên bản hiện có, duy nhất trong toàn bộ ứng dụng.

Khi khởi động với cấu hình PostgreSQL, API chạy các migration chưa được ghi nhận theo thứ tự phiên bản, mỗi tệp trong một giao dịch. Không sửa tệp đã áp dụng. Khi cần thay đổi tiếp, hãy thêm tệp mới.

## Kiểm tra

```powershell
dotnet format backend/Fms.slnx --verify-no-changes
dotnet build backend/Fms.slnx -warnaserror
dotnet test --solution backend/Fms.slnx
```

Kiểm thử phân quyền cần PostgreSQL và bị bỏ qua nếu chưa đặt `FMS_TEST_DB`. Kiểm thử tự tạo một database tạm rồi xóa, không đụng tới database `fms`.

```powershell
$env:FMS_TEST_DB = 'Host=127.0.0.1;Port=5432;Database=postgres;Username=fms;Password=mat_khau_local'
```
