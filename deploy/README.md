# Vận hành FMS trên máy chủ

Tài liệu dành cho người cài đặt và chăm sóc FMS tại trường. Cách chạy trên máy lập trình nằm trong [README](../README.md).

## 1. Các phần trên máy chủ

| Phần | Vị trí | Ghi chú |
| --- | --- | --- |
| Web server | Cổng 443 | Nhận HTTPS, gửi các trang trong `frontend/dist`, chuyển `/api/` cho backend. Mẫu: [nginx.conf](nginx.conf) |
| Backend | `127.0.0.1:5080` | Chỉ web server gọi vào. Không mở cổng này ra ngoài |
| PostgreSQL 16 | Cổng 5432 | Chỉ backend và lệnh sao lưu gọi vào |
| ClamAV (`clamd`) | `127.0.0.1:3310` | Quét mã độc tệp tải lên. Chỉ backend gọi vào, vì ai gọi được cũng điều khiển được dịch vụ |

Mỗi phần chạy và khởi động lại riêng.

## 2. Cấu hình backend

Đặt bằng biến môi trường của tài khoản chạy backend. Không ghi mật khẩu vào mã nguồn.

| Biến | Giá trị |
| --- | --- |
| `ASPNETCORE_ENVIRONMENT` | `Production` |
| `AllowedHosts` | Tên miền của FMS, ví dụ `fms.example.edu.vn` |
| `ConnectionStrings__Fms` | Chuỗi kết nối PostgreSQL |
| `Sso__ClientId`, `Sso__ClientSecret`, `Sso__AllowedHostedDomains__0` | Đăng nhập Google, xem [README](../README.md#đăng-nhập-google) |
| `Auth__FirstAdminEmail` | Email của Admin IT đầu tiên, chỉ cần cho lần chạy đầu |
| `Proxy__TrustedAddresses__0` | Địa chỉ IP của web server mà backend nhìn thấy. Cùng máy thì đặt `127.0.0.1` |
| `SessionKeys__Folder` | Thư mục giữ khóa của phiên đăng nhập |
| `Files__Folder` | Thư mục giữ tệp PDF tải lên |
| `VirusScan__Host`, `VirusScan__Port` | Địa chỉ của ClamAV. Cùng máy thì đặt `127.0.0.1`. Bỏ trống cổng thì dùng 3310 |
| `SchoolData__Folder` | Thư mục nhận tệp CSV của các phòng |

- Thiếu `Proxy__TrustedAddresses__0` thì đăng nhập Google hỏng vì backend tưởng địa chỉ là HTTP, và lịch sử thao tác ghi mọi người cùng một địa chỉ IP. Chỉ ghi địa chỉ của web server thật.
- Thiếu `SessionKeys__Folder` thì mọi người có thể bị đăng xuất mỗi khi backend khởi động lại.
- Thiếu `VirusScan__Host` thì FMS từ chối mọi tệp tải lên.
- Ba thư mục `SessionKeys__Folder`, `Files__Folder` và `SchoolData__Folder` nằm ngoài mã nguồn và ngoài thư mục web. Chỉ tài khoản chạy backend và Admin IT được đọc. Người đọc được khóa phiên có thể giả một phiên đăng nhập.
- Backend mở tối đa 60 kết nối tới PostgreSQL, thấp hơn mức 100 mặc định của PostgreSQL. Đổi bằng `Maximum Pool Size` trong chuỗi kết nối. Chạy nhiều backend thì tổng số phải thấp hơn `max_connections`.

Trong Google, đăng ký callback `https://<tên miền>/api/v1/auth/sso/callback`.

Sau khi cài, kiểm tra:

1. `https://<tên miền>/api/health/ready` trả về 200.
2. Đăng nhập bằng Google thành công, và dòng đăng nhập trong **Lịch sử thao tác** có địa chỉ IP của máy đang dùng, không phải `127.0.0.1`.
3. Khởi động lại backend, tải lại trang mà không phải đăng nhập lại.
4. Tải một tệp PDF lên thành công. Dừng ClamAV rồi tải lại thì FMS báo chưa quét được mã độc.

## 3. Quét mã độc tệp tải lên

Cài ClamAV gồm `clamd` (quét) và `freshclam` (cập nhật mẫu mã độc mỗi ngày). FMS chỉ lưu tệp khi `clamd` trả lời tệp sạch. Đặt trong `clamd.conf`:

```text
TCPSocket 3310
TCPAddr 127.0.0.1
StreamMaxLength 2000M
MaxFileSize 2000M
MaxScanSize 2000M
MaxScanTime 200000
AlertExceedsMax yes
```

- FMS không giới hạn dung lượng tệp, nhưng ClamAV không quét được tệp trên 2 GB. FMS từ chối tệp mà ClamAV không quét hết.
- Bốn giới hạn mặc định của ClamAV thấp hơn nhiều, có bản chỉ 25 MB. Giữ `StreamMaxLength` không lớn hơn `MaxFileSize`, và luôn bật `AlertExceedsMax`. Nếu không, ClamAV có thể báo sạch cho một tệp chưa quét hết.
- `clamd` cần khoảng 2 GB bộ nhớ cho mẫu mã độc.
- Trong lúc tải lên, tệp nằm tạm ở thư mục tạm của tài khoản chạy backend (đổi bằng `ASPNETCORE_TEMP`), rồi `clamd` giữ thêm một bản ở `TemporaryDirectory` của nó. Mỗi ổ đĩa đó cần đủ chỗ cho các tệp lớn tải lên cùng lúc.
- Vì không giới hạn dung lượng, hãy theo dõi chỗ trống của ổ đĩa chứa `Files__Folder` và ổ sao lưu.
- Tệp tải lên trước khi bật tính năng này chưa được quét. Quét một lần bằng `clamdscan --fdpass <thư mục tệp>`.

## 4. Nạp dữ liệu của các phòng

Đặt các tệp CSV mới vào thư mục dữ liệu, rồi Admin IT mở **Dữ liệu các phòng** và bấm **Nạp lại dữ liệu**. Màn hình hiện số dòng đã nhận hoặc từng dòng lỗi, và những người không còn trong danh sách nhân sự nhưng vẫn vào được FMS. Sau lần nạp đầu tiên, bấm **Cấp vai trò Giảng viên** ở màn hình này để mọi giảng viên trong danh sách dùng được FMS; các vai trò khác cấp từng người ở **Người dùng và quyền**. Backend cũng nạp thư mục này mỗi lần khởi động. Mẫu tệp nằm trong [README backend](../backend/README.md#dữ-liệu-của-các-phòng).

## 5. Sao lưu

`scripts/backup.mjs` lưu cơ sở dữ liệu, các tệp tải lên và khóa phiên. Máy chạy lệnh cần Node.js và công cụ dòng lệnh của PostgreSQL 16 (`pg_dump`, `pg_restore`, `psql`).

| Biến | Giá trị |
| --- | --- |
| `PGHOST`, `PGPORT`, `PGUSER`, `PGDATABASE` | Kết nối tới PostgreSQL |
| `PGPASSWORD` hoặc `PGPASSFILE` | Mật khẩu. Nên dùng tệp mật khẩu chỉ tài khoản chạy sao lưu đọc được |
| `FMS_FILES_FOLDER` | Cùng thư mục với `Files__Folder` |
| `FMS_KEYS_FOLDER` | Cùng thư mục với `SessionKeys__Folder`, có thể bỏ trống |
| `FMS_BACKUP_FOLDER` | Nơi giữ bản sao lưu, nên là ổ đĩa khác |
| `FMS_PG_BIN` | Thư mục chứa công cụ PostgreSQL, chỉ cần khi lệnh không nằm trong `PATH` |

```powershell
node scripts/backup.mjs
```

- Chạy mỗi đêm bằng Task Scheduler (Windows) hoặc cron (Linux), và chạy thêm trước mỗi lần nâng cấp.
- Lệnh trả về mã khác 0 khi có lỗi. Đặt lịch chạy để báo cho người phụ trách khi việc này xảy ra.
- FMS giữ mọi bản trong 30 ngày, sau đó giữ bản đầu tiên của mỗi tháng trong 5 năm. Bản mới nhất không bao giờ bị xóa.
- Mỗi tệp PDF chỉ lưu một lần trong thư mục `files` chung cho mọi bản. Đừng xóa thư mục này.
- Bản sao lưu có dữ liệu cá nhân. Giới hạn người đọc, và chép thêm một bản sang máy khác hoặc nơi khác.

## 6. Khôi phục và diễn tập

`scripts/restore.mjs` chỉ ghi vào một cơ sở dữ liệu mới còn trống và một thư mục tệp mới, nên không làm hỏng FMS đang chạy. Lệnh kiểm tra bản sao lưu còn nguyên và đủ tệp, rồi in số người dùng, số dòng lịch sử và thời điểm mới nhất.

```powershell
createdb fms_khoi_phuc
node scripts/restore.mjs D:\sao-luu\2026-12-27_020000 fms_khoi_phuc D:\fms\tep-khoi-phuc
```

Khi cần dùng bản khôi phục: dừng backend, đổi `Database` trong `ConnectionStrings__Fms` và đổi `Files__Folder` sang hai nơi mới, rồi khởi động lại. Giữ cơ sở dữ liệu cũ cho đến khi đã kiểm tra xong.

Diễn tập ít nhất mỗi học kỳ một lần: khôi phục vào một cơ sở dữ liệu thử, đối chiếu các con số lệnh in ra, ghi lại mất bao lâu, rồi xóa cơ sở dữ liệu thử.

## 7. Nâng cấp

1. Báo trước cho người dùng và dừng backend.
2. Chạy `node scripts/backup.mjs` và chờ dòng báo đã sao lưu.
3. Thay backend và nội dung của `frontend/dist` cùng lúc. Backend tự cập nhật cơ sở dữ liệu khi khởi động.
4. Mở `/api/health/ready` và thử đăng nhập.

Phiên bản cũ không chạy được với cơ sở dữ liệu đã cập nhật. Muốn quay lại, khôi phục bản sao lưu ở bước 2 theo mục 6 rồi chạy phiên bản cũ.
