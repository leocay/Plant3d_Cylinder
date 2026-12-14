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

        public Type PipeInlineAssetType { get; }
        private readonly MethodInfo _getManager;
        private readonly MethodInfo _getAllProperties;
        private readonly MethodInfo? _getObjectClassname;
        private readonly PropertyInfo _position;
        private readonly PropertyInfo _centerOfGravity;
        private readonly MethodInfo _getPorts;
        private readonly Type _portTypeEnum;

        private Plant3dApi(Type pipeInlineAssetType, Type dlmType)
        {
            PipeInlineAssetType = pipeInlineAssetType;

            _getManager = dlmType.GetMethod("GetManager", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(Database) }, null)
                ?? throw new MissingMethodException(DataLinksManagerTypeName, "GetManager(Database)");
            _getAllProperties = dlmType.GetMethod("GetAllProperties", new[] { typeof(ObjectId), typeof(bool) })
                ?? throw new MissingMethodException(DataLinksManagerTypeName, "GetAllProperties(ObjectId, bool)");
            _getObjectClassname = dlmType.GetMethod("GetObjectClassname", new[] { typeof(ObjectId) });

            _position = pipeInlineAssetType.GetProperty("Position", typeof(Point3d))
                ?? throw new MissingMemberException(PipeInlineAssetTypeName, "Position");
            _centerOfGravity = pipeInlineAssetType.GetProperty("CenterOfGravity", typeof(Point3d))
                ?? throw new MissingMemberException(PipeInlineAssetTypeName, "CenterOfGravity");

            // Part.GetPorts(PortType type)
            _getPorts = pipeInlineAssetType.GetMethods()
                .FirstOrDefault(m => m.Name == "GetPorts" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType.IsEnum)
                ?? throw new MissingMethodException(PipeInlineAssetTypeName, "GetPorts(PortType)");
            _portTypeEnum = _getPorts.GetParameters()[0].ParameterType;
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

                if (assetType == null || dlmType == null)
                {
                    error = "AutoCAD Plant 3D libraries not found. Please run this command in AutoCAD Plant 3D.";
                    return null;
                }

                _instance = new Plant3dApi(assetType, dlmType);
                return _instance;
            }
            catch (System.Exception ex)
            {
                error = "Unable to access the AutoCAD Plant 3D API: " + ex.Message;
                return null;
            }
        }

        /// <summary>Trả về đối tượng DataLinksManager của bản vẽ, hoặc null nếu bản vẽ không thuộc project Plant 3D.</summary>
        public object? GetDataLinksManager(Database db)
            => _getManager.Invoke(null, new object[] { db });

        /// <summary>Toàn bộ thuộc tính Data Manager của đối tượng (tên → giá trị dạng chuỗi).</summary>
        public IEnumerable<KeyValuePair<string, string>> GetAllProperties(object dlm, ObjectId id)
        {
            object? result = _getAllProperties.Invoke(dlm, new object[] { id, true });
            return result as IEnumerable<KeyValuePair<string, string>> ?? Enumerable.Empty<KeyValuePair<string, string>>();
        }

        public string GetObjectClassname(object dlm, ObjectId id)
        {
            if (_getObjectClassname == null)
                return string.Empty;
            return _getObjectClassname.Invoke(dlm, new object[] { id }) as string ?? string.Empty;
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

                result.Add(info);
            }

            return result;
        }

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
