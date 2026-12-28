using System;
using System.Globalization;
using System.Windows.Forms;

namespace PLAShinyWarper
{
    internal static class Program
    {
        /// <summary>
        /// The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main()
        {
            CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
            ApplicationConfiguration.Initialize();
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (_, e) =>
            {
                MessageBox.Show(
                    $"An unexpected UI error occurred:\n\n{e.Exception.Message}\n\n{e.Exception.StackTrace}",
                    "PLAShinyWarper Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            };
            Application.Run(new PLAWarpWindow());
        }
    }
}
