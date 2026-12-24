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
            Application.Run(new PLAWarpWindow());
        }
    }
}
