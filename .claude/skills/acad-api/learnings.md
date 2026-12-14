# Learnings Log — AutoCAD / Civil 3D / Plant 3D

Append-only knowledge accumulation file. The AI records verified discoveries here during development sessions. **Never delete entries** — only append new ones or mark existing ones as promoted.

## How this works

1. During a development session, the AI encounters a new gotcha, API behavior, or corrected pattern that is **not already documented** in the skill files.
2. The AI appends it here with today's date, category, and a brief description.
3. A human reviews the entry, verifies it against SDK docs or runtime behavior.
4. Once verified, the entry is **promoted** — moved into the appropriate skill file (`autocad-api.md`, `civil3d-api.md`, `plant3d-api.md`, or `scaffold.md`) and marked below with `Promoted to:`.

## Entry format

```
## [YYYY-MM-DD] Category — Short title
- What was discovered (exact API behavior, error message, correct usage)
- Why it matters (what breaks if you get it wrong)
- Source: how it was verified (SDK sample path, runtime test, official docs URL)
- Promoted to: *(pending)* or `skill-file.md` > Section Name
```

---

## Entries

*(No entries yet — the AI will append discoveries below this line as they occur.)*

## [2026-12-14] Scaffold — AutoCAD 2026 bản cập nhật R25.1.179 chạy trên .NET 10, không phải .NET 8
- Các DLL quản lý trong `C:\Program Files\Autodesk\AutoCAD 2026` (acdbmgd, accoremgd, acmgd 25.1.0.0) tham chiếu `System.Runtime 10.0.0.0`; `acdbmgd.runtimeconfig.json` ghi `"tfm": "net10.0"`.
- Nếu target `net8.0-windows` thì build lỗi `CS1705: Assembly 'Acdbmgd' ... uses 'System.Runtime, Version=10.0.0.0' which has a higher version than referenced assembly 'System.Runtime' ... 8.0.0.0`. Phải dùng `net10.0-windows`.
- Cách kiểm tra: đọc `<AcadDir>\acdbmgd.runtimeconfig.json` trước khi chọn TargetFramework, đừng mặc định 2026 = .NET 8.
- Source: build thực tế với AutoCAD 2026 R25.1.179.0.0 + .NET SDK 11.0.101.
- Promoted to: *(pending)*
