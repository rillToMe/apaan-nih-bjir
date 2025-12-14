using System;
using System.Windows;

namespace MinecraftLANHelper
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // Catch unhandled exceptions
            AppDomain.CurrentDomain.UnhandledException += (s, args) =>
            {
                var ex = args.ExceptionObject as Exception;
                MessageBox.Show($"Fatal error:\n{ex?.Message}\n\n{ex?.StackTrace}",
                    "Startup Error", MessageBoxButton.OK, MessageBoxImage.Error);
            };
        }
    }
}