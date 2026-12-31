using System;
using System.Threading.Tasks;
using System.Windows.Forms;
using ByteTools_Modding_Engine.Helpers;
using ByteTools_Modding_Engine.UI;

namespace ByteTools_Modding_Engine
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (_, e) => ExceptionHandler.LogError(e.Exception);
            AppDomain.CurrentDomain.UnhandledException += ExceptionHandler.UnhandledExceptionHandler;
            TaskScheduler.UnobservedTaskException += (_, e) =>
            {
                ExceptionHandler.LogError(e.Exception);
                e.SetObserved();
            };

            ApplicationConfiguration.Initialize();
            BTPalette.EnableDarkModeApp();
            Application.Run(new MainForm());
        }
    }
}
