using System;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Orange Monitor")]
[assembly: AssemblyProduct("Orange Monitor")]
[assembly: AssemblyCompany("Orange Yazılım")]
[assembly: AssemblyVersion("1.4.0.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.7.2")]

namespace OrangeMonitor
{
    static class Program
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);

        [STAThread]
        static void Main()
        {
            bool ilk;
            using (new Mutex(true, "OrangeMonitor-tek", out ilk))
            {
                if (!ilk) { try { PostMessage(new IntPtr(0xffff), Pencere.GosterMesajiAl(), IntPtr.Zero, IntPtr.Zero); } catch (Exception) { } return; }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new Pencere(new LhmKaynak()));
            }
        }
    }
}
