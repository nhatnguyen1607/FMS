# Frontend

React, TypeScript và Vite. Cần Node.js `22.13+` trong dòng 22, hoặc `24+`. Các lệnh chạy bằng PowerShell từ thư mục gốc của dự án.

```powershell
npm.cmd --prefix frontend ci
npm.cmd --prefix frontend run dev
```

## Kiểm tra

```powershell
npm.cmd --prefix frontend run lint
npm.cmd --prefix frontend test
npm.cmd --prefix frontend run build
```

Lint chặn một tính năng import tính năng khác. Phần dùng chung đặt ở `src/shared`.
