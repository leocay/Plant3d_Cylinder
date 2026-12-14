using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using CreateCylinder.Models;

namespace CreateCylinder.Services
{
    /// <summary>
    /// Tạo Solid3d hình trụ bao quanh một Pipe Inline Asset từ <see cref="PipeInlineAssetInfo"/>.
    /// </summary>
    public static class CylinderBuilder
    {
        /// <summary>Chiều dài cylinder = Length + 2 * InsulationThickness.</summary>
        public static double GetLength(PipeInlineAssetInfo info)
            => info.Length + 2.0 * info.InsulationThickness;

        /// <summary>
        /// Bán kính cylinder:
        ///  - FlangeThickness != 0: FlangeThickness + InsulationThickness
        ///  - FlangeThickness == 0: MatchingPipeOd / 2 + InsulationThickness
        /// </summary>
        public static double GetRadius(PipeInlineAssetInfo info)
        {
            bool hasFlange = !info.FlangeThickness.Equals(0.0);
            return hasFlange
                ? info.FlangeThickness + info.InsulationThickness
                : info.MatchingPipeOd / 2.0 + info.InsulationThickness;
        }

        /// <summary>
        /// Tạo cylinder vào không gian hiện tại (Model/Paper) của bản vẽ.
        ///  - Tâm cylinder = CenterOfGravity
        ///  - Trục cylinder = hướng từ Position đến CenterOfGravity
        /// </summary>
        /// <returns>ObjectId của cylinder, hoặc ObjectId.Null nếu không tạo được (xem <paramref name="error"/>).</returns>
        public static ObjectId Create(Database db, PipeInlineAssetInfo info, out string? error)
        {
            error = null;

            if (info.Length <= Tolerance.Global.EqualPoint)
            {
                error = $"Object Length = {info.Length}, cylinder was not created.";
                return ObjectId.Null;
            }

            double length = GetLength(info);
            double radius = GetRadius(info);

            if (length <= Tolerance.Global.EqualPoint)
            {
                error = $"Invalid cylinder length ({length}).";
                return ObjectId.Null;
            }
            if (radius <= Tolerance.Global.EqualPoint)
            {
                error = $"Invalid cylinder radius ({radius}).";
                return ObjectId.Null;
            }

            Vector3d axis = info.CenterOfGravity - info.Position;
            if (axis.IsZeroLength())
            {
                error = "Position coincides with Center of Gravity, cylinder axis cannot be determined.";
                return ObjectId.Null;
            }

            // Hệ trục đích: Z dọc theo trục cylinder, gốc tại COG
            Vector3d zAxis = axis.GetNormal();
            Vector3d xAxis = zAxis.GetPerpendicularVector().GetNormal();
            Vector3d yAxis = zAxis.CrossProduct(xAxis).GetNormal();

            Matrix3d toTarget = Matrix3d.AlignCoordinateSystem(
                Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis,
                info.CenterOfGravity, xAxis, yAxis, zAxis);

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                var space = (BlockTableRecord)tr.GetObject(db.CurrentSpaceId, OpenMode.ForWrite);

                var cylinder = new Solid3d();
                cylinder.SetDatabaseDefaults(db);
                // CreateFrustum tạo khối có tâm tại gốc tọa độ, trục dọc theo Z
                cylinder.CreateFrustum(length, radius, radius, radius);
                cylinder.TransformBy(toTarget);

                ObjectId id = space.AppendEntity(cylinder);
                tr.AddNewlyCreatedDBObject(cylinder, true);
                tr.Commit();
                return id;
            }
        }
    }
}
