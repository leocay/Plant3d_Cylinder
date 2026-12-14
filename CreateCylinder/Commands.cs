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
            ed.WriteMessage("\n[CreateCylinder] Plugin hoạt động bình thường.");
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

            // 5. Chọn chế độ Single / Multi
            var pko = new PromptKeywordOptions("\nChọn chế độ [Single/Multi] <Single>: ", $"{KwSingle} {KwMulti}")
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
                ed.WriteMessage($"\n[CCL] Lỗi: {ex.Message}");
            }
        }

        /// <summary>
        /// Nhận model sau mỗi lần chọn và tạo cylinder tương ứng.
        /// </summary>
        private static void OnAssetRead(Document doc, PipeInlineAssetInfo info)
        {
            Editor ed = doc.Editor;
            ed.WriteMessage("\n" + info);

            ObjectId cylId = CylinderBuilder.Create(doc.Database, info, out string? error);
            if (cylId.IsNull)
            {
                ed.WriteMessage($"\nKhông tạo được cylinder: {error}");
                return;
            }

            ed.WriteMessage(FormattableString.Invariant(
                $"\nĐã tạo cylinder: L = {CylinderBuilder.GetLength(info):0.###}, R = {CylinderBuilder.GetRadius(info):0.###}"));
        }
    }
}
