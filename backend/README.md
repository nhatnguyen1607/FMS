# Backend FMS

Backend dùng ASP.NET Core trên .NET 10 và PostgreSQL 16. Chạy các lệnh từ thư mục gốc của dự án. Có thể thay `dotnet` bằng `.\.dotnet\dotnet.exe` nếu dùng SDK cục bộ.

```powershell
dotnet run --project backend/Fms.Api --launch-profile Fms.Api
```

Cấu hình PostgreSQL bằng `ConnectionStrings:Fms`. Các migration chạy khi khởi động. Dùng cơ sở dữ liệu mới cho bộ migration này.

## Đăng nhập

Cấu hình `Sso:ClientId`, `Sso:ClientSecret` và `Sso:AllowedHostedDomains` cho Google. Người dùng cần có phân quyền để mở phiên. Người dùng mới được ghi nhận khi đăng nhập lần đầu.

## Admin IT đầu tiên

Cơ sở dữ liệu mới chưa có Admin IT. Đặt `Auth:FirstAdminEmail` (biến môi trường `Auth__FirstAdminEmail`) là email Google của người đó rồi khởi động backend. Khi chưa ai có quyền Admin IT, backend tìm hoặc tạo người dùng có email này, mở khóa nếu cần và cấp quyền. Khi đã có Admin IT, giá trị này không có tác dụng. Giá trị không phải email làm backend dừng khi khởi động.

Kiểm tra kỹ email trước khi khởi động: người có email này nhận toàn quyền. Nếu đã nhập sai khi cơ sở dữ liệu còn mới, sửa cấu hình, tạo lại cơ sở dữ liệu rồi khởi động lại.

Người được tạo theo cách này tạm lấy email làm tên. Tên Google thay thế ở lần đăng nhập đầu tiên.

## API quản trị

Địa chỉ gốc là `/api/v1`. Chỉ Admin IT và Trưởng khoa dùng được. Trưởng khoa chỉ làm việc trong Khoa của phân quyền đang chọn. Yêu cầu thay đổi dữ liệu cần header `X-FMS-Request: 1`.

| Đường dẫn | Việc | Ai được dùng |
| --- | --- | --- |
| `GET /faculties` | Danh sách Khoa | Admin IT, Trưởng khoa |
| `POST /faculties`, `PUT`, `DELETE /faculties/{id}` | Thêm, đổi tên, xóa Khoa | Admin IT |
| `GET /departments` | Danh sách Bộ môn | Admin IT, Trưởng khoa |
| `POST /departments`, `PUT`, `DELETE /departments/{id}` | Thêm, đổi tên, xóa Bộ môn | Admin IT, Trưởng khoa |
| `GET /users` | Tìm, lọc và phân trang người dùng | Admin IT, Trưởng khoa |
| `PATCH /users/{id}/status` | Khóa, mở khóa | Admin IT |
| `POST /users/{id}/assignments`, `DELETE /assignments/{id}` | Cấp, thu hồi quyền | Admin IT, Trưởng khoa |

`GET /users` nhận `search`, `facultyId`, `departmentId`, `status`, `role`, `page` và `pageSize` (tối đa 100, mặc định 20).

## API giảng viên

Module Lecturers quản lý hồ sơ giảng viên: học hàm, học vị, hướng nghiên cứu, văn bằng và chứng chỉ. Giảng viên là người có ít nhất một vai trò Trưởng khoa, Phó Trưởng khoa, Trưởng Bộ môn hoặc Giảng viên. Địa chỉ gốc là `/api/v1/lecturers`. Yêu cầu thay đổi dữ liệu cần header `X-FMS-Request: 1`.

| Đường dẫn | Việc |
| --- | --- |
| `GET /` | Tìm, lọc và phân trang giảng viên |
| `GET /departments` | Các Bộ môn dùng để lọc |
| `GET /{userId}` | Xem một hồ sơ |
| `PUT /{userId}/titles` | Sửa học hàm, học vị |
| `PUT /{userId}/research` | Sửa hướng nghiên cứu |
| `POST /{userId}/qualifications`, `PUT`, `DELETE /{userId}/qualifications/{id}` | Thêm, sửa, xóa văn bằng, chứng chỉ |

Quyền theo phân quyền đang chọn:

| Vai trò | Xem | Sửa học hàm, học vị | Sửa phần còn lại |
| --- | --- | --- | --- |
| Admin IT | Toàn trường | Toàn trường | Toàn trường |
| Giáo vụ Khoa | Khoa của mình | Khoa của mình | Khoa của mình |
| Trưởng khoa, Phó Trưởng khoa | Khoa của mình | Không | Hồ sơ của mình |
| Trưởng Bộ môn | Bộ môn của mình | Không | Hồ sơ của mình |
| Giảng viên | Hồ sơ của mình, không có danh sách | Không | Hồ sơ của mình |

Giảng viên luôn xem và sửa được hồ sơ của mình (trừ học hàm, học vị), dù đang chọn vai trò nào. Người ngoài phạm vi và người không phải giảng viên đều trả về 404.

`GET /` nhận `search`, `facultyId`, `departmentId`, `academicRank` (`GS`, `PGS`), `degree` (`TSKH`, `TS`, `THS`, `CN`), `page` và `pageSize` (tối đa 100, mặc định 20). `academicRank` và `degree` nhận thêm `none` để tìm người chưa có thông tin.

## API phân công giảng dạy

Địa chỉ gốc là `/api/v1`. Quyền của từng vai trò nằm trong `backend/Modules/Teaching/AGENTS.md` và `backend/Modules/Catalog/AGENTS.md`.

| Đường dẫn | Việc |
| --- | --- |
| `GET /semesters` | Các học kỳ |
| `GET /courses`, `GET /courses/options` | Tìm học phần; Bộ môn và chuyên ngành để chọn |
| `POST /courses`, `PUT`, `DELETE /courses/{id}` | Thêm, sửa, xóa học phần |
| `GET /teaching-plans`, `GET /teaching-plans/{id}` | Danh sách và chi tiết bản phân công |
| `POST /teaching-plans/open` | Mở kỳ phân công cho mọi Bộ môn trong Khoa |
| `POST /teaching-plans/{id}/sections`, `PUT`, `DELETE /course-sections/{id}` | Thêm, sửa, xóa lớp cùng lịch học |
| `GET /course-sections/{id}/candidates` | Giảng viên có thể chọn, kèm trùng lịch |
| `PUT /course-sections/{id}/assignments` | Gán, đổi, bỏ giảng viên; lưu giải trình |
| `POST /teaching-plans/{id}/submit`, `approve`, `reject`, `reopen` | Gửi, duyệt, từ chối, mở lại |
| `GET /my-teaching` | Lịch dạy của người đang đăng nhập |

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

Trong schema `public`, module Faculties sở hữu `faculties` và `departments`. Module Accounts sở hữu `users`, `assignments` và `audit_logs`. Mỗi module ghi vào bảng của mình. Các module có thể đọc và tham chiếu năm bảng nền tảng, cùng các danh mục dùng chung của Catalog và bảng `files`.

| Module | Bảng |
| --- | --- |
| Lecturers | `lecturer_profiles`, `lecturer_qualifications`, `lecturer_majors`, `faculty_rules`, `lecturer_workloads` |
| Catalog | `semesters`, `majors`, `courses`, `students` |
| Files | `files` |
| Notifications | `notifications` |
| Teaching | `teaching_plans`, `course_sections`, `section_sessions`, `teaching_assignments` |
| Theses | `theses`, `thesis_milestones`, `thesis_councils`, `thesis_council_members` |
| Research | `research_outputs`, `research_authors` |

Module Teaching có API phân công giảng dạy. Module Catalog có API học kỳ (chỉ đọc) và học phần. Module Notifications chỉ nhận thông báo từ module khác, chưa có API. Files, Theses, Research và ba bảng cuối của Lecturers mới có bảng.

FMS không tự tạo học kỳ. Danh sách học kỳ nằm trong `backend/Fms.Api/semesters.json`, lấy từ kế hoạch năm học của Trường, và được nạp mỗi lần khởi động. Khi có API của Trường, chỉ thay `ConfiguredSemesters` bằng một nguồn khác của `ISemesterSource`.

Mỗi thay đổi về Khoa, Bộ môn, phân quyền, hồ sơ giảng viên, trạng thái và nơi làm việc của người dùng, cùng lần đăng nhập Google đầu tiên, ghi một dòng vào `audit_logs` trong cùng transaction. Module dùng `IAuditLog` trong `Fms.Shared` để ghi. Tài khoản mẫu không ghi lịch sử.

Đặt migration trong `backend/Modules/<Tên>/Migrations/` theo mẫu `yyyyMMddHHmm_ten.sql`, dùng phiên bản lớn hơn các phiên bản hiện có. Giữ nguyên các tệp đã áp dụng để checksum còn hiệu lực.

## Kiểm tra

```powershell
dotnet build backend/Fms.slnx -warnaserror
dotnet format backend/Fms.slnx --verify-no-changes
dotnet test --solution backend/Fms.slnx
```

Các bài kiểm thử PostgreSQL tạo cơ sở dữ liệu tạm và tự dọn dẹp. Chúng được bỏ qua khi chưa đặt `FMS_TEST_DB`.
