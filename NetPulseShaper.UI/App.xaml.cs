using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Windows;
using NetPulseShaper.UI.ViewModels;

namespace NetPulseShaper.UI
{
    public partial class App : Application
    {
        private const string AppMutexName = "Global\\NetPulseShaper_SingleInstance_Mutex";
        private static Mutex? _mutex;
        private static bool _ownsMutex;

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        private const int SW_RESTORE = 9;

        protected override void OnStartup(StartupEventArgs e)
        {
            _mutex = new Mutex(true, AppMutexName, out bool isNewInstance);
            _ownsMutex = isNewInstance;

            if (!isNewInstance)
            {
                // 1. Bring existing instance window to the foreground
                Process current = Process.GetCurrentProcess();
                foreach (Process process in Process.GetProcessesByName(current.ProcessName))
                {
                    if (process.Id != current.Id && process.MainWindowHandle != IntPtr.Zero)
                    {
                        ShowWindow(process.MainWindowHandle, SW_RESTORE);
                        SetForegroundWindow(process.MainWindowHandle);
                        break;
                    }
                }

                // 2. Alert the user that an instance is already running
                MessageBox.Show(
                    "NetPulseShaper is already running in the background or system tray.",
                    "NetPulseShaper",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                // 3. Terminate the duplicate instance immediately
                Shutdown();
                return;
            }

            base.OnStartup(e);

            var mainWindow = new MainWindow();
            var vm = new MainViewModel();
            mainWindow.DataContext = vm;

            bool startHidden = false;
            foreach (var arg in e.Args)
            {
                if (arg.Equals("--minimized", StringComparison.OrdinalIgnoreCase))
                {
                    startHidden = true;
                    break;
                }
            }

            if (vm.StartHidden)
            {
                startHidden = true;
            }

            if (!startHidden)
            {
                mainWindow.Show();
            }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            if (_mutex != null)
            {
                if (_ownsMutex)
                {
                    try { _mutex.ReleaseMutex(); } catch (ApplicationException) { }
                    _ownsMutex = false;
                }
                _mutex.Dispose();
                _mutex = null;
            }
            base.OnExit(e);
        }
    }
}