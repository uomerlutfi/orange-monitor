using System;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Orange Monitor")]
[assembly: AssemblyProduct("Orange Monitor")]
[assembly: AssemblyCompany("Orange Yazılım")]
[assembly: AssemblyVersion("1.5.4.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.7.2")]

namespace OrangeMonitor
{
    static class Program
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);

        [STAThread]
        static void Main(string[] arg)
        {
            bool ilk;
            using (new Mutex(true, "OrangeMonitor-tek", out ilk))
            {
                if (!ilk) { try { PostMessage(new IntPtr(0xffff), Pencere.GosterMesajiAl(), IntPtr.Zero, IntPtr.Zero); } catch (Exception) { } return; }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += (s, e) => Gunluk.Yaz("Beklenmeyen hata", e.Exception);
                AppDomain.CurrentDomain.UnhandledException += (s, e) => Gunluk.Yaz("Program kapandı", e.ExceptionObject as Exception);
                // işlemci doluyken oyun her zaman öne geçsin
                try { System.Diagnostics.Process.GetCurrentProcess().PriorityClass = System.Diagnostics.ProcessPriorityClass.BelowNormal; } catch (Exception) { }
                Application.Run(new Pencere(new LhmKaynak(), Array.IndexOf(arg, "/arka") >= 0));
            }
        }
    }
}
