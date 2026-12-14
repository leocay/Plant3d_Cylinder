using System;
using Autodesk.AutoCAD.Geometry;

namespace CreateCylinder.Models
{
    /// <summary>
    /// Thông tin một đầu nối (port) của part Plant 3D, ví dụ S1, S2 của valve/flange.
    /// Tọa độ theo WCS, chiều dài theo đơn vị bản vẽ.
    /// </summary>
    public class PortInfo
    {
        /// <summary>Tên port, ví dụ "S1", "S2".</summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>Vị trí tâm đầu nối.</summary>
        public Point3d Position { get; set; }

        /// <summary>Hướng của port (vector đơn vị, hướng ra ngoài part).</summary>
        public Vector3d Direction { get; set; }

        /// <summary>Kiểu đầu nối, ví dụ "FL" (bích), "BW" (hàn đối đầu), "SW", "THD"...</summary>
        public string EndType { get; set; } = string.Empty;

        /// <summary>Đường kính danh nghĩa (giá trị số).</summary>
        public double NominalDiameter { get; set; }

        /// <summary>Đơn vị của đường kính danh nghĩa, ví dụ "mm" hoặc "in".</summary>
        public string NominalDiameterUnit { get; set; } = string.Empty;

        /// <summary>Chiều dài ăn khớp (engagement length) của đầu nối.</summary>
        public double EngagementLength { get; set; }

        /// <summary>Đường kính ngoài ống ghép nối tại đầu này (MatchingPipeOd). Không có => 0.</summary>
        public double MatchingPipeOd { get; set; }

        /// <summary>Cấp áp lực tại đầu này, ví dụ "150", "300", "PN16". Không có => "".</summary>
        public string PressureClass { get; set; } = string.Empty;

        /// <summary>Chiều dày mặt bích tại đầu này (FlangeThickness). null = giá trị "" / không có.</summary>
        public double? FlangeThickness { get; set; }

        public override string ToString()
            => FormattableString.Invariant(
                $"{Name}: Pos = ({Position.X:0.###}, {Position.Y:0.###}, {Position.Z:0.###}), Dir = ({Direction.X:0.###}, {Direction.Y:0.###}, {Direction.Z:0.###}), EndType = {EndType}, ND = {NominalDiameter} {NominalDiameterUnit}, Engagement = {EngagementLength:0.###}, MatchingPipeOd = {MatchingPipeOd}, PressureClass = {PressureClass}, FlangeThickness = {(FlangeThickness.HasValue ? FlangeThickness.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) : "\"\"")}");
    }
}
