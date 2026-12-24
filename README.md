# FMS VKU

Cổng quản lý nghiệp vụ cấp Khoa của Trường Đại học Công nghệ Thông tin và Truyền thông Việt – Hàn. FMS có đăng nhập bằng tài khoản/mật khẩu và Google Workspace. Dashboard của tài khoản đăng nhập lấy dữ liệu PostgreSQL theo quyền và Khoa đang chọn. Bản xem trước Development dùng dữ liệu minh họa. Xem [hợp đồng API và bảng nguồn Dashboard](docs/module-01-api.md#nguồn-postgresql).

## 1. Chuẩn bị môi trường

| Công cụ | Yêu cầu |
| --- | --- |
| Git | Lấy mã nguồn và quản lý phiên bản. |
| Node.js và npm | Node.js `22.13+` trong dòng 22, hoặc `24+`. Frontend dùng React 19, TypeScript và Vite 7. |
| .NET SDK | SDK 10.x để build ASP.NET Core `net10.0`. |
| Docker và Docker Compose | Dùng khi cần chạy PostgreSQL 16 cục bộ. |

Các lệnh bên dưới dùng **PowerShell**. Chạy từ thư mục gốc của dự án, trừ khi có ghi khác. Nếu đã có mã tại `D:\FMS`, mở PowerShell ở đó và bỏ qua bước clone.

```powershell
git clone 'URL_REPOSITORY_CUA_BAN' FMS
Set-Location .\FMS
node --version
npm.cmd --version
dotnet --list-sdks
```

Nếu máy đang dùng SDK cục bộ tại `D:\FMS\.dotnet`, thay `dotnet` bằng `& .\.dotnet\dotnet.exe` khi chạy từ thư mục gốc. Trên bản clone mới, cài .NET SDK 10 bằng công cụ cài đặt của hệ điều hành.

Cài dependencies lần đầu và chạy lại sau khi lockfile hoặc tệp `.csproj` thay đổi:

```powershell
npm.cmd --prefix .\frontend ci
dotnet restore .\backend\Fms.Api\Fms.Api.csproj
```

Bật kiểm tra Git một lần sau khi clone:

```powershell
git config core.hooksPath .githooks
```

## 2. Chạy cục bộ

### Xem Module 1 bằng dữ liệu mô phỏng

Chạy `npm.cmd --prefix .\frontend run dev`, mở [Dashboard mô phỏng](http://localhost:5173/dashboard-preview) và chọn **Vai trò mô phỏng**. Có thể vào từ màn hình đăng nhập bằng **Xem trước bảng điều hành**. Luồng này chạy bằng frontend, dùng dữ liệu mẫu và chỉ mở trong dev server. Xem phạm vi bàn giao trong [kế hoạch Module 1](docs/module-01-plan.md).

### Chạy luồng xác thực

Mở hai cửa sổ PowerShell từ thư mục gốc.

**Cửa sổ 1 · Backend**

```powershell
dotnet run --project .\backend\Fms.Api\Fms.Api.csproj --launch-profile Fms.Api
```

Profile `Fms.Api` chạy ở `http://localhost:5080`, đặt môi trường `Development` và bật demo.

**Cửa sổ 2 · Frontend**

```powershell
npm.cmd --prefix .\frontend run dev
```

Mở [trang đăng nhập](http://localhost:5173/login) và chọn **Trải nghiệm bản demo**. Tài khoản demo dùng phiên cookie và chạy được với cấu hình mặc định, không cần PostgreSQL hay tài khoản VKU. Giữ hai cửa sổ mở và nhấn `Ctrl+C` trong cửa sổ tương ứng để dừng.

### Đăng nhập bằng tài khoản trong PostgreSQL

Sau khi cấu hình `ConnectionStrings:Fms`, API tự chạy các migration để tạo bảng và thêm bốn Khoa mặc định vào cơ sở dữ liệu lần đầu. Có thể tạo tám tài khoản thử cho đủ vai trò bằng lệnh sau. Chạy từ thư mục gốc dự án bằng profile `Development`.

```powershell
$accountFile = Join-Path (Get-Location) 'outputs\fms-local-accounts.txt'
dotnet run --project .\backend\Fms.Api\Fms.Api.csproj --launch-profile Fms.Api -- --seed-local-accounts $accountFile
```

Mật khẩu tài khoản mẫu là tên đăng nhập ghép với `123`. Lệnh chỉ chạy trong Development với PostgreSQL local, ghi mật khẩu vào file đã được Git bỏ qua và lưu hash trong PostgreSQL. Với tài khoản mẫu đã có, thay `--seed-local-accounts` bằng `--reset-local-passwords` để đưa tên đăng nhập, vai trò và mật khẩu về đúng bộ chuẩn. Danh sách tài khoản nằm trong [hướng dẫn backend](backend/README.md#tài-khoản-mẫu). Chạy API bình thường rồi đăng nhập tại `/login`. Super Admin vào **Quản lý Khoa** và Trưởng khoa mở **Tài khoản và quyền** trong sidebar để quản lý quyền của Khoa mình.

Trên máy đã được chuẩn bị sẵn ở `D:\FMS`, cấu hình `backend/Fms.Api/appsettings.Local.json` trỏ tới PostgreSQL thử riêng trên `127.0.0.1:55432`. Sau khi khởi động lại máy, có thể mở lại chính dữ liệu này trong một cửa sổ PowerShell, rồi chạy API và frontend theo các bước trên.

```powershell
& 'C:\Program Files\PostgreSQL\19\bin\postgres.exe' -D 'D:\FMS\.qa\postgres-access' -h 127.0.0.1 -p 55432
```

| Địa chỉ | Dùng để kiểm tra |
| --- | --- |
| [Frontend](http://localhost:5173/login) | Màn hình đăng nhập. Vite chuyển tiếp `/api` đến `http://127.0.0.1:5080`. |
| [API health](http://localhost:5080/api/health) | Trạng thái tiến trình backend. |
| [API readiness](http://localhost:5080/api/health/ready) | Kiểm tra PostgreSQL nếu đã cấu hình chuỗi kết nối. |
| [Tùy chọn đăng nhập](http://localhost:5173/api/v1/auth/options) | Kiểm tra kết nối frontend–backend và trạng thái SSO/demo. |

### Cổng đang được sử dụng

Nếu các địa chỉ kiểm tra ở trên đã phản hồi từ FMS, dùng phiên đang chạy hoặc dừng phiên cũ bằng `Ctrl+C` tại cửa sổ đã khởi động. Có thể tra PID của tiến trình đang lắng nghe bằng lệnh sau:

```powershell
netstat -ano | Select-String ':(5080|5173)\s+\S+\s+LISTENING'
```

Để chạy frontend trên cổng khác, dùng `npm.cmd --prefix .\frontend run dev -- --port 5174`. Nếu đổi cổng backend, đặt `FMS_API_TARGET=http://127.0.0.1:<cổng_mới>` trong `frontend/.env.local` rồi khởi động lại Vite.

## 3. PostgreSQL và SSO

### PostgreSQL cục bộ

Tạo tệp `.env` tại thư mục gốc dự án với mật khẩu phát triển của bạn:

```dotenv
FMS_POSTGRES_PASSWORD=thay_bang_mat_khau_local
```

```powershell
docker compose up -d postgres
docker compose ps
```

Trong cửa sổ chạy backend, đặt chuỗi kết nối rồi chạy lại backend:

```powershell
$env:ConnectionStrings__Fms = 'Host=127.0.0.1;Port=5432;Database=fms;Username=fms;Password=thay_bang_mat_khau_local'
dotnet run --project .\backend\Fms.Api\Fms.Api.csproj --launch-profile Fms.Api
```

Mật khẩu trong chuỗi kết nối phải khớp với `.env`. Docker Compose đọc tệp `.env`, còn backend nhận cấu hình từ biến môi trường hoặc .NET User Secrets. Khi cơ sở dữ liệu sẵn sàng, `/api/health/ready` trả HTTP `200`. `docker compose stop postgres` dừng dịch vụ và giữ dữ liệu trong volume `fms-data`.

### SSO với tài khoản VKU

Backend sử dụng **OpenID Connect Authorization Code + PKCE** với cookie phiên `HttpOnly`. Sau khi có cấu hình từ đơn vị quản trị SSO của trường, đưa thông tin kết nối vào biến môi trường của backend hoặc .NET User Secrets. Dùng môi trường `Development` để đọc User Secrets khi chạy cục bộ.

| Biến môi trường | Khóa User Secrets | Giá trị |
| --- | --- | --- |
| `Sso__Authority` | `Sso:Authority` | `https://accounts.google.com` cho Google Workspace. |
| `Sso__ClientId` | `Sso:ClientId` | Mã ứng dụng OIDC do trường cấp. |
| `Sso__ClientSecret` | `Sso:ClientSecret` | Secret của ứng dụng OIDC. |
| `Sso__AllowedHostedDomains__0` | `Sso:AllowedHostedDomains:0` | Miền Workspace xác nhận bởi VKU. Thêm chỉ số `1`, `2` nếu áp dụng nhiều miền. |
| `Auth__EnableDemo` | `Auth:EnableDemo` | Chế độ demo chỉ khả dụng khi đặt `true` trong `Development`. |
| `ConnectionStrings__Fms` | `ConnectionStrings:Fms` | Chuỗi kết nối PostgreSQL khi cần. |

Tạo OAuth Client ID loại **Web application** trong Google Auth Platform. Đăng ký callback local `http://localhost:5173/api/v1/auth/sso/callback` và callback HTTPS của bản triển khai. Trưởng khoa hoặc Super Admin tạo tài khoản có đúng email VKU và cấp vai trò trước. Backend kiểm tra email đã xác minh, miền `hd` và dùng Google `sub` để liên kết danh tính với tài khoản FMS. Quyền và Khoa lấy từ PostgreSQL. Đăng xuất kết thúc phiên tại FMS.

## 4. Build và xem thử bản Release

```powershell
npm.cmd --prefix .\frontend ci
npm.cmd --prefix .\frontend run build
dotnet build .\backend\Fms.Api\Fms.Api.csproj -c Release
dotnet publish .\backend\Fms.Api\Fms.Api.csproj -c Release -o .\backend\Fms.Api\bin\publish
```

| Đầu ra | Vị trí |
| --- | --- |
| Frontend tĩnh, đã kiểm tra TypeScript | `frontend/dist/` |
| Backend Release | `backend/Fms.Api/bin/Release/net10.0/` |
| Backend đóng gói để triển khai | `backend/Fms.Api/bin/publish/` |

Để xem thử bản build frontend, giữ backend chạy và dùng `npm.cmd --prefix .\frontend run preview -- --port 4173 --strictPort`, rồi mở [http://localhost:4173/login](http://localhost:4173/login).

Khi triển khai, phục vụ `frontend/dist/` và API qua cùng một origin HTTPS. Reverse proxy chuyển tiếp `/api/*` về ASP.NET Core và chuyển các route frontend như `/login` hoặc `/dashboard` về `index.html`. Đặt `AllowedHosts` cho tên miền triển khai, cấu hình forwarded headers từ reverse proxy tin cậy để callback SSO giữ đúng scheme và host, rồi cung cấp cấu hình kết nối qua môi trường máy chủ. Profile `Development` dùng cho chạy cục bộ.

Ví dụ lệnh chạy API đã publish phía sau reverse proxy trên cùng máy:

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Production'
$env:AllowedHosts = 'fms.ten-mien-cua-ban.vn'
dotnet .\backend\Fms.Api\bin\publish\Fms.Api.dll --urls http://127.0.0.1:5080
```

## 5. Quy định màu và chữ

Dùng các biến trong [tokens.css](frontend/src/styles/tokens.css) khi viết CSS cho frontend. Phông chữ mặc định là **Be Vietnam Pro**, được phục vụ cùng ứng dụng.

| Token | Màu | Dùng cho |
| --- | --- | --- |
| `--color-primary` | `#2F4A8A` | Xanh VKU cho nút chính, liên kết, mục đang chọn và focus. |
| `--color-primary-dark` | `#1B2C56` | Nền sidebar và hover của nút chính. |
| `--color-accent` | `#F39C1F` | Điểm nhấn cam. Chữ trên nền cam dùng màu tối. |
| `--color-danger` | `#C8202F` | Lỗi, quá hạn và thao tác nguy hiểm như xóa. |
| `--color-page` | `#F5F7FB` | Nền trang và các vùng nội dung. |
| `--color-surface` | `#FFFFFF` | Bề mặt thẻ, bảng và header. |
| `--color-border` | `#E1E6F0` | Viền thẻ, đường phân cách và kẻ bảng. |
| `--color-tint` | `#EAEFF8` | Đầu bảng, nền hover của dòng và các vùng xanh nhạt. |
| `--color-text` | `#1B2438` | Tiêu đề và nội dung chính. |
| `--color-text-muted` | `#5A6478` | Mô tả và chú thích. |
| `--color-success` | `#1E7A4C` | Chữ trạng thái thành công, ví dụ **Đã duyệt**. |
| `--color-success-surface` | `#E6F4EC` | Nền nhạt của trạng thái thành công. |
| `--color-warning` | `#8A5300` | Chữ trạng thái cảnh báo, ví dụ **Chờ duyệt**. |
| `--color-warning-surface` | `#FEF3E0` | Nền nhạt của trạng thái cảnh báo. |
| `--color-danger-surface` | Đỏ 7% pha trắng | Nền nhạt của thông báo lỗi. |

- Tỷ lệ định hướng toàn hệ thống là **60% nền sáng/trắng, 30% xanh, 7% cam, 3% đỏ**. Dùng màu đỏ khi có nội dung hoặc hành động phù hợp với trạng thái nguy hiểm.
- Chữ nền cam dùng `--color-text`. Bảng màu FMS ghi nhận chữ trắng trên cam có tương phản khoảng **2,19:1**.
- Nút chính mặc định dùng xanh VKU. Mọi trạng thái thành công, cảnh báo, lỗi hoặc quá hạn đều có nhãn chữ để người dùng nhận biết khi khó phân biệt màu.
- Ảnh cổng trường dùng trên màn hình đăng nhập lấy từ [trang giới thiệu VKU](https://vku.udn.vn/vi/gioi-thieu/).

## 6. Cấu trúc mã nguồn và Git

| Vị trí | Nội dung |
| --- | --- |
| `frontend/src/app/` | Khung React và điều hướng theo phiên. |
| `frontend/src/features/auth/` | Trang đăng nhập và API client xác thực. |
| `frontend/src/features/dashboard/` | Module 1 gồm giao diện theo vai trò, dữ liệu mock và adapter HTTP. |
| `frontend/src/styles/` | Token màu, phông chữ, layout và style thành phần. |
| `frontend/public/` | Ảnh cổng trường, logo và banner FMS. |
| `backend/Fms.Api/Features/Auth/` | OIDC, cookie phiên và API xác thực. |
| `backend/Fms.Api/Infrastructure/` | Kết nối và kiểm tra sức khỏe PostgreSQL. |
| `compose.yaml` | Dịch vụ PostgreSQL cho môi trường phát triển. |
| `docs/` | Kế hoạch triển khai và hợp đồng API Module 1. |
| `outputs/` | Tài liệu và tệp xuất cục bộ, đã được Git bỏ qua. |

Đưa mã nguồn, file cấu hình mẫu và `frontend/package-lock.json` lên Git. Lưu cấu hình máy cá nhân trong `.env`, `frontend/.env.local` hoặc .NET User Secrets. `.gitignore` đã loại trừ tài liệu xuất, dependencies, cache và thư mục build.

Sau khi có Git repository, kiểm tra quy tắc bằng `git check-ignore -v -- outputs/` và chạy `git status --short` trước khi commit. Nếu một repo đã theo dõi `outputs/` từ trước, `git rm -r --cached -- outputs/` sẽ bỏ theo dõi thư mục trong commit tiếp theo và vẫn giữ file trên máy.

## 7. Quy trình Git và kiểm tra tự động

1. Tạo nhánh mới từ `main`, đặt tên như `feat/lecturer-search` hoặc `fix/login-timeout`. Không commit hay push lên `main`.
2. Viết commit theo Conventional Commits, ví dụ `feat(lecturers): add search`. Dòng đầu tối đa 72 ký tự, không có dấu chấm cuối.
3. Push nhánh, mở pull request và chờ `CI passed` báo đạt rồi mới gộp.

Loại commit và nhánh được dùng: `feat`, `fix`, `docs`, `style`, `refactor`, `perf`, `test`, `build`, `ci`, `chore`, `revert`. Dòng ghi đồng tác giả và tên công cụ AI bị chặn trong commit, tên nhánh, pull request, tên file và nội dung thêm mới.

| Nơi kiểm tra | Nội dung |
| --- | --- |
| Khi commit | Tên nhánh, nội dung commit, file bí mật, lint phần đã sửa |
| Khi push | Chặn `main`, kiểm tra lại mọi commit trong nhánh |
| Trên GitHub | Các quy tắc Git, quét khóa bí mật, lint, kiểm thử, build, thư viện có lỗ hổng |

Khi gộp pull request, chọn **Create a merge commit**. Kiểu **Squash and merge** có thể tự thêm dòng đồng tác giả.

Lệnh kiểm tra từng phần nằm trong [README backend](backend/README.md) và [README frontend](frontend/README.md). Quy tắc viết code nằm trong [AGENTS.md](AGENTS.md), cách giao việc nằm trong [handoff](handoff/README.md).
