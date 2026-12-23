# Kế hoạch Module 1 FMS

Phạm vi theo SRS FR-1.1 đến FR-1.3 là Dashboard điều hành, cảnh báo sớm và báo cáo. File tổng hợp chức năng dùng cách đánh số khác. Trang đăng nhập hiện có là điểm vào Dashboard.

## Điều phối

| Thứ tự | Người phụ trách | Việc bàn giao |
| --- | --- | --- |
| 1 | Điều phối | Chốt phạm vi, phân quyền sáu vai trò và tiêu chí nghiệm thu. |
| 2 | Sol 6.2 High | Làm giao diện React, dữ liệu mock, thao tác demo và lớp dịch vụ có kiểu dữ liệu để nối API. |
| 3 | Điều phối | Đối chiếu các kiểu dữ liệu với đặc tả, viết danh mục API và chạy kiểm tra trình duyệt. |
| 4 | Astra Medium | Review độc lập mã, ranh giới quyền, luồng thao tác và bản hiển thị desktop/mobile. |
| 5 | Sol 6.2 High và điều phối | Sửa các vấn đề ảnh hưởng nghiệm thu, kiểm tra lại và bàn giao. |

## Tiêu chí nghiệm thu

- Mở được sáu vai trò demo. Mỗi vai trò thấy đúng KPI, cảnh báo và thao tác được phép trong phạm vi Khoa, mảng phụ trách, Bộ môn, cá nhân hoặc hệ thống.
- Thay bộ lọc làm đổi dữ liệu thực tế trên màn hình. Cảnh báo có loại, mức độ và nội dung. Chi tiết được xem bằng chuột hoặc bàn phím. Giao diện có trạng thái tải, lỗi và mất dữ liệu phù hợp.
- Ngưỡng gốc là vượt `150%` định mức, tỷ lệ trượt trên `30%` và hồ sơ trình ký quá `48 giờ`. Báo cáo và phê duyệt demo ghi rõ phạm vi mô phỏng.
- Giữ phiên đăng nhập và điều hướng hiện có. Vai trò demo không tạo hoặc thay đổi phiên xác thực thật. Người dùng thật được cấp quyền và xác minh phạm vi ở backend khi tích hợp.
- Xác thực `npm run build`, bố cục desktop/mobile và sổ API có endpoint, request, response, lỗi và quyền cần xác minh.

## Hướng giao diện

Dashboard là mặt làm việc của Khoa. Sidebar xanh đậm dùng logo VKU đã có. Phần nội dung dùng nền sáng, đường phân cách mảnh và Be Vietnam Pro. Ưu tiên số liệu, cảnh báo cần xử lý và bảng công việc ngay trong khung đầu. Tên trạng thái đi kèm màu để đọc được khi khó phân biệt màu.
