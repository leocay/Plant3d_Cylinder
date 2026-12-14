using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using CreateCylinder.Models;

namespace CreateCylinder.Services
{
    /// <summary>
    /// Gọi API Plant 3D qua reflection, không tham chiếu trực tiếp PnP*.dll lúc build.
    /// Nhờ vậy cùng một DLL chạy được trên Plant 3D 2026 bản .NET 8 và bản .NET 10,
    /// và trên AutoCAD thường thì báo lỗi rõ ràng thay vì crash.
    /// </summary>
    internal sealed class Plant3dApi
    {
        private const string PipeInlineAssetTypeName = "Autodesk.ProcessPower.PnP3dObjects.PipeInlineAsset";
        private const string DataLinksManagerTypeName = "Autodesk.ProcessPower.DataLinks.DataLinksManager";
        private const string PlantApplicationTypeName = "Autodesk.ProcessPower.PlantInstance.PlantApplication";

        public Type PipeInlineAssetType { get; }
        private readonly PropertyInfo _currentProject;
        private readonly MethodInfo _findAcPpRowId;
        private readonly MethodInfo _getAllProperties;
        private readonly MethodInfo? _getObjectClassname;
        private readonly PropertyInfo _position;
        private readonly PropertyInfo _centerOfGravity;
        private readonly MethodInfo _getPorts;
        private readonly Type _portTypeEnum;
        private readonly MethodInfo? _portProperties;

        private Plant3dApi(Type pipeInlineAssetType, Type dlmType, Type plantApplicationType)
        {
            PipeInlineAssetType = pipeInlineAssetType;

            // Cách lấy thuộc tính giống PropertiesService.GetPipingProperties (đã chạy đúng, có "Size"):
            //   PlantApplication.CurrentProject.ProjectParts["Piping"].DataLinksManager
            //   rowId = dlm.FindAcPpRowId(objectId); dlm.GetAllProperties(rowId, true)
            _currentProject = plantApplicationType.GetProperty("CurrentProject", BindingFlags.Public | BindingFlags.Static)
                ?? throw new MissingMemberException(PlantApplicationTypeName, "CurrentProject");
            _findAcPpRowId = dlmType.GetMethod("FindAcPpRowId", new[] { typeof(ObjectId) })
                ?? throw new MissingMethodException(DataLinksManagerTypeName, "FindAcPpRowId(ObjectId)");
            _getAllProperties = dlmType.GetMethod("GetAllProperties", new[] { typeof(int), typeof(bool) })
                ?? throw new MissingMethodException(DataLinksManagerTypeName, "GetAllProperties(int, bool)");
            _getObjectClassname = dlmType.GetMethod("GetObjectClassname", new[] { typeof(int) });

            _position = pipeInlineAssetType.GetProperty("Position", typeof(Point3d))
                ?? throw new MissingMemberException(PipeInlineAssetTypeName, "Position");
            _centerOfGravity = pipeInlineAssetType.GetProperty("CenterOfGravity", typeof(Point3d))
                ?? throw new MissingMemberException(PipeInlineAssetTypeName, "CenterOfGravity");

            // Part.GetPorts(PortType type)
            _getPorts = pipeInlineAssetType.GetMethods()
                .FirstOrDefault(m => m.Name == "GetPorts" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType.IsEnum)
                ?? throw new MissingMethodException(PipeInlineAssetTypeName, "GetPorts(PortType)");
            _portTypeEnum = _getPorts.GetParameters()[0].ParameterType;

            // Part.PortProperties(string portName) -> SpecPort (thuộc tính riêng của từng đầu)
            _portProperties = pipeInlineAssetType.GetMethod("PortProperties", new[] { typeof(string) });
        }

        private static Plant3dApi? _instance;

        /// <summary>
        /// Lấy API Plant 3D. Trả về null (kèm lý do) nếu không chạy trong Plant 3D.
        /// </summary>
        public static Plant3dApi? TryGet(out string? error)
        {
            error = null;
            if (_instance != null)
                return _instance;

            try
            {
                Type? assetType = FindType("PnP3dObjectsMgd", PipeInlineAssetTypeName, "PLNT3D");
                Type? dlmType = FindType("PnPDataLinks", DataLinksManagerTypeName, null);
                Type? plantAppType = FindType("PnPProjectManagerMgd", PlantApplicationTypeName, "PLNT3D");

                if (assetType == null || dlmType == null || plantAppType == null)
                {
                    error = "AutoCAD Plant 3D libraries not found. Please run this command in AutoCAD Plant 3D.";
                    return null;
                }

                _instance = new Plant3dApi(assetType, dlmType, plantAppType);
                return _instance;
            }
            catch (System.Exception ex)
            {
                error = "Unable to access the AutoCAD Plant 3D API: " + ex.Message;
                return null;
            }
        }

        /// <summary>
        /// DataLinksManager của phần Piping trong project hiện tại
        /// (PlantApplication.CurrentProject.ProjectParts["Piping"].DataLinksManager). null nếu chưa mở project.
        /// </summary>
        public object? GetPipingDataLinksManager()
        {
            object? project = _currentProject.GetValue(null);
            if (project == null)
                return null;

            object? parts = project.GetType().GetProperty("ProjectParts")?.GetValue(project);
            if (parts == null)
                return null;

            PropertyInfo? indexer = parts.GetType().GetProperty("Item", new[] { typeof(string) });
            object? piping = indexer?.GetValue(parts, new object[] { "Piping" });
            return piping?.GetType().GetProperty("DataLinksManager")?.GetValue(piping);
        }

        /// <summary>Row id của đối tượng trong Data Manager.</summary>
        public int FindRowId(object dlm, ObjectId id)
            => (int)_findAcPpRowId.Invoke(dlm, new object[] { id })!;

        /// <summary>Toàn bộ thuộc tính Data Manager của đối tượng (tên → giá trị dạng chuỗi).</summary>
        public IEnumerable<KeyValuePair<string, string>> GetAllProperties(object dlm, int rowId)
        {
            object? result = _getAllProperties.Invoke(dlm, new object[] { rowId, true });
            return result as IEnumerable<KeyValuePair<string, string>> ?? Enumerable.Empty<KeyValuePair<string, string>>();
        }

        public string GetObjectClassname(object dlm, int rowId)
        {
            if (_getObjectClassname == null)
                return string.Empty;
            return _getObjectClassname.Invoke(dlm, new object[] { rowId }) as string ?? string.Empty;
        }

        public bool IsPipeInlineAsset(DBObject obj) => PipeInlineAssetType.IsInstanceOfType(obj);

        public Point3d GetPosition(DBObject asset) => (Point3d)_position.GetValue(asset)!;

        public Point3d GetCenterOfGravity(DBObject asset) => (Point3d)_centerOfGravity.GetValue(asset)!;

        /// <summary>
        /// Đọc các port của part. Ưu tiên port Static (đầu nối thật: S1, S2...);
        /// nếu không có thì lấy cả Static + Dynamic. Không lấy port Symbolic.
        /// </summary>
        public List<PortInfo> GetPorts(DBObject part)
        {
            List<PortInfo> ports = ReadPorts(part, "Static");
            if (ports.Count == 0)
                ports = ReadPorts(part, "Both");
            return ports;
        }

        private List<PortInfo> ReadPorts(DBObject part, string portTypeName)
        {
            var result = new List<PortInfo>();
            object portType = Enum.Parse(_portTypeEnum, portTypeName);

            if (_getPorts.Invoke(part, new[] { portType }) is not System.Collections.IEnumerable collection)
                return result;

            foreach (object? port in collection)
            {
                if (port == null || GetValue<bool>(port, "IsNull"))
                    continue;

                var info = new PortInfo
                {
                    Name = GetValue<string>(port, "Name") ?? string.Empty,
                    Position = GetValue<Point3d>(port, "Position"),
                    Direction = GetValue<Vector3d>(port, "Direction"),
                    EndType = GetValue<string>(port, "EndType") ?? string.Empty,
                    EngagementLength = GetValue<double>(port, "EngagementLength"),
                };

                // NominalDiameter là struct (Value, Units)
                object? nd = GetValue<object>(port, "NominalDiameter");
                if (nd != null && !GetValue<bool>(nd, "IsNull"))
                {
                    info.NominalDiameter = GetValue<double>(nd, "Value");
                    info.NominalDiameterUnit = GetValue<string>(nd, "Units") ?? string.Empty;
                }

                ReadPortProperties(part, info);
                result.Add(info);
            }

            return result;
        }

        public const string PortPropMatchingPipeOd = "MatchingPipeOd";
        public const string PortPropPressureClass = "PressureClass";
        public const string PortPropFlangeThickness = "FlangeThickness";

        /// <summary>
        /// Đọc MatchingPipeOd, PressureClass, FlangeThickness của một port từ SpecPort (Part.PortProperties).
        /// Không có thuộc tính => 0 / "".
        /// </summary>
        private void ReadPortProperties(DBObject part, PortInfo info)
        {
            if (_portProperties == null || string.IsNullOrEmpty(info.Name))
                return;

            object? specPort;
            try { specPort = _portProperties.Invoke(part, new object[] { info.Name }); }
            catch (System.Exception) { return; }
            if (specPort == null)
                return;

            Dictionary<string, object?> props = GetSpecPortProperties(specPort);

            info.MatchingPipeOd = ToDouble(Find(props, PortPropMatchingPipeOd));
            info.PressureClass = Convert.ToString(Find(props, PortPropPressureClass), System.Globalization.CultureInfo.InvariantCulture)?.Trim() ?? string.Empty;
            object? flangeThickness = Find(props, PortPropFlangeThickness);
            info.FlangeThickness = flangeThickness == null || (flangeThickness is string s && string.IsNullOrWhiteSpace(s))
                ? null
                : ToDouble(flangeThickness);
        }

        /// <summary>Lấy toàn bộ thuộc tính của SpecPort: tên (bỏ dấu cách, '_', không phân biệt hoa/thường) → giá trị.</summary>
        private static Dictionary<string, object?> GetSpecPortProperties(object specPort)
        {
            var result = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            try
            {
                MethodInfo? propValue = specPort.GetType().GetMethod("PropValue", new[] { typeof(string) });
                if (propValue == null || GetValue<System.Collections.IEnumerable>(specPort, "PropNames") is not { } names)
                    return result;

                foreach (object? n in names)
                {
                    if (n is not string name || string.IsNullOrEmpty(name))
                        continue;
                    string key = NormalizeName(name);
                    if (result.ContainsKey(key))
                        continue;
                    try { result[key] = propValue.Invoke(specPort, new object[] { name }); }
                    catch (System.Exception) { /* bỏ qua thuộc tính không đọc được */ }
                }
            }
            catch (System.Exception)
            {
                // Không đọc được SpecPort: trả về danh sách rỗng
            }
            return result;
        }

        private static object? Find(Dictionary<string, object?> props, string name)
            => props.TryGetValue(NormalizeName(name), out object? v) ? v : null;

        private static string NormalizeName(string name)
            => name.Replace(" ", string.Empty).Replace("_", string.Empty);

        private static double ToDouble(object? value) => value switch
        {
            null => 0.0,
            double d => d,
            float f => f,
            int i => i,
            long l => l,
            decimal m => (double)m,
            _ => PipeInlineAssetReader.ToDouble(Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture), out _),
        };

        /// <summary>Đọc property theo tên qua reflection; lỗi hoặc không có => default.</summary>
        private static T? GetValue<T>(object target, string propertyName)
        {
            try
            {
                object? value = target.GetType().GetProperty(propertyName)?.GetValue(target);
                return value is T t ? t : default;
            }
            catch (System.Exception)
            {
                return default;
            }
        }

        /// <summary>
        /// Tìm kiểu trong assembly đã nạp; nếu chưa nạp thì nạp từ thư mục cài AutoCAD (hoặc thư mục con).
        /// </summary>
        private static Type? FindType(string assemblyName, string typeName, string? subFolder)
        {
            Assembly? asm = AppDomain.CurrentDomain.GetAssemblies()
                .FirstOrDefault(a => string.Equals(a.GetName().Name, assemblyName, StringComparison.OrdinalIgnoreCase));

            if (asm == null)
            {
                string acadDir = Path.GetDirectoryName(typeof(Database).Assembly.Location) ?? string.Empty;
                var candidates = new List<string> { Path.Combine(acadDir, assemblyName + ".dll") };
                if (subFolder != null)
                    candidates.Insert(0, Path.Combine(acadDir, subFolder, assemblyName + ".dll"));

                string? path = candidates.FirstOrDefault(File.Exists);
                if (path == null)
                    return null;
                asm = Assembly.LoadFrom(path);
            }

            return asm.GetType(typeName, throwOnError: false);
        }
    }
}
