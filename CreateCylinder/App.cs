using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Runtime;

[assembly: ExtensionApplication(typeof(CreateCylinder.App))]
[assembly: CommandClass(typeof(CreateCylinder.Commands))]

namespace CreateCylinder
{
    /// <summary>
    /// Điểm vào của plugin: AutoCAD gọi Initialize khi NETLOAD và Terminate khi thoát.
    /// </summary>
    public class App : IExtensionApplication
    {
        public void Initialize()
        {
            var ed = Application.DocumentManager.MdiActiveDocument?.Editor;
            ed?.WriteMessage("\n[CreateCylinder] Plugin loaded. Command: CCL");
        }

        public void Terminate()
        {
        }
    }
}
