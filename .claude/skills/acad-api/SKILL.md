---
name: acad-api
description: Viết, scaffold và debug plugin .NET cho AutoCAD, Civil 3D và Plant 3D 2027 (kể cả accoreconsole/Design Automation). Dùng khi tạo project plugin mới, tra API, namespace, DLL, NuGet, Plant 3D Project/Data Manager, hoặc tìm sample trong SDK.
---

# AutoCAD / Civil 3D / Plant 3D .NET API

Bộ tài liệu đã kiểm chứng với AutoCAD 2027 (26.0.0) / .NET 10. Coi đây là nguồn đúng khi sinh code plugin.

## Đọc file nào

Chỉ đọc file liên quan đến việc đang làm:

| Việc cần làm | File |
|---|---|
| Tạo project plugin mới (csproj, package, các bước dựng) | [scaffold.md](scaffold.md) |
| API AutoCAD: DLL → namespace, pattern, accoreconsole | [autocad-api.md](autocad-api.md) |
| API Civil 3D | [civil3d-api.md](civil3d-api.md) |
| API Plant 3D: Project, Data Manager, cầu nối AcDb ↔ PnP | [plant3d-api.md](plant3d-api.md) |
| Tìm sample / API trong SDK bằng ripgrep | [code-sleuth.md](code-sleuth.md) |
| Lỗi và kinh nghiệm đã gặp | [learnings.md](learnings.md) |

## Quy trình

1. Xác định sản phẩm đích (AutoCAD, Civil 3D, Plant 3D, hay chạy headless).
2. Đọc file API tương ứng ở bảng trên, và xem [learnings.md](learnings.md) để tránh lặp lại lỗi cũ.
3. Nếu chưa chắc về một API, dùng cách trong [code-sleuth.md](code-sleuth.md) để tìm sample trong SDK trước khi tự viết.
4. Plugin phải chạy trong accoreconsole hoặc Design Automation thì không tham chiếu `AcMgd.dll`; chỉ dùng `AcCoreMgd` + `AcDbMgd`.
5. Khi gặp lỗi mới và đã tìm ra cách sửa, ghi thêm một mục vào [learnings.md](learnings.md) theo đúng định dạng trong file đó.
