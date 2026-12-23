# Hợp đồng API Module 1 · Dashboard, cảnh báo và báo cáo

Phạm vi theo SRS FR-1.1 đến FR-1.3. Các endpoint nghiệp vụ dưới đây là hợp đồng để nối frontend React với ASP.NET Core. Các API xác thực hiện có tại `/api/v1/auth`. Kiểu dữ liệu frontend và adapter HTTP nằm trong [dashboard-api.ts](../frontend/src/features/dashboard/dashboard-api.ts).

## Endpoint Dashboard

| Method và endpoint | Request | Response thành công | Quyền |
| --- | --- | --- | --- |
| `GET /api/v1/dashboard/summary` | Query `DashboardFilters` tùy chọn. Bỏ query để lấy kỳ mặc định. | `200 DashboardSummary` | Sáu vai trò. Admin nhận chỉ số vận hành. |
| `GET /api/v1/dashboard/workload-by-department` | Query `DashboardFilters` | `200 WorkloadRow[]` | Vai trò nghiệp vụ trong phạm vi được cấp. Dòng có thể theo Bộ môn hoặc cá nhân tùy phạm vi. |
| `GET /api/v1/dashboard/early-warnings` | Query `DashboardFilters` | `200 EarlyWarning[]` | Vai trò nghiệp vụ, giới hạn theo dữ liệu được xem. |
| `GET /api/v1/dashboard/pending-approvals` | Query `DashboardFilters` | `200 PendingApproval[]` | Phiên có `permissions.viewApprovals`. Giới hạn theo quyền xem hồ sơ. |
| `POST /api/v1/reports/generate` | JSON `ReportRequest`, header `X-FMS-Request: 1` theo quy ước hiện tại | `202 ReportJob`, có thể `200 ReportJob` khi tạo đồng bộ | Trưởng khoa, Phó Trưởng khoa, Giáo vụ / Thư ký trong phạm vi được cấp. |
| `GET /api/v1/reports/jobs/{id}` | Dành cho tích hợp báo cáo bất đồng bộ sau này. API hiện tạo báo cáo đồng bộ. | `200 ReportJob` khi có tích hợp | Phiên có quyền export và quyền truy cập job. |

`GET /api/v1/auth/options`, `GET /api/v1/auth/me` và `POST /api/v1/auth/logout` tiếp tục phục vụ luồng đăng nhập hiện có. Thao tác duyệt trong bản mock chỉ cập nhật dữ liệu mẫu. Khi nối duyệt hoặc ký số thật, dùng hợp đồng E-Office đã được chốt cho loại hồ sơ đó.

## Phạm vi và bộ lọc

| Vai trò | Phạm vi dữ liệu |
| --- | --- |
| `Dean` | Khoa của người dùng. Có thể xem hồ sơ chờ duyệt và xuất báo cáo theo phạm vi. |
| `ViceDean` | Mảng được phân công. Hồ sơ và báo cáo phải thuộc phạm vi được cấp. |
| `DepartmentHead` | Bộ môn được phân công. |
| `Lecturer` | Dữ liệu nghiệp vụ gắn với người dùng. |
| `Secretary` | Công việc và báo cáo trong Khoa theo quyền được cấp. |
| `Admin` | Chỉ số vận hành hệ thống. |

| Trường | Kiểu JSON | Ý nghĩa |
| --- | --- | --- |
| `academicYear` | `string` | Mã năm học theo danh mục backend, ví dụ `"2025-2026"`. |
| `semester` | `"all"` / `"1"` / `"2"` | Cả năm, học kỳ 1 hoặc học kỳ 2. |
| `departmentId` | `string` tùy chọn | Mã Bộ môn lấy từ `summary.departments`. Bỏ trường để dùng toàn bộ phạm vi được cấp. |
| `scopeAssignmentId` | UUID tùy chọn | Mã phiên phân quyền do API tổng quan trả về. Gửi lại khi đọc chi tiết hoặc tạo báo cáo để phát hiện việc đổi phạm vi ở tab khác. |

Backend lấy danh tính, vai trò hiệu lực, Khoa, Bộ môn và phân công từ phiên hoặc cơ sở dữ liệu. Áp dụng giới hạn quyền trước khi tổng hợp KPI, truy vấn cảnh báo, lấy hồ sơ và tạo tệp. Trả `403` cho bộ lọc nằm ngoài phạm vi. Nếu thiếu thông tin phân công, trả lỗi quyền hoặc phạm vi rỗng theo chính sách API. Các ngày giờ dùng ISO 8601 có offset hoặc `Z`. ID là chuỗi ổn định giữa các API.

## Nguồn PostgreSQL

Backend tạo schema `fms_dashboard` khi khởi động. Các bảng nghiệp vụ nhận dữ liệu đã xác minh của VKU qua nhập liệu hoặc đồng bộ. Mỗi bảng hiện khởi tạo rỗng. Bản xem trước trên `/dashboard-preview` sử dụng fixture riêng.

| Bảng | Dữ liệu đầu vào |
| --- | --- |
| `departments` | Danh mục Bộ môn. Gắn `faculty_id` với `fms_access.faculties.id`. Với Trưởng Bộ môn, tên Bộ môn phải khớp tên đã cấp trong `fms_access.assignments.department`. |
| `period_metrics` | `department_id`, `start_year` như `2026` cho năm `2026-2027`, `semester` là `1` hoặc `2`, và cặp `numerator`/`denominator` của từng `metric`. Giờ giảng `teaching_hours` và nghiên cứu `research_hours` dùng giờ thực hiện/định mức của từng `user_id`. Công bố `indexed_publications` dùng số bài/chỉ tiêu. Nhập một dòng tổng hợp đã khử trùng theo Bộ môn với `user_id = NULL` và dòng theo người nếu có. Hai chỉ số `on_time_graduation`, `student_warning` dùng số sinh viên trên tổng số của nhóm, với `user_id = NULL`. Các số liệu theo học kỳ phải là phần đóng góp riêng của kỳ để tránh cộng trùng khi chọn Cả năm. |
| `course_outcomes` | Mỗi lớp học phần có `section_code`, `title`, `failed`, `total`, kỳ, Bộ môn và `instructor_id` nếu biết. Backend tính cảnh báo khi tỷ lệ trượt vượt 30%. |
| `warnings` | Cảnh báo đã xác minh từ nguồn đồ án hoặc phòng Lab. Gắn kỳ, Bộ môn, `portfolio` là `training`/`research` và `user_id` nếu cảnh báo thuộc một cá nhân. Điền `resolved_at` khi đã xử lý. |
| `approvals` | Hồ sơ trình ký với `submitted_at`, phạm vi Bộ môn, kỳ và mảng phụ trách. Điền `resolved_at` khi kết thúc xử lý. Hồ sơ chờ trên 48 giờ sinh cảnh báo. |

Có thể đối chiếu khóa khi chuẩn bị dữ liệu trong Query Tool của pgAdmin.

```sql
SELECT id, name FROM fms_access.faculties ORDER BY name;
SELECT id, faculty_id, name FROM fms_dashboard.departments ORDER BY name;
SELECT id, username, name FROM fms_access.users ORDER BY username;
```

`updatedAt` lấy từ lần cập nhật KPI mới nhất thuộc bộ lọc và có thể là `null` khi chưa có KPI. Dashboard hiện cộng tử số và mẫu số riêng rồi mới tính tỷ lệ. Cảnh báo giờ giảng dùng từng bản ghi giảng viên/học kỳ, còn cảnh báo trượt dùng từng lớp. Vai trò Admin xem trạng thái dịch vụ, dữ liệu vận hành chưa có nguồn được bỏ qua.

## Kiểu dữ liệu phản hồi

| Kiểu | Trường |
| --- | --- |
| `DashboardSummary` | `scope: DashboardScope`, `filters: DashboardFilters`, `academicYears: string[]`, `departments: Department[]`, `updatedAt: string \| null`, `permissions: { viewApprovals: boolean, exportReports: boolean }`. Nếu `kind: "academic"` thì `metrics: AcademicMetrics`. Nếu `kind: "operations"` thì `metrics: OperationsMetrics`. |
| `DashboardScope` | `role: DashboardRole`, `kind: "faculty" \| "portfolio" \| "department" \| "personal" \| "system"`, `label: string`, `portfolio?: "training" \| "research"`. `DashboardRole` là một trong sáu mã ở bảng vai trò. |
| `Department` | `id: string`, `name: string`, `shortName: string`. |
| `Progress` | `completed: number`, `target: number`. Hai số cùng đơn vị. |
| `Rate` | `count: number`, `total: number`. `total: 0` là chưa có mẫu để tính tỷ lệ. |
| `AcademicMetrics` | `teachingHours?: Progress \| null`, `indexedPublications?: Progress \| null`, `onTimeGraduation?: Rate \| null`, `studentWarning?: Rate \| null`. Dùng `null` khi chỉ số thiếu dữ liệu hoặc nằm ngoài phạm vi. |
| `OperationsMetrics` | `apiStatus: "operational" \| "degraded" \| "offline"`, `lastSyncAt: string \| null`, `reportJobsPending?: number`, `reportJobsFailed?: number`. |
| `WorkloadRow` | `id: string`, `name: string`, `teachingHours?: Progress`, `researchHours?: Progress`. |
| `EarlyWarning` | `id: string`, `kind: WarningKind`, `severity: "urgent" \| "attention"`, `title: string`, `subject: string`, `departmentId: string`, `occurredAt: string`, `current: string`, `threshold: string`, `description: string`. |
| `PendingApproval` | `id: string`, `title: string`, `category: string`, `submittedBy: string`, `departmentId: string`, `submittedAt: string`, `durationHours: number`, `description: string`. |

`WarningKind` gồm `overQuota`, `highFailure`, `signatureOverdue`, `thesisOverdue` và `labUnavailable`. Ba loại đầu có quy tắc trong SRS. Hai loại còn lại dùng khi có dữ liệu từ mô-đun nguồn. API xếp cảnh báo `urgent` trước `attention` và ưu tiên mới nhất trong từng nhóm. Hồ sơ chờ duyệt xếp hồ sơ chờ lâu nhất lên trước. Các mảng trả `[]` khi không có bản ghi. `updatedAt` là thời điểm chốt dữ liệu nghiệp vụ.

### Quy tắc tính KPI và cảnh báo

- Giờ giảng dùng giờ đã quy đổi và định mức tương ứng. Công bố dùng số bài ISI/Scopus trong kỳ so với chỉ tiêu được phê duyệt, theo chính sách ghi nhận và khử trùng lặp của Khoa.
- Tỷ lệ tốt nghiệp đúng hạn và cảnh báo học vụ trả tử số và mẫu số. Chốt định nghĩa nhóm sinh viên đủ điều kiện đưa vào mẫu số trước khi triển khai backend.
- Cảnh báo khi giờ quy đổi vượt `150%` định mức, tỷ lệ trượt vượt `30%`, hoặc hồ sơ còn chờ xử lý quá `48` giờ. So sánh với tỷ lệ và thời lượng gốc trước khi làm tròn để hiển thị. Bản ghi đúng bằng ngưỡng không gắn cờ theo quy tắc này. Mẫu số bằng `0` không dùng để so ngưỡng.
- Chốt mốc bắt đầu, lịch làm việc nếu áp dụng, cách xử lý hồ sơ chuyển người duyệt và chu kỳ cập nhật trước khi đưa số liệu thật vào sử dụng.

### Ví dụ tổng quan

```json
{
  "kind": "academic",
  "scope": { "role": "Dean", "kind": "faculty", "label": "Toàn Khoa" },
  "filters": { "academicYear": "2025-2026", "semester": "1" },
  "academicYears": ["2025-2026", "2024-2025"],
  "departments": [{ "id": "se", "name": "Công nghệ phần mềm", "shortName": "CNPM" }],
  "updatedAt": "2026-12-05T08:00:00Z",
  "permissions": { "viewApprovals": true, "exportReports": true },
  "metrics": {
    "teachingHours": { "completed": 3584, "target": 4120 },
    "indexedPublications": { "completed": 16, "target": 24 },
    "onTimeGraduation": { "count": 218, "total": 250 },
    "studentWarning": { "count": 35, "total": 612 }
  }
}
```

## Báo cáo và tệp xuất

`ReportRequest` có `template: "accreditation"`, `format: "xlsx" | "pdf"` và `filters: DashboardFilters`. `ReportJob` có `id: string`, `format: ReportFormat` và một trạng thái sau.

| `status` | Trường bổ sung |
| --- | --- |
| `queued`, `running` | Frontend tiếp tục kiểm tra trạng thái job. |
| `failed` | `message: string`, nội dung có thể hiển thị cho người dùng. |
| `ready` | API đồng bộ trả `artifact.kind` là `spreadsheet` hoặc `print` và `artifact.sheet: { title, subtitle, rows }`. Trình duyệt tạo XLSX hoặc mở bản in PDF từ dữ liệu này. |

```json
{
  "id": "report-0192",
  "format": "xlsx",
  "status": "ready",
  "artifact": {
    "kind": "spreadsheet",
    "fileName": "fms-2025-2026-1.xlsx",
    "sheet": { "title": "Báo cáo phục vụ kiểm định", "subtitle": "Toàn Khoa · 2025-2026 · Học kỳ 1", "rows": [["Giờ giảng", 3584, 4120]] }
  }
}
```

Tệp ghi phạm vi, năm và kỳ. Mẫu hiện tại tổng hợp KPI, khối lượng và cảnh báo. Mẫu chính thức AUN-QA, ABET và Bộ GD&ĐT cần được chốt với Khoa.

## Lỗi và chuyển sang API thật

| HTTP | Trường hợp |
| --- | --- |
| `400` | Bộ lọc, định dạng hoặc dữ liệu request không hợp lệ. |
| `401` | Phiên hết hạn hoặc chưa xác thực. |
| `403` | Vai trò hoặc phạm vi không có quyền đọc hay xuất. |
| `404` | Job không tồn tại hoặc không thể truy cập theo chính sách API. |
| `409` | Phạm vi đang chọn đã thay đổi kể từ lần tải Dashboard. |
| `429`, `503` | Dịch vụ quá tải hoặc tạm gián đoạn. |

Trả `application/problem+json` cho lỗi HTTP với `status`, `title` và thông tin lỗi trường hợp cần thiết. Tích hợp qua `dashboardHttpGateway`. Giữ cấu trúc phản hồi hoặc cập nhật một chỗ ở adapter khi backend chốt khác biệt. Kiểm thử số liệu và tệp xuất cho cùng một bộ lọc, phiên hết hạn, phạm vi không hợp lệ và tải lại qua URL của người dùng khác.
