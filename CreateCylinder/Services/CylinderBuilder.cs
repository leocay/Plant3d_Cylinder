using System;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Internal;
using CreateCylinder.Models;

namespace CreateCylinder.Services
{
    /// <summary>Kích thước và vị trí cylinder đã tính.</summary>
    public sealed class CylinderDimensions
    {
        public Point3d Center { get; set; }
        public Vector3d Axis { get; set; }
        public double Length { get; set; }
        public double Radius { get; set; }
        /// <summary>Đường kính mặt bích tra từ csv (cột D), null nếu không dùng tới.</summary>
        public double? FlangeDiameter { get; set; }
    }

    /// <summary>
    /// Tạo Solid3d hình trụ bao quanh một Pipe Inline Asset từ <see cref="PipeInlineAssetInfo"/>.
    /// </summary>
    public static class CylinderBuilder
    {
        public const string ClassValve = "Valve";
        public const string ClassFlange = "Flange";

        /// <summary>Phần cộng thêm vào bán kính của Valve.</summary>
        public const double ValveExtraRadius = 50.0;

        /// <summary>
        /// Tính vị trí, phương, chiều dài, bán kính cylinder.
        ///
        /// Valve:
        ///  - Vị trí = CenterOfGravity; phương = S1.Position -> S2.Position
        ///  - Chiều dài = Length + 2 * InsulationThickness
        ///  - S1.FlangeThickness = ""   : bán kính = S1.MatchingPipeOd / 2 + InsulationThickness + 50
        ///  - S1.FlangeThickness khác "": bán kính = D / 2 + InsulationThickness + 50
        ///
        /// Flange:
        ///  - Vị trí = CenterOfGravity; phương = S1.Position -> S2.Position
        ///  - Chiều dài = S1.FlangeThickness + 2 * InsulationThickness
        ///  - Bán kính = D / 2 + InsulationThickness
        ///
        /// D = cột D trong FlangeDiameter.csv, dòng có Size = Size của đối tượng và PressureClass = PressureClass của S1.
        /// </summary>
        public static bool TryCalculate(PipeInlineAssetInfo info, out CylinderDimensions dims, out string? error)
        {
            dims = new CylinderDimensions();
            error = null;

            bool isValve = string.Equals(info.ClassName, ClassValve, StringComparison.OrdinalIgnoreCase);
            bool isFlange = string.Equals(info.ClassName, ClassFlange, StringComparison.OrdinalIgnoreCase);
            if (!isValve && !isFlange)
            {
                error = $"ClassName = \"{info.ClassName}\" is not {ClassValve} or {ClassFlange}.";
                return false;
            }

            PortInfo? s1 = info.GetPort("S1");
            PortInfo? s2 = info.GetPort("S2");
            if (s1 == null || s2 == null)
            {
                error = "Port S1 or S2 not found.";
                return false;
            }

            // Vị trí + phương
            Vector3d axis = s2.Position - s1.Position;
            if (axis.IsZeroLength())
            {
                error = "S1 and S2 are at the same position, cylinder axis cannot be determined.";
                return false;
            }
            dims.Center = info.CenterOfGravity;
            dims.Axis = axis.GetNormal();

            double ins = info.InsulationThickness;

            if (isValve)
            {
                dims.Length = info.Length + 2.0 * ins;   // Length "" => 0

                if (!s1.FlangeThickness.HasValue)
                {
                    dims.Radius = s1.MatchingPipeOd / 2.0 + ins + ValveExtraRadius;
                }
                else
                {
                    if (!TryFindFlangeDiameter(info, s1, out double d, out error))
                        return false;
                    dims.FlangeDiameter = d;
                    dims.Radius = d / 2.0 + ins + ValveExtraRadius;
                }
            }
            else // Flange
            {
                dims.Length = (s1.FlangeThickness ?? 0.0) + 2.0 * ins;   // FlangeThickness "" => 0

                if (!TryFindFlangeDiameter(info, s1, out double d, out error))
                    return false;
                dims.FlangeDiameter = d;
                dims.Radius = d / 2.0 + ins;
            }

            if (dims.Length <= Tolerance.Global.EqualPoint)
            {
                error = $"Invalid cylinder length ({dims.Length}).";
                return false;
            }
            if (dims.Radius <= Tolerance.Global.EqualPoint)
            {
                error = $"Invalid cylinder radius ({dims.Radius}).";
                return false;
            }

            return true;
        }

        private static bool TryFindFlangeDiameter(PipeInlineAssetInfo info, PortInfo s1, out double d, out string? error)
        {
            error = null;
            if (FlangeDiameterTable.TryFindD(info.Size, s1.PressureClass, out d))
                return true;

            error = $"No row in {FlangeDiameterTable.FileName} matches Size = \"{info.Size}\" and PressureClass (S1) = \"{s1.PressureClass}\".";
            return false;
        }

        /// <summary>
        /// Tạo cylinder bằng lệnh CYLINDER của AutoCAD (giống người dùng vẽ tay), để sau khi tạo
        /// vẫn chỉnh được Base radius / Height... trong Properties palette và bằng grip.
        ///   _.CYLINDER  tâm đáy  bán kính  _Axis endpoint  điểm cuối trục
        /// Tâm đáy = Center - Axis * L/2, điểm cuối trục = Center + Axis * L/2.
        /// </summary>
        /// <returns>ObjectId của cylinder, hoặc ObjectId.Null nếu không tạo được (xem <paramref name="error"/>).</returns>
        public static ObjectId Create(Document doc, PipeInlineAssetInfo info, out CylinderDimensions dims, out string? error)
        {
            if (!TryCalculate(info, out dims, out error))
                return ObjectId.Null;

            Editor ed = doc.Editor;

            // Lệnh nhận tọa độ theo UCS hiện hành => đổi từ WCS sang UCS
            Matrix3d wcsToUcs = ed.CurrentUserCoordinateSystem.Inverse();
            Vector3d half = dims.Axis * (dims.Length / 2.0);
            Point3d baseCenter = (dims.Center - half).TransformBy(wcsToUcs);
            Point3d axisEnd = (dims.Center + half).TransformBy(wcsToUcs);

            ObjectId before = Utils.EntLast();

            // "_non" trước mỗi điểm: bỏ qua Object Snap để điểm không bị bắt dính sang đối tượng khác
            ed.Command("_.CYLINDER",
                "_non", baseCenter,
                dims.Radius,
                "_A", "_non", axisEnd);

            ObjectId after = Utils.EntLast();
            if (after.IsNull || after == before)
            {
                error = "CYLINDER command did not create an object.";
                return ObjectId.Null;
            }
            return after;
        }
    }
}
