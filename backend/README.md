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

Địa chỉ gốc là `/api/v1`. Chỉ Admin IT và Trưởng khoa dùng được. Trưởng khoa chỉ xem dữ liệu trong Khoa của phân quyền đang chọn. Khoa và Bộ môn chỉ xem, xem [Dữ liệu của các phòng](#dữ-liệu-của-các-phòng). Yêu cầu thay đổi dữ liệu cần header `X-FMS-Request: 1`.

| Đường dẫn | Việc | Ai được dùng |
| --- | --- | --- |
| `GET /faculties` | Danh sách Khoa | Admin IT, Trưởng khoa |
| `GET /departments` | Danh sách Bộ môn | Admin IT, Trưởng khoa |
| `GET /users` | Tìm, lọc và phân trang người dùng | Admin IT, Trưởng khoa |
| `PATCH /users/{id}/status` | Khóa, mở khóa | Admin IT |
| `GET /school-data`, `POST /school-data/receive` | Mười lần nạp gần nhất kèm lỗi, số người đã rời danh sách nhân sự nhưng còn quyền, số giảng viên chưa có vai trò; nạp lại dữ liệu của các phòng | Admin IT |
| `POST /users/{id}/assignments`, `DELETE /assignments/{id}` | Cấp, thu hồi quyền. Không ai tự cấp quyền cho mình | Admin IT |
| `POST /users/lecturer-roles` | Cấp vai trò Giảng viên cho mọi người trong lần nhận danh sách nhân sự mới nhất chưa từng có quyền | Admin IT |

`GET /users` nhận `search`, `facultyId`, `departmentId`, `status`, `role`, `page` và `pageSize` (tối đa 100, mặc định 20). `status=MISSING` tìm người còn quyền nhưng không có trong lần nhận danh sách giảng viên mới nhất.

## Bộ lọc cho trang tổng quan

Các danh sách giữ phạm vi của vai trò đang chọn. `total` là số dòng khớp trước khi phân trang. Gửi cờ bằng `true` hoặc bỏ qua.

- Phân công và hội đồng trả `submittedAt` theo lần gửi mới nhất và `overdue` khi còn chờ quá 48 giờ. Lọc theo trạng thái chờ hoặc `overdue=true` đưa hồ sơ chờ lâu nhất lên đầu. Đơn từ quá hạn tính từ lúc nhận bước hiện tại. Khóa luận lọc `late=true` xếp theo hạn gần nhất đã trễ, ngày cũ trước.
- Đề cương lọc theo bước duyệt xếp theo `waitingSince`. Công trình, đề tài sinh viên và hội thảo nhận `waiting=true` cho việc người xem được xử lý, xếp theo thời gian bắt đầu chờ từ sớm đến muộn. Ngoài bước chờ, `waitingSince` là null. Công trình nhận `category=INDEXED` để gộp ISI và Scopus.
- Lịch đặt phòng lọc `waiting=true` và báo hỏng lọc `status=OPEN` (mới hoặc đang xử lý) xếp theo thời điểm tạo, cũ trước.
- Phổ điểm lọc `highFailure=true` xếp theo tỷ lệ trượt giảm dần. Lớp lọc `warned=true` xếp theo số sinh viên bị cảnh báo giảm dần. `counts.warned` đếm sinh viên, `counts.warnedClasses` đếm lớp.
- Giờ cả năm có `counts.missingHours` cộng số giờ thiếu đã biết trước khi lọc trạng thái. Chỉ Trưởng khoa được dùng `overloaded=true` để xem người vượt 150% định mức đã giảm, tỷ lệ cao trước. Trưởng Bộ môn nhận null ở `counts.overloaded` và lỗi 403 nếu dùng bộ lọc.
- Trưởng khoa nhận thêm `departments` và `faculty` cho cả năm, độc lập với bộ lọc. Giờ dạy gồm cả giờ khóa luận. Từng tỷ lệ dùng tổng giờ chia tổng định mức của những người đủ số liệu. `incomplete` đếm người thiếu số liệu. Khi chưa duyệt hệ số hoặc tổng định mức bằng 0, giờ, định mức và tỷ lệ đều là null.
- Giáo vụ Khoa nhập chỉ tiêu bài ISI và Scopus `INDEXED_PAPER_TARGET` từ 1 đến 10000, chỉ nhận số nguyên. Trưởng khoa duyệt lại khi thay đổi. Chỉ tiêu này không tính giờ và một mình nó không đủ để chốt năm.

## API giảng viên

Module Lecturers giữ hồ sơ giảng viên: học hàm, học vị (nhận từ nhà trường, chỉ xem), hướng nghiên cứu, văn bằng và chứng chỉ. Giảng viên là người có ít nhất một vai trò Trưởng khoa, Phó Trưởng khoa, Trưởng Bộ môn hoặc Giảng viên. Địa chỉ gốc là `/api/v1/lecturers`. Yêu cầu thay đổi dữ liệu cần header `X-FMS-Request: 1`.

| Đường dẫn | Việc |
| --- | --- |
| `GET /` | Tìm, lọc và phân trang giảng viên |
| `GET /departments` | Các Bộ môn dùng để lọc |
| `GET /{userId}` | Xem một hồ sơ |
| `PUT /{userId}/research` | Sửa hướng nghiên cứu |
| `POST /{userId}/qualifications`, `PUT`, `DELETE /{userId}/qualifications/{id}` | Thêm, sửa, xóa văn bằng, chứng chỉ |

Quyền theo phân quyền đang chọn:

| Vai trò | Xem | Sửa hướng nghiên cứu, văn bằng, chứng chỉ |
| --- | --- | --- |
| Giáo vụ Khoa | Khoa của mình | Khoa của mình |
| Trưởng khoa, Phó Trưởng khoa | Khoa của mình | Hồ sơ của mình |
| Trưởng Bộ môn | Bộ môn của mình | Hồ sơ của mình |
| Giảng viên | Hồ sơ của mình, không có danh sách | Hồ sơ của mình |

Giảng viên luôn xem và sửa được phần này trong hồ sơ của mình, dù đang chọn vai trò nào. Người ngoài phạm vi và người không phải giảng viên đều trả về 404. Admin IT chỉ quản lý hệ thống nên nhận 403.

`GET /` nhận `search`, `facultyId`, `departmentId`, `academicRank` (`GS`, `PGS`), `degree` (`TSKH`, `TS`, `THS`, `CN`), `page` và `pageSize` (tối đa 100, mặc định 20). `academicRank` và `degree` nhận thêm `none` để tìm người chưa có thông tin.

## API phân công giảng dạy

Địa chỉ gốc là `/api/v1`. Quyền của từng vai trò nằm trong `backend/Modules/Teaching/AGENTS.md` và `backend/Modules/Catalog/AGENTS.md`.

| Đường dẫn | Việc |
| --- | --- |
| `GET /semesters` | Các học kỳ |
| `GET /courses`, `GET /courses/options` | Tìm học phần; Bộ môn dùng để lọc |
| `GET /teaching-plans`, `GET /teaching-plans/{id}` | Danh sách và chi tiết bản phân công |
| `POST /teaching-plans/open` | Mở kỳ phân công cho mọi Bộ môn trong Khoa, lấy lớp từ dữ liệu của Phòng Đào tạo |
| `GET /course-sections/{id}/candidates` | Giảng viên có thể chọn, kèm trùng lịch |
| `PUT /course-sections/{id}/assignments` | Gán, đổi, bỏ giảng viên; lưu giải trình |
| `POST /teaching-plans/{id}/submit`, `approve`, `reject`, `reopen` | Gửi, duyệt, từ chối, mở lại |
| `GET /my-teaching` | Lịch dạy của người đang đăng nhập |

## API khóa luận tốt nghiệp

Địa chỉ gốc là `/api/v1`. Quyền của từng vai trò nằm trong `backend/Modules/Theses/AGENTS.md`.

| Đường dẫn | Việc |
| --- | --- |
| `GET /theses`, `GET /theses/{id}` | Tìm, lọc khóa luận kèm số lượng theo mốc; chi tiết một khóa luận |
| `GET /theses/options`, `students`, `lecturers` | Bộ môn và hạn đã đặt; sinh viên và giảng viên có thể chọn |
| `POST /theses`, `PUT /theses/{id}` | Đăng ký, sửa đề tài |
| `PUT /theses/deadlines` | Đặt hạn bốn mốc cho Khoa trong một học kỳ |
| `PUT /theses/{id}/reviewer` | Chọn giảng viên phản biện |
| `POST /theses/{id}/outline-approval` | Duyệt đề cương |
| `PUT`, `GET /theses/{id}/draft` | Nộp, tải bản thảo PDF |
| `PUT /theses/{id}/plagiarism`, `PUT /theses/{id}/scores` | Nhập tỷ lệ trùng lặp, nhập điểm |
| `POST /theses/{id}/fail` | Ghi nhận không đạt kèm lý do |
| `GET`, `POST /thesis-councils`, `GET`, `PUT /thesis-councils/{id}` | Xem, lập, sửa hội đồng |
| `GET /thesis-councils/candidates` | Khóa luận có thể xếp vào hội đồng |
| `POST /thesis-councils/{id}/submit`, `approve`, `reject`, `reopen` | Gửi, duyệt, từ chối, mở lại |

## API kê khai nghiên cứu

Địa chỉ gốc là `/api/v1/research-outputs`. Quyền của từng vai trò nằm trong `backend/Modules/Research/AGENTS.md`.

| Đường dẫn | Việc |
| --- | --- |
| `GET /`, `GET /{id}` | Tìm, lọc công trình kèm số lượng theo trạng thái; chi tiết một công trình. `mine=true` chỉ lấy công trình của mình |
| `GET /{id}/evidence` | Tải minh chứng PDF |
| `GET /departments` | Bộ môn để lọc |
| `GET /matches` | Công trình trùng DOI hoặc trùng tên trong năm học |
| `POST /`, `PUT /{id}` | Kê khai, sửa kèm minh chứng PDF |
| `POST`, `DELETE /{id}/join` | Đồng tác giả liên kết vào, rút tên khỏi công trình có sẵn |
| `POST /{id}/verify`, `approve`, `return` | Giáo vụ Khoa xác nhận, lãnh đạo Khoa duyệt, trả lại kèm nội dung cần bổ sung |

Yêu cầu sửa gửi kèm `version` đã đọc. Nếu người khác vừa sửa, API trả về 409.

## API sinh viên nghiên cứu và hội thảo khoa học

Hai địa chỉ gốc là `/api/v1/student-projects` và `/api/v1/conferences`. Mọi yêu cầu cần đăng nhập. Khi thay đổi dữ liệu, gửi thêm header `X-FMS-Request: 1` và `version` của hồ sơ đang xem, trừ lúc tạo mới.

| Đường dẫn chung | Công việc |
| --- | --- |
| `GET /`, `GET /{id}` | Xem danh sách có phân trang, số lượng theo trạng thái hoặc chi tiết kèm các thao tác được phép |
| `POST /`, `PUT /{id}` | Tạo hoặc sửa trước khi duyệt sơ bộ hay sau khi bị trả lại |
| `POST /{id}/endorse`, `POST /{id}/approve`, `POST /{id}/return` | Duyệt sơ bộ, duyệt hoặc trả lại kèm lý do |

Phó Trưởng khoa phụ trách nghiên cứu duyệt sơ bộ, sau đó Trưởng khoa duyệt. Nếu không có người duyệt sơ bộ ngoài người lập, hồ sơ chuyển thẳng đến Trưởng khoa. Người lập không được tự duyệt hay ghi kết quả, người sửa kế hoạch hội thảo sau cùng cũng không được duyệt bản đó. Sửa hồ sơ bị trả lại sẽ bắt đầu lại quy trình.

| Đường dẫn riêng | Công việc |
| --- | --- |
| Đề tài · `GET /departments`, `GET /students?search=`, `GET /{id}/students?search=` | Lọc theo Bộ môn hoặc tìm tối đa 20 sinh viên đang học trong Khoa; khi sửa đề tài thì tìm trong Khoa của đề tài |
| Đề tài · `POST /{id}/report`, `POST /{id}/result` | Người hướng dẫn nộp hoặc thay báo cáo. Giáo vụ Khoa ghi kết quả đạt hoặc không đạt kèm biên bản |
| Đề tài · `POST /{id}/result-correction` | Giáo vụ Khoa sửa kết quả đã ghi, bắt buộc có lý do, có thể thay biên bản |
| Đề tài · `GET /{id}/corrections/{correctionId}/minutes` | Tải biên bản đã bị thay trong lần sửa đó |
| Đề tài · `GET /{id}/report`, `GET /{id}/minutes` | Tải báo cáo hoặc biên bản |
| Hội thảo · `GET /{id}/plan` | Tải kế hoạch trong phạm vi được phép |
| Hội thảo · `POST /{id}/proceedings`, `GET /{id}/proceedings` | Giáo vụ Khoa tải lên hoặc thay kỷ yếu từ ngày tổ chức sau khi được duyệt. Người xem hội thảo có thể tải về |

Người hướng dẫn gửi JSON đăng ký nhóm 1–20 sinh viên với đúng một trưởng nhóm. Giáo vụ Khoa lập hội thảo kèm kế hoạch, khi sửa có thể giữ tệp cũ. Yêu cầu có tệp dùng `multipart/form-data`, chỉ nhận PDF. Người chỉ xem được hội thảo đã duyệt không thấy kế hoạch.

## API hệ số và giờ cả năm

Địa chỉ gốc là `/api/v1`. Quyền của từng vai trò nằm trong `backend/Modules/Lecturers/AGENTS.md`.

| Đường dẫn | Việc |
| --- | --- |
| `GET /faculty-rules` | Hệ số, giới hạn của một Khoa theo `academicYear` |
| `PUT /faculty-rules` | Giáo vụ Khoa lưu toàn bộ hệ số của năm, kèm `version` đã đọc |
| `POST /faculty-rules/approve` | Trưởng khoa duyệt các số đang chờ |
| `GET /workloads` | Giờ cả năm của Khoa; Trưởng Bộ môn chỉ thấy giờ dạy còn thiếu trong Bộ môn |
| `GET /my-workload` | Giờ của người đang đăng nhập, chi tiết từng lớp, khóa luận, công trình |
| `POST /workloads/close` | Trưởng khoa chốt năm học, không mở lại được |

## API chương trình đào tạo và đề cương

Địa chỉ gốc là `/api/v1`. Quyền của từng vai trò nằm trong `backend/Modules/Catalog/AGENTS.md` và `backend/Modules/Syllabuses/AGENTS.md`.

| Đường dẫn | Việc |
| --- | --- |
| `GET /programs`, `GET /programs/{id}` | Chương trình đào tạo; học phần và PLO của một chương trình |
| `GET /syllabuses` | Học phần kèm trạng thái đề cương và số lượng theo trạng thái |
| `GET /syllabuses/courses/{courseId}` | Mọi phiên bản đề cương của một học phần, ma trận CLO – PLO và quá trình duyệt |
| `GET /syllabuses/{id}/file` | Tải đề cương PDF |
| `POST /syllabuses/courses/{courseId}`, `PUT /syllabuses/{id}` | Tạo phiên bản, sửa bản nháp hoặc bản bị trả lại |
| `POST /syllabuses/{id}/submit`, `approve`, `return` | Gửi duyệt, duyệt ở bước của mình, trả lại kèm lý do |

Yêu cầu sửa gửi kèm `version` đã đọc. Nếu người khác vừa sửa, API trả về 409.

## API E-Office

Địa chỉ gốc là `/api/v1`. Yêu cầu thay đổi dữ liệu gửi header `X-FMS-Request: 1`. Phạm vi xem và quyền theo vai trò nằm trong `backend/Modules/EOffice/AGENTS.md`.

| Đường dẫn | Việc |
| --- | --- |
| `GET /requests`, `GET /requests/{id}` | Lọc, phân trang đơn theo phạm vi, đếm theo trạng thái và xem từng bước duyệt |
| `GET /requests/departments`, `class-options`, `students` | Bộ môn để lọc, lớp và buổi dạy, sinh viên để lập giấy giới thiệu |
| `GET /requests/{id}/file` | Tải tệp PDF đính kèm |
| `POST /requests`, `PUT /requests/{id}` | Tạo hoặc sửa đơn nghỉ phép, công tác, đổi lịch giảng, mua sắm vật tư hoặc giấy giới thiệu thực tập |
| `POST /requests/{id}/submit`, `withdraw`, `approve`, `reject` | Gửi duyệt, rút đơn, duyệt hoặc từ chối kèm lý do |
| `GET /delegations`, `POST /delegations`, `POST /delegations/{id}/end` | Trưởng khoa xem, tạo hoặc kết thúc ủy quyền duyệt đơn trong Khoa |

Yêu cầu thay đổi đơn đã có gửi kèm `version`. Nếu đơn vừa được sửa, API trả về 409. Bước đang chờ quá 48 giờ được tính là quá hạn. Ngày ủy quyền tính theo giờ Việt Nam và gồm cả ngày bắt đầu lẫn ngày kết thúc.

FMS ghi người duyệt, thời điểm và địa chỉ IP vào lịch sử. Đơn được duyệt không tự đổi thời khóa biểu. Phòng Đào tạo cập nhật thời khóa biểu.

## API phòng Lab

Địa chỉ gốc là `/api/v1/labs`. Yêu cầu thay đổi dữ liệu gửi header `X-FMS-Request: 1`. Phạm vi xem và quyền theo vai trò nằm trong `backend/Modules/Labs/AGENTS.md`.

| Đường dẫn | Việc |
| --- | --- |
| `GET /rooms`, `GET /rooms/options`, `GET /rooms/{id}` | Lọc và phân trang phòng (`broken=true` chỉ lấy phòng có thiết bị hỏng), chọn phòng đang dùng, xem thiết bị và số phiếu chưa xử lý xong |
| `GET /rooms/{id}/schedule` | Xem lịch bảy ngày từ `from`, mặc định từ thứ Hai tuần này |
| `POST /rooms`, `PUT`, `DELETE /rooms/{id}` | Thêm, sửa, xóa phòng |
| `POST /rooms/{id}/equipment`, `PUT`, `DELETE /equipment/{id}` | Thêm, sửa, xóa thiết bị |
| `GET /bookings`, `GET /bookings/{id}` | Lọc và phân trang lịch đặt, xem chi tiết và cảnh báo trùng lịch |
| `POST /bookings`, `PUT /bookings/{id}` | Đặt phòng, sửa lịch đang chờ duyệt |
| `POST /bookings/{id}/approve`, `reject`, `cancel` | Duyệt, từ chối kèm lý do, hủy lịch |
| `GET /reports`, `POST /reports` | Lọc và phân trang phiếu (`id` chỉ lấy một phiếu), báo thiết bị hỏng |
| `POST /reports/{id}/start`, `finish` | Bắt đầu và hoàn tất xử lý, cập nhật tình trạng thiết bị |

Khi thay đổi bản ghi, gửi `version` đã đọc. Khi xóa phòng hoặc thiết bị, gửi `version` trên URL. Nếu bản ghi vừa được sửa, API trả về 409.

FMS kiểm tra cả thời khóa biểu, đơn đổi lịch đã duyệt và lịch đặt phòng đã duyệt khi đặt, sửa hoặc duyệt lịch. Đơn đổi lịch và lịch đặt đang chờ chỉ hiện cảnh báo. Lịch phòng chỉ hiện mục đích của lịch đặt đã duyệt cho người có quyền xem lịch đặt đó. Mỗi thay đổi được ghi vào lịch sử.

## Thông báo, lịch sử và xuất Excel

Địa chỉ gốc là `/api/v1`. Người dùng chỉ xem và đánh dấu thông báo của chính mình, kể cả khi đổi vai trò.

| Đường dẫn | Việc | Ai được dùng |
| --- | --- | --- |
| `GET /notifications`, `GET /notifications/unread-count` | Danh sách và số thông báo chưa đọc. Danh sách nhận `state=unread`, `page`, `pageSize` | Mọi vai trò |
| `POST /notifications/{id}/read`, `POST /notifications/read-all` | Đánh dấu đã đọc. Gửi `X-FMS-Request: 1` | Mọi vai trò |
| `GET /audit-logs` | Lọc lịch sử theo `search`, `recordType`, `source`, `from`, `to`, `page`, `pageSize`. Lịch sử cho biết ai đã làm gì, còn giá trị trước và sau chỉ hiện với dữ liệu Admin IT quản lý; các loại khác trả về `valuesHidden` | Admin IT |
| `GET /lecturers/export`, `GET /teaching-plans/{id}/export`, `GET /theses/export` | Tải danh sách hoặc các lớp trong bản phân công của Khoa | Trưởng khoa, Giáo vụ Khoa |
| `GET /research-outputs/export`, `GET /workloads/export` | Tải danh sách công trình hoặc giờ cả năm của Khoa | Trưởng khoa |
| `GET /syllabuses/export` | Tải danh sách đề cương của Khoa | Giáo vụ Khoa |

Ngày bắt đầu và kết thúc của lịch sử có dạng `yyyy-MM-dd` theo giờ Việt Nam và đều được tính. `source` nhận `person` hoặc `system`. Giá trị định mức và giờ trong lịch sử được ẩn.

Tệp Excel giữ bộ lọc của danh sách và bỏ phân trang. Xuất công trình bỏ qua `mine`. Nếu có hơn 20.000 dòng, API trả về 409. Ô thiếu định mức, hệ số hoặc giờ hiển thị `Chưa cấu hình`.

### Nơi lưu tệp tải lên

Đặt `Files:Folder` (biến môi trường `Files__Folder`) là một thư mục ngoài thư mục web và ngoài mã nguồn, chỉ tài khoản chạy backend được đọc. Sao lưu thư mục này cùng cơ sở dữ liệu. Chưa đặt thì FMS từ chối tệp tải lên. Profile `Fms.Api` lưu vào `outputs/files`.

FMS nhận tối đa 2 GB theo khả năng quét của ClamAV, cộng 1 MB cho các trường khác và phần phân cách của biểu mẫu. Nếu `Content-Length` vượt mức này, FMS trả về 413 trước khi đọc nội dung. Khi không có thông tin dung lượng, FMS dừng đọc ở cùng mức giới hạn. Mỗi tệp được ClamAV quét mã độc trước khi lưu, qua dịch vụ `clamd` ở `VirusScan:Host` và `VirusScan:Port` (mặc định 3310). API trả về 400 khi tệp có mã độc, 413 khi tệp quá lớn để quét hết, 503 khi không gọi được dịch vụ quét, và không lưu tệp trong cả ba trường hợp. Trên máy lập trình, profile `Fms.Api` đặt `VirusScan:Skip` để chạy không cần ClamAV. Môi trường khác bỏ qua giá trị này. Cách cài trên máy chủ nằm trong [hướng dẫn vận hành](../deploy/README.md#3-quét-mã-độc-tệp-tải-lên).

## Cố vấn học tập

Địa chỉ gốc là `/api/v1/advising`. Phó Trưởng khoa phụ trách Đào tạo, Trưởng khoa và Giáo vụ Khoa xem dữ liệu của Khoa. Giảng viên xem lớp mình đang phụ trách theo ngày Việt Nam. Trưởng Bộ môn xem lớp có cố vấn hiện thuộc Bộ môn và phổ điểm các học phần của Bộ môn. Admin IT không xem được phần này.

| Đường dẫn | Việc | Ai được dùng |
| --- | --- | --- |
| `GET /classes`, `GET /classes/options`, `GET /classes/{id}` | Xem lớp, cố vấn, số buổi họp và tình hình tư vấn | Các vai trò trên theo phạm vi của mình |
| `GET /classes/{id}/students` | Tìm sinh viên đang học để ghi tư vấn | Giảng viên đang phụ trách lớp |
| `GET /students`, `GET /students/{id}` | Xem kết quả và mức cảnh báo do phòng Đào tạo gửi | Trưởng khoa, Phó Trưởng khoa phụ trách Đào tạo, Giáo vụ Khoa và Giảng viên đang phụ trách lớp |
| `GET /scholarships` | Xem danh sách học bổng theo thứ tự phòng phụ trách gửi, kể cả sinh viên đã rời trường | Như quyền xem kết quả sinh viên |
| `GET /grades`, `GET /grades/{courseId}` | Xem phổ điểm và các học phần có tỷ lệ trượt trên 30% | Trưởng khoa, Phó Trưởng khoa phụ trách Đào tạo, Giáo vụ Khoa và Trưởng Bộ môn |
| `GET /departments` | Lọc phổ điểm theo Bộ môn | Trưởng khoa, Phó Trưởng khoa phụ trách Đào tạo và Giáo vụ Khoa |
| `GET /entries`, `GET /entries/{id}`, `GET /entries/{id}/file` | Xem sổ tay, phiên bản cũ và tệp PDF | Người được xem lớp |
| `POST /entries`, `PUT /entries/{id}` | Ghi họp lớp hoặc tư vấn, sửa mục mình đã ghi, thay hoặc bỏ tệp PDF | Giảng viên đang phụ trách lớp |
| `GET /entries/export` | Xuất sổ tay theo bộ lọc | Trưởng khoa và Giáo vụ Khoa |

Với học phần chỉ có một kết quả, Trưởng Bộ môn chỉ thấy số lượng. Khi một lớp học phần chỉ có một kết quả, số liệu của mọi lớp trong học phần đó đều ẩn với Trưởng Bộ môn, vì lấy tổng trừ các lớp khác sẽ ra điểm của sinh viên ấy. Học phần đó được loại khỏi bộ lọc và số đếm tỷ lệ trượt cao. Lịch sử chung ẩn nội dung sổ tay và tên tệp PDF.

Sĩ số chỉ tính sinh viên đang học. Số đã tư vấn (`counselled`) tính mỗi sinh viên trong số đó một lần nếu có tư vấn tại lớp trong học kỳ đã chọn, kể cả khi chưa từng bị cảnh báo. Người xem kết quả và Trưởng Bộ môn thấy số sinh viên đang học bị cảnh báo trong kỳ gần nhất có tổng kết của Khoa tính đến kỳ đã chọn. Admin IT không thấy số này.

`GET /students` lọc theo `status` gồm `STUDYING` (mặc định), `EXPELLED`, `GRADUATED` hoặc `ALL`. Chi tiết sinh viên có tình trạng, ngày quyết định, học kỳ và quyền ghi tư vấn (`actions.canCounsel`). Cố vấn vẫn sửa được ghi nhận cũ của mình khi sinh viên đã rời trường.

`GET /scholarships` nhận `semesterId`, `classId` (lớp hiện tại), `cohort`, `rank`, `search` (tên hoặc mã sinh viên), `page` và `pageSize`. Mặc định là học kỳ mới nhất có danh sách trong phạm vi được xem. Số sinh viên và lựa chọn khóa, xếp loại tính trước các bộ lọc khác. FMS chỉ hiển thị quyết định của phòng phụ trách.

## Dữ liệu của các phòng

Khoa, Bộ môn, học kỳ, học phần, lớp học phần, lịch học, giảng viên, học hàm, học vị, sinh viên, ngành và chương trình đào tạo do các phòng của trường quyết định. FMS nhận về để xem và phân công, không có chức năng thêm, sửa, xóa. Chưa có API của trường thì nhận bằng tệp:

1. Các phòng xuất tệp theo mẫu dưới đây.
2. Admin IT đặt các tệp vào một thư mục trên máy chủ, ngoài thư mục mã nguồn. Chỉ tài khoản chạy backend và Admin IT được đọc thư mục này vì tệp có dữ liệu cá nhân.
3. Đặt `SchoolData:Folder` (biến môi trường `SchoolData__Folder`) là đường dẫn của thư mục đó. Đường dẫn tương đối tính từ thư mục của `Fms.Api`.
4. Admin IT mở **Dữ liệu các phòng** và bấm **Nạp lại dữ liệu**. Backend cũng đọc lại thư mục mỗi lần khởi động.

### Mẫu tệp

Tệp CSV lưu dạng UTF-8 (trong Excel chọn **CSV UTF-8**), phân cách bằng dấu phẩy hoặc chấm phẩy. Dòng đầu có đúng các cột dưới đây, thứ tự tùy ý. Ô có dấu phân cách đặt trong dấu ngoặc kép. Ví dụ nằm trong `backend/Fms.Api/SampleData/`.

| Tệp | Cột | Giá trị |
| --- | --- | --- |
| `faculties.csv` | `code`, `name` | Mã tối đa 20 ký tự |
| `departments.csv` | `code`, `faculty_code`, `name` | |
| `semesters.csv` | `code`, `starts_on`, `ends_on` | Mã như `20261` là học kỳ 1 năm học 2026–2027; ngày dạng `2026-08-17` |
| `majors.csv` | `code`, `faculty_code`, `name` | |
| `courses.csv` | `code`, `department_code`, `name`, `credits` | Số tín chỉ từ 1 đến 99 |
| `programs.csv` | `code`, `major_code`, `name`, `first_cohort` | Khóa tuyển sinh đầu tiên áp dụng, như `2024`. Chương trình áp dụng đến khi ngành có chương trình mới |
| `program_courses.csv` | `program_code`, `course_code`, `knowledge_block`, `planned_semester` | Học kỳ dự kiến từ 1 đến 20, có thể để trống |
| `program_outcomes.csv` | `program_code`, `code`, `content` | Chuẩn đầu ra (PLO), nội dung tối đa 1000 ký tự |
| `lecturers.csv` | `staff_code`, `email`, `full_name`, `department_code`, `academic_rank`, `degree` | Email là tài khoản Google của trường; học hàm `GS`, `PGS` hoặc để trống; học vị `TSKH`, `TS`, `THS`, `CN` hoặc để trống |
| `students.csv` | `code`, `faculty_code`, `full_name`, `email` | Email có thể để trống |
| `sections.csv` | `semester_code`, `class_code`, `course_code`, `student_count`, `language`, `class_type` | Ngôn ngữ `VI`, `EN`; loại lớp `STANDARD`, `CLC` |
| `sessions.csv` | `semester_code`, `class_code`, `weekday`, `first_period`, `last_period`, `room` | Ngày `T2` đến `T7`, `CN`; mỗi buổi học một dòng |
| `quotas.csv` | `staff_code`, `academic_year`, `teaching_quota`, `research_quota`, `reduction_hours` | Năm học ghi bằng năm bắt đầu, như `2026`; số giờ tối đa hai chữ số thập phân; giờ giảm không lớn hơn định mức dạy, không giảm thì ghi 0 |
| `student_classes.csv` | `code`, `faculty_code`, `cohort` | Mã lớp từ 1 đến 30 ký tự, khóa tuyển sinh từ 2000 đến 2100 |
| `student_statuses.csv` | `student_code`, `status`, `decided_on`, `semester_code` | Mỗi sinh viên một lần, đủ bốn cột. Ngày dạng `yyyy-MM-dd`. Đang học hoặc trở lại học (`STUDYING`), bị buộc thôi học (`EXPELLED`), đã tốt nghiệp (`GRADUATED`). Nhận sau `students.csv`, giữ tình trạng của người không được gửi lại |
| `scholarships.csv` | `semester_code`, `cohort`, `program`, `number`, `student_code`, `class_code`, `average_score`, `conduct_score`, `rank`, `note` | Mỗi sinh viên một lần mỗi kỳ. Khóa 2000–2100, hệ 1–150 ký tự, số thứ tự 1–9999, mã lớp in trên danh sách 1–30 ký tự, điểm trung bình 0–10 (tối đa hai chữ số thập phân), rèn luyện 0–100, xếp loại 1–50 ký tự, ghi chú tối đa 300 ký tự hoặc để trống. Thay cả danh sách từng kỳ có trong tệp, giữ các kỳ khác |
| `class_students.csv` | `class_code`, `student_code` | Mỗi sinh viên xuất hiện một lần và cùng Khoa với lớp |
| `class_advisers.csv` | `class_code`, `staff_code`, `starts_on`, `ends_on` | Ngày dạng `yyyy-MM-dd`, có thể để trống ngày kết thúc. Các giai đoạn của một lớp không được trùng nhau |
| `course_results.csv` | `semester_code`, `student_code`, `course_code`, `class_code`, `score`, `result` | Mã lớp học phần từ 1 đến 30 ký tự. Điểm từ 0 đến 10, tối đa hai chữ số thập phân. Kết quả `PASS` hoặc `FAIL` |
| `student_semesters.csv` | `semester_code`, `student_code`, `average_score`, `earned_credits`, `warning_level` | Điểm từ 0 đến 10, tối đa hai chữ số thập phân. Tín chỉ từ 0 đến 999. Mức cảnh báo từ 0 đến 9, trong đó 0 là không cảnh báo |

Có thể gửi riêng từng tệp, dữ liệu không có tệp thì giữ nguyên. Riêng `sections.csv` và `sessions.csv` phải đi cùng nhau và chứa đủ mọi lớp của từng học kỳ trong tệp.

### Khi tệp có lỗi

FMS kiểm tra hết các tệp trước khi lưu. Chỉ cần một lỗi là không lưu dòng nào, dữ liệu đang có giữ nguyên và FMS vẫn chạy. Màn hình **Dữ liệu các phòng** và log ghi tên tệp, số dòng và lỗi.

### Khi nạp lại

- Dòng mới được thêm, dòng đã đổi được cập nhật theo mã. Khoa, Bộ môn, học phần, học kỳ, sinh viên và người không còn trong tệp vẫn được giữ.
- Người mới chưa có vai trò. Admin IT cấp vai trò Giảng viên thì người đó mới xuất hiện trong danh sách giảng viên và khi phân công. Vai trò, trạng thái khóa, hướng nghiên cứu, văn bằng và chứng chỉ không bị đổi.
- Bộ môn của giảng viên trong tệp thay thế Bộ môn đã chọn khi cấp quyền.
- Bản phân công còn sửa được (bản nháp, bị từ chối) nhận dữ liệu mới và giữ giảng viên đã gán. Lớp bị bỏ mà còn giảng viên thì ở lại với cảnh báo cho đến khi Trưởng Bộ môn bỏ gán. Lịch mới làm trùng giờ thì báo trùng lịch. Cả hai trường hợp phải xử lý xong mới gửi được.
- Bản đã gửi hoặc đã duyệt không đổi, chỉ hiện phần khác với dữ liệu mới. Bản đã gửi mà có khác biệt thì Trưởng khoa không duyệt được, cần từ chối để Bộ môn xem lại. Bản đã duyệt nhận dữ liệu mới khi Trưởng khoa mở lại.
- Ngành và chương trình không còn trong tệp vẫn được giữ. `program_courses.csv` và `program_outcomes.csv` phải chứa đủ danh sách của từng chương trình có trong tệp; chương trình không có trong tệp thì giữ nguyên.
- PLO bị đổi nội dung hoặc bị bỏ không bị xóa mà được đánh dấu không còn áp dụng. Đề cương đã duyệt giữ nguyên ma trận và hiện cảnh báo; đề cương đang soạn hoặc đang chờ duyệt phải sửa ma trận mới duyệt được.
- Tệp `class_advisers.csv` thay thế toàn bộ giai đoạn cố vấn của từng lớp có trong tệp. Các lớp khác giữ danh sách đang có. Lớp đã có sinh viên không thể chuyển Khoa.
- Kết quả học phần và tổng kết học kỳ được cập nhật theo khóa của từng dòng. Điểm nhận dấu phẩy hoặc dấu chấm thập phân. Dòng không gửi lại được giữ.
- Định mức trong `quotas.csv` thay thế số cũ của cùng năm học. Năm đã chốt giờ thì giữ nguyên.

Khi có API của trường, viết một lớp khác của `ISchoolDataSource` thay cho `SchoolDataFiles`. Các phần còn lại không đổi.

Profile `Fms.Api` nạp `SampleData`, chỉ dùng trên máy lập trình.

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
| Catalog | `semesters`, `majors`, `courses`, `student_classes`, `students`, `programs`, `program_courses`, `program_outcomes` |
| Files | `files` |
| Notifications | `notifications` |
| Teaching | `teaching_plans`, `course_sections`, `section_sessions`, `teaching_assignments`, `received_sections` |
| Theses | `theses`, `thesis_milestones`, `thesis_councils`, `thesis_council_members` |
| Research | `research_outputs`, `research_authors`, `student_projects`, `student_project_members`, `conferences` |
| Syllabuses | `syllabuses`, `course_outcomes`, `outcome_links` |
| Advising | `class_advisers`, `course_results`, `student_semesters`, `scholarship_awards`, `advising_entries` |

Module Teaching có API phân công giảng dạy. Module Catalog có API học kỳ, học phần và chương trình đào tạo, chỉ đọc. Module Syllabuses có API đề cương học phần. Module Theses có API khóa luận và hội đồng. Module Files lưu tệp cho module khác, không có API riêng. Module Notifications nhận thông báo từ module khác và có API đọc thông báo cá nhân. Module Research có API kê khai nghiên cứu. Module Lecturers có thêm API hệ số và giờ cả năm; `lecturer_majors` mới có bảng.

Mỗi thay đổi về Khoa, Bộ môn, học kỳ, học phần, lớp, sinh viên, chương trình đào tạo, đề cương, khóa luận, hội đồng, công trình nghiên cứu, hệ số, định mức, chốt năm học, phân quyền, hồ sơ giảng viên, trạng thái và nơi làm việc của người dùng, cùng lần đăng nhập Google đầu tiên, ghi một dòng vào `audit_logs` trong cùng transaction. Module dùng `IAuditLog` trong `Fms.Shared` để ghi. Tài khoản mẫu không ghi lịch sử.

Đặt migration trong `backend/Modules/<Tên>/Migrations/` theo mẫu `yyyyMMddHHmm_ten.sql`, dùng phiên bản lớn hơn các phiên bản hiện có. Giữ nguyên các tệp đã áp dụng để checksum còn hiệu lực.

## Kiểm tra

```powershell
dotnet build backend/Fms.slnx -warnaserror
dotnet format backend/Fms.slnx --verify-no-changes
dotnet test --solution backend/Fms.slnx
```

Các bài kiểm thử PostgreSQL tạo cơ sở dữ liệu tạm và tự dọn dẹp. Chúng được bỏ qua khi chưa đặt `FMS_TEST_DB`.
