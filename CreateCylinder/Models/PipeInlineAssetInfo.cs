using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;

namespace CreateCylinder.Models
{
    /// <summary>
    /// Lưu thuộc tính của một Pipe Inline Asset (flange, valve...) để dùng cho chức năng tạo cylinder.
    /// Đơn vị chiều dài theo đơn vị của project Plant 3D.
    /// </summary>
    public class PipeInlineAssetInfo
    {
        /// <summary>ObjectId của đối tượng trong bản vẽ.</summary>
        public ObjectId ObjectId { get; set; }

        /// <summary>Handle của đối tượng (dạng chuỗi hex).</summary>
        public string Handle { get; set; } = string.Empty;

        /// <summary>Tên lớp trong Data Manager, ví dụ: GateValve, WeldNeckFlange...</summary>
        public string ClassName { get; set; } = string.Empty;

        /// <summary>Đường kính ngoài của ống ghép nối (MatchingPipeOd).</summary>
        public double MatchingPipeOd { get; set; }

        /// <summary>Chiều dài (Length).</summary>
        public double Length { get; set; }

        /// <summary>Chiều dày bảo ôn (InsulationThickness). Giá trị rỗng được gán = 0.</summary>
        public double InsulationThickness { get; set; }

        /// <summary>Chiều dày mặt bích (FlangeThickness). Giá trị rỗng được gán = 0.</summary>
        public double FlangeThickness { get; set; }

        /// <summary>Vị trí (Position X, Position Y, Position Z).</summary>
        public Point3d Position { get; set; }

        /// <summary>Trọng tâm (COG X, COG Y, COG Z).</summary>
        public Point3d CenterOfGravity { get; set; }

        /// <summary>Các đầu nối của part (thường là S1, S2 với flange/valve 2 đầu).</summary>
        public List<PortInfo> Ports { get; set; } = new List<PortInfo>();

        /// <summary>Tìm port theo tên (không phân biệt hoa/thường), ví dụ GetPort("S1").</summary>
        public PortInfo? GetPort(string name)
            => Ports.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));

        public override string ToString()
        {
            // Dùng InvariantCulture để luôn hiển thị dấu chấm thập phân, không phụ thuộc cài đặt vùng của Windows
            return FormattableString.Invariant($"Class: {ClassName} | Handle: {Handle}\n  MatchingPipeOd      = {MatchingPipeOd}\n  Length              = {Length}\n  InsulationThickness = {InsulationThickness}\n  FlangeThickness     = {FlangeThickness}\n  Position            = ({Position.X:0.###}, {Position.Y:0.###}, {Position.Z:0.###})\n  COG                 = ({CenterOfGravity.X:0.###}, {CenterOfGravity.Y:0.###}, {CenterOfGravity.Z:0.###})\n  Ports ({Ports.Count})")
                + string.Concat(Ports.Select(p => "\n    " + p));
        }
    }
}
