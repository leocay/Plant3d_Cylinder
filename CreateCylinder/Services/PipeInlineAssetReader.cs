using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.ProcessPower.DataLinks;
using Autodesk.ProcessPower.PnP3dObjects;
using CreateCylinder.Models;

namespace CreateCylinder.Services
{
    /// <summary>Kết quả của một lần chọn và đọc Pipe Inline Asset.</summary>
    public enum ReadStatus
    {
        /// <summary>Đọc thành công, model đã có dữ liệu.</summary>
        Ok,
        /// <summary>Người dùng bấm Esc hoặc không chọn gì.</summary>
        Cancelled,
        /// <summary>Đối tượng không có thuộc tính Length (không phải flange/valve).</summary>
        NotFlangeOrValve,
        /// <summary>Lỗi khác (không có Data Manager, lỗi đọc dữ liệu...).</summary>
        Error,
    }

    /// <summary>
    /// Cho người dùng chọn một Pipe Inline Asset và đọc các thuộc tính vào <see cref="PipeInlineAssetInfo"/>.
    /// </summary>
    public static class PipeInlineAssetReader
    {
        public const string PropMatchingPipeOd = "MatchingPipeOd";
        public const string PropLength = "Length";
        public const string PropInsulationThickness = "InsulationThickness";
        public const string PropFlangeThickness = "FlangeThickness";

        /// <summary>
        /// Cho người dùng chọn 1 Pipe Inline Asset rồi đọc thuộc tính vào model.
        /// </summary>
        public static ReadStatus SelectAndRead(Document doc, out PipeInlineAssetInfo? info)
        {
            info = null;
            Editor ed = doc.Editor;

            var peo = new PromptEntityOptions("\nChọn Pipe Inline Asset (flange, valve...): ");
            peo.SetRejectMessage("\nĐối tượng không phải Pipe Inline Asset, hãy chọn lại.");
            peo.AddAllowedClass(typeof(PipeInlineAsset), false);

            PromptEntityResult per = ed.GetEntity(peo);
            if (per.Status != PromptStatus.OK)
                return ReadStatus.Cancelled;

            return Read(doc, per.ObjectId, out info);
        }

        /// <summary>
        /// Đọc thuộc tính của Pipe Inline Asset có ObjectId cho trước vào model.
        /// </summary>
        public static ReadStatus Read(Document doc, ObjectId id, out PipeInlineAssetInfo? info)
        {
            info = null;
            Editor ed = doc.Editor;

            DataLinksManager? dlm = DataLinksManager.GetManager(doc.Database);
            if (dlm == null)
            {
                ed.WriteMessage("\nBản vẽ hiện tại không thuộc project Plant 3D (không có Data Manager).");
                return ReadStatus.Error;
            }

            using (Transaction tr = doc.Database.TransactionManager.StartOpenCloseTransaction())
            {
                if (tr.GetObject(id, OpenMode.ForRead) is not PipeInlineAsset asset)
                {
                    ed.WriteMessage("\nĐối tượng đã chọn không phải Pipe Inline Asset.");
                    return ReadStatus.Error;
                }

                // Mọi thuộc tính chỉ lấy từ Data Manager (part custom có thể không có trong spec)
                Dictionary<string, string> props = GetDataManagerProperties(dlm, asset);

                // 3.2. Không có thuộc tính Length => không phải flange / valve
                if (!props.TryGetValue(PropLength, out string? lengthText))
                {
                    ed.WriteMessage("\nĐối tượng đã chọn không phải là flange hoặc valve (không có thuộc tính Length).");
                    return ReadStatus.NotFlangeOrValve;
                }

                info = new PipeInlineAssetInfo
                {
                    ObjectId = id,
                    Handle = asset.Handle.ToString(),
                    ClassName = SafeGetClassName(dlm, id),
                    MatchingPipeOd = ToDouble(GetOrEmpty(props, PropMatchingPipeOd)),
                    Length = ToDouble(lengthText),
                    InsulationThickness = ToDouble(GetOrEmpty(props, PropInsulationThickness)),   // "" => 0
                    FlangeThickness = ToDouble(GetOrEmpty(props, PropFlangeThickness)),           // "" => 0
                    Position = asset.Position,
                    CenterOfGravity = asset.CenterOfGravity,
                };

                tr.Commit();
            }

            return ReadStatus.Ok;
        }

        /// <summary>
        /// Lấy toàn bộ thuộc tính của đối tượng trong Data Manager.
        /// Tên thuộc tính không phân biệt hoa/thường.
        /// </summary>
        private static Dictionary<string, string> GetDataManagerProperties(DataLinksManager dlm, Part part)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                foreach (KeyValuePair<string, string> kv in dlm.GetAllProperties(part.ObjectId, true))
                {
                    if (!string.IsNullOrEmpty(kv.Key) && !result.ContainsKey(kv.Key))
                        result[kv.Key] = kv.Value ?? string.Empty;
                }
            }
            catch (System.Exception)
            {
                // Đối tượng chưa liên kết Data Manager: trả về danh sách rỗng
            }

            return result;
        }

        private static string SafeGetClassName(DataLinksManager dlm, ObjectId id)
        {
            try { return dlm.GetObjectClassname(id) ?? string.Empty; }
            catch (System.Exception) { return string.Empty; }
        }

        private static string GetOrEmpty(Dictionary<string, string> props, string name)
            => props.TryGetValue(name, out string? v) ? v : string.Empty;

        private static readonly Regex NumberRegex =
            new Regex(@"[-+]?(\d+(\.\d*)?|\.\d+)([eE][-+]?\d+)?", RegexOptions.Compiled);

        /// <summary>
        /// Chuyển chuỗi thành số. Chuỗi rỗng / không phải số => 0.
        /// Chấp nhận chuỗi có kèm đơn vị, ví dụ "6.35 mm".
        /// </summary>
        public static double ToDouble(string? text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return 0.0;

            string s = text.Trim();
            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v))
                return v;

            Match m = NumberRegex.Match(s.Replace(',', '.'));
            if (m.Success && double.TryParse(m.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                return v;

            return 0.0;
        }
    }
}
