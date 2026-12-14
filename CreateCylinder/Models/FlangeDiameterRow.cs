using System;

namespace CreateCylinder.Models
{
    /// <summary>
    /// Một dòng trong FlangeDiameter.csv (cột A, B, C).
    /// </summary>
    public class FlangeDiameterRow
    {
        /// <summary>Cột A: cấp áp lực, ví dụ "10", "20", "150", "300". Dạng chuỗi để so khớp với PortInfo.PressureClass.</summary>
        public string PressureClass { get; set; } = string.Empty;

        /// <summary>Cột B: kích thước (Size).</summary>
        public double Size { get; set; }

        /// <summary>Cột C: đường kính D.</summary>
        public double D { get; set; }

        public override string ToString()
            => FormattableString.Invariant($"PressureClass = {PressureClass}, Size = {Size}, D = {D}");
    }
}
