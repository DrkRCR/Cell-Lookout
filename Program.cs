using System;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace BatteryWidget
{
    public static class Program
    {
        private const string MutexName = "Local\\BatteryWidget_SingleInstance_Mutex_v1";
        private const string ShowEventName = "Local\\BatteryWidget_ShowEvent_v1";

        private static Mutex _mutex;
        private static EventWaitHandle _showEvent;
        private static MainWindow _mainWindow;

        [STAThread]
        public static void Main()
        {
            // Software rendering avoids blank/invisible AllowsTransparency windows on dual-GPU laptops
            // and significantly lowers RAM usage (no D3D/GPU driver context).
            RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;

            bool createdNew;
            _mutex = new Mutex(true, MutexName, out createdNew);
            if (!createdNew)
            {
                // Signal the already-running instance to pop to the front
                try
                {
                    EventWaitHandle existingEvent = EventWaitHandle.OpenExisting(ShowEventName);
                    existingEvent.Set();
                    existingEvent.Dispose();
                }
                catch { }
                return;
            }

            _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);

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
                try { if (_showEvent != null) _showEvent.Set(); } catch { }
                app.Shutdown();
            };

            // Listen for future launches so double-clicking the .exe always brings the widget to front
            Thread listener = new Thread(delegate()
            {
                while (_mainWindow != null && !_mainWindow.Dispatcher.HasShutdownStarted)
                {
                    try
                    {
                        if (_showEvent.WaitOne())
                        {
                            if (_mainWindow != null && !_mainWindow.Dispatcher.HasShutdownStarted)
                            {
                                _mainWindow.Dispatcher.BeginInvoke(new Action(delegate
                                {
                                    _mainWindow.BringToFront();
                                }));
                            }
                        }
                    }
                    catch
                    {
                        break;
                    }
                }
            });
            listener.IsBackground = true;
            listener.Start();

            _mainWindow.Show();
            _mainWindow.Activate();
            app.Run();

            GC.KeepAlive(_mutex);
            GC.KeepAlive(_showEvent);
        }
    }
}
