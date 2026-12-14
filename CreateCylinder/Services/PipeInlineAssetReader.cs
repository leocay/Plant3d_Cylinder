using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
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
        /// <summary>Lỗi khác (không phải Plant 3D, không có Data Manager, lỗi đọc dữ liệu...).</summary>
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

            Plant3dApi? api = Plant3dApi.TryGet(out string? apiError);
            if (api == null)
            {
                ed.WriteMessage("\n" + apiError);
                return ReadStatus.Error;
            }

            var peo = new PromptEntityOptions("\nSelect a Pipe Inline Asset (flange, valve...): ");
            peo.SetRejectMessage("\nThe selected object is not a Pipe Inline Asset. Please try again.");
            peo.AddAllowedClass(api.PipeInlineAssetType, false);

            PromptEntityResult per = ed.GetEntity(peo);
            if (per.Status != PromptStatus.OK)
                return ReadStatus.Cancelled;

            return Read(doc, api, per.ObjectId, out info);
        }

        /// <summary>
        /// Đọc thuộc tính của Pipe Inline Asset có ObjectId cho trước vào model.
        /// </summary>
        private static ReadStatus Read(Document doc, Plant3dApi api, ObjectId id, out PipeInlineAssetInfo? info)
        {
            info = null;
            Editor ed = doc.Editor;

            object? dlm = api.GetDataLinksManager(doc.Database);
            if (dlm == null)
            {
                ed.WriteMessage("\nThe current drawing is not part of a Plant 3D project (Data Manager not available).");
                return ReadStatus.Error;
            }

            using (Transaction tr = doc.Database.TransactionManager.StartOpenCloseTransaction())
            {
                DBObject obj = tr.GetObject(id, OpenMode.ForRead);
                if (!api.IsPipeInlineAsset(obj))
                {
                    ed.WriteMessage("\nThe selected object is not a Pipe Inline Asset.");
                    return ReadStatus.Error;
                }

                // Mọi thuộc tính chỉ lấy từ Data Manager (part custom có thể không có trong spec)
                Dictionary<string, string> props = GetDataManagerProperties(api, dlm, id);

                // 3.2. Không có thuộc tính Length => không phải flange / valve
                if (!props.ContainsKey(PropLength))
                {
                    ed.WriteMessage("\nThe selected object is not a flange or valve (no Length property).");
                    return ReadStatus.NotFlangeOrValve;
                }

                info = new PipeInlineAssetInfo
                {
                    ObjectId = id,
                    Handle = obj.Handle.ToString(),
                    ClassName = SafeGetClassName(api, dlm, id),
                    MatchingPipeOd = ReadNumber(ed, props, PropMatchingPipeOd),
                    Length = ReadNumber(ed, props, PropLength),
                    InsulationThickness = ReadNumber(ed, props, PropInsulationThickness),   // "" => 0
                    FlangeThickness = ReadNumber(ed, props, PropFlangeThickness),           // "" => 0
                    Position = api.GetPosition(obj),
                    CenterOfGravity = api.GetCenterOfGravity(obj),
                    Ports = api.GetPorts(obj),
                };

                tr.Commit();
            }

            return ReadStatus.Ok;
        }

        /// <summary>
        /// Lấy toàn bộ thuộc tính của đối tượng trong Data Manager.
        /// Tên thuộc tính không phân biệt hoa/thường.
        /// </summary>
        private static Dictionary<string, string> GetDataManagerProperties(Plant3dApi api, object dlm, ObjectId id)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                foreach (KeyValuePair<string, string> kv in api.GetAllProperties(dlm, id))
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

        private static string SafeGetClassName(Plant3dApi api, object dlm, ObjectId id)
        {
            try { return api.GetObjectClassname(dlm, id); }
            catch (System.Exception) { return string.Empty; }
        }

        /// <summary>
        /// Đọc một thuộc tính số. Thiếu hoặc rỗng => 0.
        /// Nếu giá trị có chữ (ví dụ đơn vị) hoặc không đọc được thì in cảnh báo để người dùng kiểm tra.
        /// </summary>
        private static double ReadNumber(Editor ed, Dictionary<string, string> props, string name)
        {
            string text = props.TryGetValue(name, out string? v) ? v : string.Empty;
            double value = ToDouble(text, out bool exact);
            if (!exact)
                ed.WriteMessage($"\n  Warning: {name} = \"{text}\" is not a plain number, interpreted as {value.ToString(CultureInfo.InvariantCulture)}.");
            return value;
        }

        private static readonly Regex NumberRegex =
            new Regex(@"[-+]?(\d+(\.\d*)?|\.\d+)([eE][-+]?\d+)?", RegexOptions.Compiled);

        /// <summary>
        /// Chuyển chuỗi thành số. Chuỗi rỗng / không phải số => 0.
        /// Chấp nhận chuỗi có kèm đơn vị, ví dụ "6.35 mm".
        /// </summary>
        /// <param name="exact">true nếu chuỗi rỗng hoặc là số thuần (không cần đoán).</param>
        public static double ToDouble(string? text, out bool exact)
        {
            exact = true;
            if (string.IsNullOrWhiteSpace(text))
                return 0.0;

            string s = text.Trim();
            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v))
                return v;

            exact = false;

            // Dấu phẩy thập phân ("6,35") chỉ được đổi khi chuỗi không có dấu chấm,
            // để không làm hỏng số có dấu phân cách hàng nghìn ("1,234.5").
            if (s.Contains(',') && !s.Contains('.'))
                s = s.Replace(',', '.');
            else
                s = s.Replace(",", string.Empty);

            Match m = NumberRegex.Match(s);
            if (m.Success && double.TryParse(m.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                return v;

            return 0.0;
        }
    }
}
