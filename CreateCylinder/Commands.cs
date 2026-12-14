using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using CreateCylinder.Models;
using CreateCylinder.Services;

namespace CreateCylinder
{
    public class Commands
    {
        private const string KwSingle = "Single";
        private const string KwMulti = "Multi";

        /// <summary>Danh sách model đọc được ở lần chạy CCL gần nhất.</summary>
        public static List<PipeInlineAssetInfo> LastResults { get; } = new List<PipeInlineAssetInfo>();

        /// <summary>
        /// Lệnh thử để kiểm tra plugin đã nạp thành công.
        /// </summary>
        [CommandMethod("CC_TEST")]
        public void Test()
        {
            var ed = Application.DocumentManager.MdiActiveDocument.Editor;
            ed.WriteMessage("\n[CreateCylinder] Plugin is working.");
        }

        /// <summary>
        /// CCL: chọn Pipe Inline Asset, đọc thuộc tính vào model PipeInlineAssetInfo.
        /// Single: chạy 1 lần. Multi: lặp lại cho tới khi người dùng bấm Esc.
        /// </summary>
        [CommandMethod("CCL")]
        public void Ccl()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null)
                return;
            Editor ed = doc.Editor;

            // Mỗi lần chạy CCL: đọc lại FlangeDiameter.csv vào bộ nhớ. Thiếu file => báo lỗi và kết thúc lệnh
            if (!LoadFlangeDiameterTable(ed))
                return;

            // 5. Chọn chế độ Single / Multi
            var pko = new PromptKeywordOptions("\nSelect mode [Single/Multi] <Single>: ", $"{KwSingle} {KwMulti}")
            {
                AllowNone = true,
            };
            PromptResult pkr = ed.GetKeywords(pko);
            if (pkr.Status != PromptStatus.OK && pkr.Status != PromptStatus.None)
                return;
            bool multi = pkr.Status == PromptStatus.OK && pkr.StringResult == KwMulti;

            LastResults.Clear();

            try
            {
                while (true)
                {
                    ReadStatus status = PipeInlineAssetReader.SelectAndRead(doc, out PipeInlineAssetInfo? info);

                    if (status != ReadStatus.Ok || info == null)
                        break; // Esc, không phải flange/valve, hoặc lỗi => kết thúc lệnh

                    // 4. Trả ra model
                    LastResults.Add(info);
                    OnAssetRead(doc, info);

                    // 5.1 Single: chạy 1 lần / 5.2 Multi: chạy lại
                    if (!multi)
                        break;
                }
            }
            catch (System.Exception ex)
            {
                // Báo lỗi trên dòng lệnh thay vì để AutoCAD hiện hộp thoại lỗi
                ed.WriteMessage($"\n[CCL] Error: {ex.Message}");
            }
        }

        /// <summary>
        /// Đọc FlangeDiameter.csv. Thiếu file / lỗi đọc: báo lỗi, trả về false (kết thúc lệnh).
        /// Bản Debug: in toàn bộ dữ liệu đã đọc.
        /// </summary>
        private static bool LoadFlangeDiameterTable(Editor ed)
        {
            if (!FlangeDiameterTable.Load(out List<string> warnings, out string? error))
            {
                ed.WriteMessage($"\nError: {error}");
                return false;
            }

            foreach (string w in warnings)
                ed.WriteMessage($"\nWarning: {FlangeDiameterTable.FileName} - {w}");

#if DEBUG
            ed.WriteMessage($"\n[DEBUG] {FlangeDiameterTable.FileName}: {FlangeDiameterTable.Rows.Count} row(s) loaded from {FlangeDiameterTable.FilePath}");
            foreach (var row in FlangeDiameterTable.Rows)
                ed.WriteMessage("\n[DEBUG]   " + row);
#endif
            return true;
        }

        /// <summary>
        /// Nhận model sau mỗi lần chọn và tạo cylinder tương ứng.
        /// </summary>
        private static void OnAssetRead(Document doc, PipeInlineAssetInfo info)
        {
            Editor ed = doc.Editor;
            ed.WriteMessage("\n" + info);

            ObjectId cylId = CylinderBuilder.Create(doc, info, out CylinderDimensions dims, out string? error);
            if (cylId.IsNull)
            {
                ed.WriteMessage($"\nCylinder not created: {error}");
                return;
            }

            string flangeD = dims.FlangeDiameter.HasValue
                ? FormattableString.Invariant($", Flange D = {dims.FlangeDiameter.Value:0.###}")
                : string.Empty;
            ed.WriteMessage(FormattableString.Invariant($"\nCylinder created: L = {dims.Length:0.###}, R = {dims.Radius:0.###}") + flangeD);
        }
    }
}
