using System;
using System.Threading;
using System.Windows;

namespace BatteryWidget
{
    public static class Program
    {
        private static Mutex _mutex;
        private static MainWindow _mainWindow;

        [STAThread]
        public static void Main()
        {
            bool createdNew;
            _mutex = new Mutex(true, "Global\\BatteryWidget_SingleInstance_Mutex_v1", out createdNew);
            if (!createdNew)
            {
                return;
            }

            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
            {
                Exception ex = e.ExceptionObject as Exception;
                if (ex != null) SettingsStore.LogError("UnhandledException", ex);
            };

            Application app = new Application();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            app.DispatcherUnhandledException += delegate(object s, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
            {
                SettingsStore.LogError("DispatcherUnhandledException", e.Exception);
                e.Handled = true;
            };

            _mainWindow = new MainWindow();
            _mainWindow.Closed += delegate
            {
                app.Shutdown();
            };
            _mainWindow.Show();
            app.Run();

            GC.KeepAlive(_mutex);
        }
    }
}
