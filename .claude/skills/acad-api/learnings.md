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

## [2026-12-14] Scaffold — AutoCAD 2026 có 2 đời runtime: 25.1.0 (.NET 8) và 25.1.1 (.NET 10) — target net8 để chạy được cả hai
- NuGet: `AutoCAD.NET 25.1.0` có group `net8.0`; `AutoCAD.NET 25.1.1` có group `net10.0`. Bản cài cập nhật (R25.1.179) dùng DLL .NET 10.
- Plugin target `net10.0-windows` build từ DLL của máy đã cập nhật sẽ KHÔNG nạp được trên máy AutoCAD 2026 chưa cập nhật (.NET 8).
- Cách làm portable: `net8.0-windows` + `<PackageReference Include="AutoCAD.NET" Version="25.1.0" ExcludeAssets="runtime" />` + `<CheckEolTargetFramework>false</CheckEolTargetFramework>`. DLL .NET 8 vẫn chạy trên host .NET 10.
- DLL Plant 3D (PnP3dObjectsMgd, PnPDataLinks) trong bản cài .NET 10 tham chiếu System.Runtime 10 → không compile được với net8 (CS1705). Giải pháp: gọi API Plant 3D qua reflection (tìm assembly đã nạp, fallback `<AcadDir>\PLNT3D\`), hoặc dùng Plant SDK 2026 bản .NET 8.
- Source: nuspec trên nuget.org + build thực tế; chưa kiểm chứng chạy trên máy .NET 8.
- Promoted to: *(pending)* — thay thế/bổ sung mục "[2026-12-14] AutoCAD 2026 bản cập nhật R25.1.179 chạy trên .NET 10" ở trên.

## [2026-12-14] Plant 3D — Data Manager không có cột "Size"; "Size" trên Properties palette = NominalDiameter
- Trong Piping.dcf (SQLite), không bảng nào có cột `Size`. NHƯNG `dlm.GetAllProperties(rowId, true)` với `dlm = PlantApplication.CurrentProject.ProjectParts["Piping"].DataLinksManager` vẫn trả key `"Size"` (thuộc tính ảo, ví dụ "15") — đã kiểm chứng ở plugin khác của user. Dùng đúng cách này để lấy Size; `NominalDiameter` là cột lưu thật.
- Thuộc tính part-level nằm ở bảng `EngineeringItems`: `NominalDiameter, NominalUnit, MatchingPipeOd, EndType, FlangeThickness, PressureClass, ConnectionPortCount, Position X/Y/Z, COG X/Y/Z`...; `InsulationThickness` ở `PipeRunComponent`; `Length` ở `Valve`.
- Dữ liệu TỪNG PORT có trong Data Manager: bảng `Port` (`PortName, NominalDiameter, MatchingPipeOd, EndType, FlangeThickness, PressureClass, ...`), nối với part qua quan hệ `PartPort` (cột `Part`, `Port`, `Name`).
- `PnPBase.PnPClassName` có thể là `Valve`, `Flange`, `BlindFlange` (tùy project, không nhất thiết là GateValve...).
- Source: đọc schema bản sao Piping.dcf của một project thật (Plant 3D 2026).
- Promoted to: *(pending)*
