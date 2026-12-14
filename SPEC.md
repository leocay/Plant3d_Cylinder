# SPEC — CreateCylinder (Plugin AutoCAD Plant 3D 2026)

> Tổng hợp yêu cầu và hành vi hiện tại của code (cập nhật 2026-12-14).
> Trạng thái: build thành công; **chưa kiểm thử trong Plant 3D**.

## 1. Mục tiêu

Tạo khối **cylinder (3D Solid)** bao quanh **Valve** / **Flange** (Pipe Inline Asset) trong AutoCAD Plant 3D,
kích thước tính từ thuộc tính Plant 3D và bảng đường kính mặt bích `FlangeDiameter.csv`.

## 2. Môi trường

| Mục | Giá trị |
|---|---|
| Sản phẩm | AutoCAD **Plant 3D 2026** (chạy trên AutoCAD thường sẽ báo lỗi) |
| Framework | `net8.0-windows`, x64 — chạy được trên AutoCAD 2026 bản gốc (.NET 8) và bản cập nhật (.NET 10) |
| Thư viện AutoCAD | NuGet `AutoCAD.NET 25.1.0` (không chép ra bin) |
| Thư viện Plant 3D | Không tham chiếu lúc build; gọi qua **reflection** lúc chạy (`Services/Plant3dApi.cs`) |
| Đầu ra | `CreateCylinder.dll` |
| Debug (F5) | Profile **Plant 3D 2026**: mở `acad.exe /product PLNT3D`, tự `NETLOAD` qua `DebugLoad.scr` |
| Ngôn ngữ thông báo | **Tiếng Anh** (mọi prompt / cảnh báo / lỗi / kết quả trên dòng lệnh) |

## 3. Lệnh

| Lệnh | Chức năng |
|---|---|
| `CCL` | Chọn Valve/Flange → đọc thuộc tính → tạo cylinder |
| `CC_TEST` | Kiểm tra plugin đã nạp |

## 4. Luồng lệnh `CCL`

1. **Đọc `FlangeDiameter.csv`** (mục 6). Thiếu file / không mở được → `Error: ...` và **kết thúc lệnh**.
2. **Chọn chế độ** `Select mode [Single/Multi] <Single>:` (Enter = Single).
3. **Chọn đối tượng** `Select a Pipe Inline Asset (flange, valve...):` — chỉ chấp nhận `PipeInlineAsset`, chọn sai thì yêu cầu chọn lại.
4. **Đọc thuộc tính** vào model `PipeInlineAssetInfo` (mục 5) và in model ra dòng lệnh.
5. **Tính và tạo cylinder** (mục 7, 8); in kết quả `Cylinder created: L = ..., R = ...[, Flange D = ...]`
   hoặc `Cylinder not created: <lý do>`.
6. **Single**: kết thúc. **Multi**: quay lại bước 3 cho tới khi bấm **Esc**.

Model đọc được lưu trong `Commands.LastResults` (lần chạy gần nhất).

## 5. Dữ liệu đọc từ đối tượng

### 5.1 `PipeInlineAssetInfo` (thông tin chung)

Data Manager lấy theo cách: `PlantApplication.CurrentProject.ProjectParts["Piping"].DataLinksManager`
→ `rowId = FindAcPpRowId(objectId)` → `GetAllProperties(rowId, true)`.

| Thuộc tính | Kiểu | Nguồn | Giá trị rỗng / thiếu |
|---|---|---|---|
| `ObjectId`, `Handle` | ObjectId, string | Đối tượng | — |
| `ClassName` | string | Data Manager (`GetObjectClassname`), ví dụ `Valve`, `Flange` | `""` |
| `Size` | string | Data Manager `"Size"`, ví dụ `"15"` | `""` (tính = 0 khi tra csv) |
| `Length` | double | Data Manager `"Length"` | 0 |
| `InsulationThickness` | double | Data Manager `"InsulationThickness"` | 0 |
| `Position` | Point3d (WCS) | Đối tượng 3D (`Part.Position`) | — |
| `CenterOfGravity` | Point3d (WCS) | Đối tượng 3D (`Part.CenterOfGravity`) | — |
| `Ports` | List<PortInfo> | Đối tượng 3D (mục 5.2) | — |

- Tên thuộc tính Data Manager không phân biệt hoa/thường.
- Giá trị số có chữ (vd. `"6.35 mm"`) → lấy phần số và in `Warning: ... is not a plain number ...`.

### 5.2 `PortInfo` (từng đầu nối: S1, S2...)

Lấy port **Static** (`Part.GetPorts(PortType.Static)`); nếu không có thì lấy Static + Dynamic. Không lấy port Symbolic.

| Thuộc tính | Kiểu | Nguồn | Giá trị rỗng / thiếu |
|---|---|---|---|
| `Name` | string | `Port.Name` | — |
| `Position` | Point3d (WCS) | `Port.Position` | — |
| `Direction` | Vector3d | `Port.Direction` | — |
| `EndType` | string | `Port.EndType` | — |
| `NominalDiameter`, `NominalDiameterUnit` | double, string | `Port.NominalDiameter` (Value, Units) | 0, `""` |
| `EngagementLength` | double | `Port.EngagementLength` | 0 |
| `MatchingPipeOd` | double | Thuộc tính spec của port: `Part.PortProperties(name).PropValue("MatchingPipeOd")` | 0 |
| `PressureClass` | string | như trên, `"PressureClass"` | `""` (tính = 0 khi tra csv) |
| `FlangeThickness` | double? | như trên, `"FlangeThickness"` | `null` = `""` (tính = 0) |

## 6. `FlangeDiameter.csv`

| Mục | Quy định |
|---|---|
| Vị trí | **Cùng thư mục với `CreateCylinder.dll`**. Người dùng tự chuẩn bị; build không chép file |
| Thời điểm đọc | Mỗi lần chạy `CCL` (đọc lại) |
| Định dạng | Phân cách **dấu phẩy**, số dùng dấu chấm; dòng 1 là tiêu đề, dữ liệu từ **dòng 2** |
| Cột | A = `PressureClass` (string), B = `Size` (double), C = `D` (double) |
| Lưu trữ | Bộ nhớ: `FlangeDiameterTable.Rows` (`List<FlangeDiameterRow>`) |
| Thiếu file / không mở được | `Error: ...` → kết thúc lệnh |
| Dòng sai định dạng | `Warning: ... Line N skipped` → bỏ qua dòng, lệnh chạy tiếp |
| Bản Debug | In toàn bộ dữ liệu đã đọc (`[DEBUG] ...`); bản Release không in |
| Đọc khi file đang mở trong Excel | Được |

**Tra D:** dòng có `Size` = `Size` của đối tượng (so theo số) **và** `PressureClass` = `PressureClass` của **S1**
(so chuỗi không phân biệt hoa/thường, hoặc so theo số nếu cả hai là số). Giá trị rỗng → 0.

## 7. Quy tắc tính cylinder

Ký hiệu: `Ins` = `InsulationThickness`, `D` = đường kính mặt bích tra từ csv. Mọi giá trị rỗng `""` tính = 0.

| | **Valve** (`ClassName = Valve`) | **Flange** (`ClassName = Flange`) |
|---|---|---|
| Vị trí (tâm) | `CenterOfGravity` | `CenterOfGravity` |
| Phương trục | `S1.Position → S2.Position` | `S1.Position → S2.Position` |
| Chiều dài | `Length + 2 × Ins` | `S1.FlangeThickness + 2 × Ins` |
| Bán kính | `S1.FlangeThickness = ""` → `S1.MatchingPipeOd / 2 + Ins + 50`<br>`S1.FlangeThickness ≠ ""` → `D / 2 + Ins + 50` | `D / 2 + Ins` |

- So khớp `ClassName` **chính xác** `Valve` / `Flange` (không phân biệt hoa/thường). Lớp khác (vd. `BlindFlange`) → không tạo.
- `50` là hằng số `CylinderBuilder.ValveExtraRadius` (đơn vị bản vẽ).
- `S1.FlangeThickness = 0` (có giá trị 0) được coi là **khác `""`**.

## 8. Tạo cylinder

Dùng lệnh AutoCAD **CYLINDER** để khối tạo ra là *Solid type: Cylinder*, chỉnh được Base radius / Height trong Properties palette và bằng grip:

```
_.CYLINDER  _non <tâm đáy>  <bán kính>  _A  _non <điểm cuối trục>
```

- Tâm đáy = `Center − Axis × L/2`; điểm cuối trục = `Center + Axis × L/2`.
- Tọa độ đổi từ WCS sang **UCS hiện hành** trước khi đưa vào lệnh.
- `_non` trước mỗi điểm: bỏ qua Object Snap.
- Layer hiện hành, không gian hiện tại. Mỗi cylinder là một lần chạy lệnh (Undo từng cái).
- Lấy đối tượng vừa tạo bằng `EntLast`; nếu không có đối tượng mới → báo lỗi.

## 9. Xử lý lỗi

| Tình huống | Thông báo | Kết quả |
|---|---|---|
| Thiếu / không đọc được `FlangeDiameter.csv` | `Error: File not found: ...` / `Error: Unable to read ...` | Kết thúc lệnh |
| Không chạy trong Plant 3D | `AutoCAD Plant 3D libraries not found...` | Kết thúc lệnh |
| Chưa mở project | `No Plant 3D project is open...` | Kết thúc lệnh |
| Đối tượng không có trong Data Manager | `The selected object is not linked to the Plant 3D Data Manager.` | Kết thúc lệnh |
| Esc | — | Kết thúc lệnh |
| `ClassName` không phải Valve / Flange | `Cylinder not created: ClassName = "..." is not Valve or Flange.` | Bỏ qua, Multi chọn tiếp |
| Thiếu port S1 hoặc S2 | `Cylinder not created: Port S1 or S2 not found.` | Bỏ qua, Multi chọn tiếp |
| S1 trùng vị trí S2 | `Cylinder not created: S1 and S2 are at the same position...` | Bỏ qua, Multi chọn tiếp |
| Không tra được D | `Cylinder not created: No row in FlangeDiameter.csv matches Size = ... and PressureClass (S1) = ...` | Bỏ qua, Multi chọn tiếp |
| Chiều dài / bán kính ≤ 0 | `Cylinder not created: Invalid cylinder length/radius (...)` | Bỏ qua, Multi chọn tiếp |
| Lệnh CYLINDER không tạo được đối tượng | `Cylinder not created: CYLINDER command did not create an object.` | Bỏ qua, Multi chọn tiếp |
| Lỗi bất ngờ | `[CCL] Error: ...` | Kết thúc lệnh |

## 10. Triển khai sang máy khác

Chép **`CreateCylinder.dll`** và **`FlangeDiameter.csv`** vào cùng một thư mục (đường dẫn không dấu tiếng Việt),
mở **Plant 3D 2026** → `NETLOAD` → `CCL`.
Không chép `acdbmgd.dll`, `acmgd.dll`, `accoremgd.dll`, `PnP*.dll`. File tải qua email/zip: Properties → **Unblock**.

## 11. Điểm còn mở / cần kiểm chứng trên bản vẽ thật

1. **Dữ liệu port** (`MatchingPipeOd`, `PressureClass`, `FlangeThickness`) đang lấy từ thuộc tính spec của port trên
   đối tượng 3D. Data Manager cũng có dữ liệu từng port (bảng `Port`, quan hệ `PartPort`) — chưa quyết định chuyển nguồn.
2. Part **custom** có thể không có thuộc tính spec của port → các giá trị trên = 0 / `""`.
3. **Đơn vị**: công thức cộng trực tiếp giá trị Data Manager / port với tọa độ bản vẽ — đúng khi project và bản vẽ cùng đơn vị (mm).
4. Công thức tính (mục 7) do người dùng quy định và sẽ cập nhật sau.

## 12. Cấu trúc mã nguồn

```
CreateCylinder/
├─ App.cs                            Điểm vào plugin
├─ Commands.cs                       Lệnh CCL, CC_TEST; đọc csv; gọi tạo cylinder
├─ Models/PipeInlineAssetInfo.cs     Thông tin chung của đối tượng
├─ Models/PortInfo.cs                Thông tin từng port (S1, S2...)
├─ Models/FlangeDiameterRow.cs       Một dòng FlangeDiameter.csv
├─ Services/PipeInlineAssetReader.cs Chọn đối tượng + đọc Data Manager
├─ Services/FlangeDiameterTable.cs   Đọc csv, tra D
├─ Services/CylinderBuilder.cs       Tính kích thước + tạo cylinder bằng lệnh CYLINDER
└─ Services/Plant3dApi.cs            Gọi API Plant 3D qua reflection
```
