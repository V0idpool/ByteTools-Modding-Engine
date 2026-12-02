using ByteTools_Modding_Engine.UI;

namespace ByteTools_Modding_Engine
{
    internal static class Program
    {
        /// <summary>
        ///  The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main()
        {
            // To customize application configuration such as set high DPI settings or default font,
            // see https://aka.ms/applicationconfiguration.
            ApplicationConfiguration.Initialize();
            BTPalette.EnableDarkModeApp();
            Application.Run(new MainForm());
        }
    }
}