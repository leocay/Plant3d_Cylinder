# CreateCylinder — Plugin AutoCAD Plant 3D 2026

Tạo cylinder (Solid3d) bao quanh flange/valve (Pipe Inline Asset) trong Plant 3D.

## Lệnh

Mọi thông báo trên dòng lệnh bằng **tiếng Anh**.

| Lệnh | Chức năng |
|---|---|
| `CCL` | Chọn Pipe Inline Asset → đọc thuộc tính → tạo cylinder. Chế độ `Single` (1 lần) / `Multi` (lặp tới khi Esc) |
| `CC_TEST` | Kiểm tra plugin đã nạp |

## Quy tắc tính

| Mục | Nguồn |
|---|---|
| `ClassName`, `Size`, `Length`, `InsulationThickness` | Data Manager. Giá trị rỗng `""` / thiếu → tính bằng 0 (kể cả `Size`, `PressureClass` khi tra csv) |
| Port (S1, S2): `Position`, `MatchingPipeOd`, `PressureClass`, `FlangeThickness` | Port trên đối tượng 3D. Giá trị rỗng `""` → tính bằng 0 (riêng điều kiện Valve vẫn xét S1.FlangeThickness = `""`) |
| `CenterOfGravity` | Đối tượng 3D (WCS) |
| D (đường kính mặt bích) | `FlangeDiameter.csv`: dòng có `Size` = Size của đối tượng **và** `PressureClass` = PressureClass của **S1** |

| | **Valve** (`ClassName = Valve`) | **Flange** (`ClassName = Flange`) |
|---|---|---|
| Vị trí | CenterOfGravity | CenterOfGravity |
| Phương | S1.Position → S2.Position | S1.Position → S2.Position |
| Chiều dài | `Length + 2 × InsulationThickness` | `S1.FlangeThickness + 2 × InsulationThickness` |
| Bán kính | S1.FlangeThickness = `""`: `S1.MatchingPipeOd / 2 + InsulationThickness + 50`<br>S1.FlangeThickness ≠ `""`: `D / 2 + InsulationThickness + 50` | `D / 2 + InsulationThickness` |

## Khi nào lệnh dừng / bỏ qua

| Tình huống | Kết quả |
|---|---|
| Esc | Kết thúc lệnh |
| Bản vẽ không thuộc project Plant 3D | Báo lỗi, kết thúc lệnh |
| ClassName không phải `Valve` / `Flange`, thiếu port S1/S2, S1 trùng S2, không tra được D trong csv | Báo lỗi, không tạo cylinder, Multi vẫn chọn tiếp |
| Giá trị có chữ (vd. `"6.35 mm"`) | Lấy phần số và in **cảnh báo** để kiểm tra |

## ⚠ Lưu ý khi sử dụng

### Về kết quả hình học (cần kiểm tra trên bản vẽ thật)
1. **Hướng trục Position → COG có thể sai với valve.** Với van có tay quay / actuator, COG thường lệch về phía tay quay
   (vuông góc với tuyến ống) → cylinder sẽ nằm **dọc theo ty van** thay vì dọc theo ống.
   Với van đối xứng, COG có thể trùng Position → không tạo được cylinder.
2. **Tâm cylinder = COG không phải là điểm giữa chiều dài part.** Flange cổ hàn (WN) có COG lệch về phía mặt bích
   → cylinder bị lệch so với 2 đầu part.
3. **`FlangeThickness` trong Plant 3D là chiều dày mặt bích (theo trục ống), không phải bán kính.**
   Ví dụ flange DN100: FlangeThickness ≈ 24 mm trong khi OD mặt bích ≈ 220 mm
   → bán kính `FlangeThickness + InsulationThickness` có thể **nhỏ hơn cả ống**. Van đầu bích (FL) cũng có FlangeThickness ≠ 0.
4. **COG do người dùng sửa tay** (`IsUserCenterOfGravity`) có thể nằm bất kỳ đâu → vị trí/hướng cylinder theo đó.
5. Insulation: lấy theo giá trị `InsulationThickness` trong Data Manager, không xét bảo ôn đang bật hay tắt.

### Về dữ liệu
6. Tên thuộc tính phải đúng như trong Data Manager của project: `MatchingPipeOd`, `Length`, `InsulationThickness`,
   `FlangeThickness` (không phân biệt hoa/thường). Nếu Project Setup đặt tên khác → giá trị bị coi là 0
   (riêng `Length` → lệnh kết thúc).
7. **Đơn vị:** công thức cộng trực tiếp các giá trị Data Manager với tọa độ bản vẽ. Chỉ đúng khi project và bản vẽ
   cùng đơn vị (vd. đều mm). Project imperial / spec trộn inch–mm cần kiểm tra lại.
8. Cylinder được tạo bằng lệnh **CYLINDER** của AutoCAD (chỉnh được Base radius / Height trong Properties palette và bằng grip), trên **layer hiện hành**, trong **không gian hiện tại**. Tọa độ được tự đổi theo UCS hiện hành, Object Snap được bỏ qua (`_non`). Chọn cùng một đối tượng 2 lần → 2 cylinder chồng nhau.
9. Mỗi cylinder là một thao tác riêng: `U` (Undo) xóa từng cylinder một.

### Về build / debug
10. **Tắt Plant 3D trước khi build / F5.** AutoCAD khóa DLL đang nạp → build lỗi *"file is locked by AutoCAD Application"*.
    Nếu Visual Studio hỏi chạy bản build cũ → chọn **No**.
11. AutoCAD **không gỡ được DLL .NET** trong phiên đang chạy → sửa code xong phải mở lại Plant 3D.
12. Chọn profile **Plant 3D 2026** khi F5. Chạy `CCL` trong AutoCAD thường sẽ báo *"AutoCAD Plant 3D libraries not found"*.
13. F5 tự NETLOAD qua `DebugLoad.scr` (tham số `/b`). Nếu gõ `CCL` báo *Unknown command* → gõ `NETLOAD` và chọn
    `CreateCylinder\bin\x64\Debug\net8.0-windows\CreateCylinder.dll`. Đường dẫn dự án nên **không có dấu tiếng Việt**.
14. SECURELOAD: lần đầu AutoCAD hỏi có tin cậy DLL không → chọn **Load** (hoặc thêm thư mục chứa DLL vào `TRUSTEDPATHS`).
15. Build cần **Internet lần đầu** để tải gói NuGet `AutoCAD.NET 25.1.0` (sau đó dùng cache). Máy build **không cần cài AutoCAD**.
16. Đường dẫn acad.exe khai báo trong `Properties/launchSettings.json` (chỉ dùng khi F5).

## Dùng trên máy khác

**Chép 2 file `CreateCylinder.dll` và `FlangeDiameter.csv`** vào **cùng một thư mục** (trong `bin\x64\Debug\net8.0-windows\` hoặc `bin\x64\Release\net8.0-windows\`).

- **Không chép** `acdbmgd.dll`, `acmgd.dll`, `accoremgd.dll`, `PnP*.dll` theo plugin: máy có Plant 3D đã có sẵn,
  chép kèm sẽ gây lỗi nạp. Project đã cấu hình để build không xuất các file này.
- DLL target **.NET 8** → chạy được trên cả AutoCAD/Plant 3D 2026 bản gốc (25.1.0, .NET 8) và bản cập nhật
  (25.1.1, .NET 10). Bản trước đây target .NET 10 nên **không nạp được trên máy chưa cập nhật** — đây là nguyên nhân thường gặp.
- API Plant 3D được gọi qua reflection (`Services/Plant3dApi.cs`), không phụ thuộc phiên bản PnP*.dll của máy build.
- Chép DLL qua email / zip / tải về: Windows có thể **chặn** file → chuột phải `CreateCylinder.dll` → Properties → tích **Unblock**.
- Đặt DLL ở thư mục không có dấu tiếng Việt, rồi `NETLOAD` trong **Plant 3D** (không phải AutoCAD thường).
- Nếu vẫn lỗi: chụp thông báo trên dòng lệnh sau `NETLOAD` và kiểm tra `Help → About` để biết bản cập nhật AutoCAD.

## FlangeDiameter.csv

- Mỗi lần chạy `CCL` đọc lại file `FlangeDiameter.csv` **cùng thư mục với DLL**, cột A, B, C (`PressureClass`, `Size`, `D`), từ dòng 2.
- Dữ liệu giữ trong bộ nhớ: `FlangeDiameterTable.Rows`.
- Người dùng tự chuẩn bị file đặt cạnh DLL; build **không** chép file này.
- Thiếu file / không mở được file → báo *Error* và **kết thúc lệnh**.
- Dòng sai định dạng → in *Warning*, bỏ qua dòng đó, lệnh vẫn chạy tiếp.
- Bản **Debug** in toàn bộ dữ liệu đã đọc (`[DEBUG] ...`); bản **Release** không in.
- Dấu phân cách cột là **dấu phẩy**, số dùng dấu chấm thập phân.

## Cấu trúc

```
CreateCylinder/
├─ App.cs                            Điểm vào plugin
├─ Commands.cs                       Lệnh CCL, CC_TEST
├─ Models/PipeInlineAssetInfo.cs     Model thuộc tính Pipe Inline Asset
├─ Models/PortInfo.cs                Model đầu nối (S1, S2...)
├─ Models/FlangeDiameterRow.cs       Một dòng FlangeDiameter.csv
├─ Services/PipeInlineAssetReader.cs Chọn đối tượng + đọc Data Manager
├─ Services/CylinderBuilder.cs       Tính kích thước + tạo Solid3d
```
