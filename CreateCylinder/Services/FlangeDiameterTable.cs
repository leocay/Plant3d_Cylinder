using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using CreateCylinder.Models;

namespace CreateCylinder.Services
{
    /// <summary>
    /// Đọc FlangeDiameter.csv (cùng thư mục với DLL) và giữ dữ liệu trong bộ nhớ để dùng khi tính toán.
    /// </summary>
    public static class FlangeDiameterTable
    {
        public const string FileName = "FlangeDiameter.csv";

        /// <summary>Dữ liệu đọc được ở lần nạp gần nhất (bộ nhớ tạm).</summary>
        public static IReadOnlyList<FlangeDiameterRow> Rows { get; private set; } = Array.Empty<FlangeDiameterRow>();

        /// <summary>Đường dẫn đầy đủ tới file csv: cùng thư mục với CreateCylinder.dll.</summary>
        public static string FilePath
            => Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? string.Empty, FileName);

        /// <summary>
        /// Đọc lại file csv vào <see cref="Rows"/>. Đọc cột A, B, C, bắt đầu từ dòng 2.
        /// </summary>
        /// <param name="warnings">Các dòng không đọc được (để in cảnh báo).</param>
        /// <returns>false nếu không có file hoặc không mở được file.</returns>
        public static bool Load(out List<string> warnings, out string? error)
        {
            warnings = new List<string>();
            error = null;
            var rows = new List<FlangeDiameterRow>();
            string path = FilePath;

            if (!File.Exists(path))
            {
                Rows = rows;
                error = $"File not found: {path}";
                return false;
            }

            try
            {
                // FileShare.ReadWrite: vẫn đọc được khi file đang mở trong Excel
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);

                int lineNo = 0;
                string? line;
                while ((line = reader.ReadLine()) != null)
                {
                    lineNo++;
                    if (lineNo == 1 || string.IsNullOrWhiteSpace(line))
                        continue; // dòng 1 là tiêu đề

                    string[] cells = line.Split(',');
                    if (cells.Length < 3
                        || string.IsNullOrWhiteSpace(cells[0])
                        || !TryParse(cells[1], out double size)
                        || !TryParse(cells[2], out double d))
                    {
                        warnings.Add($"Line {lineNo} skipped (invalid data): {line}");
                        continue;
                    }

                    rows.Add(new FlangeDiameterRow
                    {
                        PressureClass = cells[0].Trim(),
                        Size = size,
                        D = d,
                    });
                }
            }
            catch (System.Exception ex)
            {
                Rows = rows;
                error = $"Unable to read {path}: {ex.Message}";
                return false;
            }

            Rows = rows;
            return true;
        }

        /// <summary>
        /// Tìm D theo Size và PressureClass. Size so sánh theo giá trị số;
        /// PressureClass so sánh chuỗi (không phân biệt hoa/thường) hoặc theo giá trị số nếu cả hai là số.
        /// </summary>
        public static bool TryFindD(string size, string pressureClass, out double d)
        {
            d = 0.0;
            // Giá trị rỗng "" => 0
            double sizeValue = PipeInlineAssetReader.ToDouble(size, out _);
            if (string.IsNullOrWhiteSpace(pressureClass))
                pressureClass = "0";

            foreach (FlangeDiameterRow row in Rows)
            {
                if (Math.Abs(row.Size - sizeValue) < 1e-6 && SamePressureClass(row.PressureClass, pressureClass))
                {
                    d = row.D;
                    return true;
                }
            }
            return false;
        }

        private static bool SamePressureClass(string a, string b)
        {
            a = a.Trim();
            b = b.Trim();
            if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase))
                return true;
            return TryParse(a, out double x) && TryParse(b, out double y) && Math.Abs(x - y) < 1e-6;
        }

        private static bool TryParse(string text, out double value)
            => double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}
