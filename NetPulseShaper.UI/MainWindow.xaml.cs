using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using NetPulseShaper.UI.Models;
using NetPulseShaper.UI.Services;
using NetPulseShaper.UI.ViewModels;
using Wpf.Ui.Controls;

namespace NetPulseShaper.UI
{
    public partial class MainWindow : FluentWindow
    {
        private const int WM_TRAYICON = 0x8000 + 1;
        private const int WM_LBUTTONUP = 0x0202;
        private const int WM_RBUTTONUP = 0x0205;
        private const uint NIM_ADD = 0x00000000;
        private const uint NIM_MODIFY = 0x00000001;
        private const uint NIM_DELETE = 0x00000002;
        private const uint NIF_MESSAGE = 0x00000001;
        private const uint NIF_ICON = 0x00000002;
        private const uint NIF_TIP = 0x00000004;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct NOTIFYICONDATA
        {
            public int cbSize;
            public IntPtr hWnd;
            public int uID;
            public uint uFlags;
            public int uCallbackMessage;
            public IntPtr hIcon;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string szTip;
            public int dwState;
            public int dwStateMask;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
            public string szInfo;
            public int uVersion;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
            public string szInfoTitle;
            public int dwInfoFlags;
            public Guid guidItem;
            public IntPtr hBalloonIcon;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Auto)]
        private static extern bool Shell_NotifyIcon(uint dwMessage, ref NOTIFYICONDATA lpData);

        [DllImport("user32.dll")]
        private static extern IntPtr LoadIcon(IntPtr hInstance, IntPtr lpIconName);

        [DllImport("shell32.dll", CharSet = CharSet.Auto)]
        private static extern uint ExtractIconEx(string szFileName, int nIconIndex, out IntPtr phiconLarge, out IntPtr phiconSmall, uint nIcons);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        private NOTIFYICONDATA _notifyData;
        private bool _isTrayActive = false;
        private IntPtr _hIcon = IntPtr.Zero;

        public MainWindow()
        {
            InitializeComponent();

            // Ensure Win32 window handle is created so tray icon & message pump work while hidden
            var helper = new WindowInteropHelper(this);
            helper.EnsureHandle();

            InitNativeTray();

            LanguageManager.LanguageChanged += RefreshLocalizedHeaders;
            Loaded += (s, e) => RefreshLocalizedHeaders();
            DataContextChanged += (s, e) => HookTrayTooltipUpdates();
            HookTrayTooltipUpdates();
        }

        private void HookTrayTooltipUpdates()
        {
            if (DataContext is MainViewModel vm)
            {
                vm.PropertyChanged -= OnVmPropertyChangedForTray;
                vm.PropertyChanged += OnVmPropertyChangedForTray;
            }
        }

        private void OnVmPropertyChangedForTray(object? sender, PropertyChangedEventArgs e)
        {
            if (!_isTrayActive || sender is not MainViewModel vm) return;

            if (e.PropertyName == nameof(MainViewModel.TotalDownloadSpeedDisplay) ||
                e.PropertyName == nameof(MainViewModel.TotalUploadSpeedDisplay))
            {
                string tip = $"NetPulseShaper — ↓ {vm.TotalDownloadSpeedDisplay} | ↑ {vm.TotalUploadSpeedDisplay}";
                if (tip.Length > 127) tip = tip[..127];

                _notifyData.uFlags = NIF_TIP;
                _notifyData.szTip = tip;
                Shell_NotifyIcon(NIM_MODIFY, ref _notifyData);
            }
        }
        
        private void InitNativeTray()
        {
            try
            {
                var helper = new WindowInteropHelper(this);
                IntPtr hWnd = helper.EnsureHandle();

                HwndSource source = HwndSource.FromHwnd(hWnd);
                source?.AddHook(WndProc);

                string currentExe = Process.GetCurrentProcess().MainModule?.FileName ?? string.Empty;
                if (!string.IsNullOrEmpty(currentExe) && File.Exists(currentExe))
                {
                    ExtractIconEx(currentExe, 0, out _, out _hIcon, 1);
                }

                if (_hIcon == IntPtr.Zero)
                {
                    _hIcon = LoadIcon(IntPtr.Zero, (IntPtr)32512); // IDI_APPLICATION
                }

                _notifyData = new NOTIFYICONDATA
                {
                    cbSize = Marshal.SizeOf(typeof(NOTIFYICONDATA)),
                    hWnd = hWnd,
                    uID = 1001,
                    uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP,
                    uCallbackMessage = WM_TRAYICON,
                    hIcon = _hIcon,
                    szTip = "NetPulseShaper"
                };

                _isTrayActive = Shell_NotifyIcon(NIM_ADD, ref _notifyData);
            }
            catch { }
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_TRAYICON)
            {
                int mouseEvent = lParam.ToInt32();
                if (mouseEvent == WM_LBUTTONUP)
                {
                    RestoreWindow();
                    handled = true;
                }
                else if (mouseEvent == WM_RBUTTONUP)
                {
                    ShowTrayContextMenu();
                    handled = true;
                }
            }
            return IntPtr.Zero;
        }

        private void ShowTrayContextMenu()
        {
            var menu = new ContextMenu();

            var openItem = new System.Windows.Controls.MenuItem { Header = "Open NetPulseShaper", FontWeight = FontWeights.Bold };
            openItem.Click += (s, e) => RestoreWindow();

            var exitItem = new System.Windows.Controls.MenuItem { Header = "Exit" };
            exitItem.Click += (s, e) => ExitApplication();

            menu.Items.Add(openItem);
            menu.Items.Add(new Separator());
            menu.Items.Add(exitItem);

            menu.IsOpen = true;
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            if (DataContext is MainViewModel vm && vm.MinimizeToTray)
            {
                e.Cancel = true;
                this.Hide();
                return;
            }

            RemoveNativeTray();
            base.OnClosing(e);
        }

        private void RestoreWindow()
        {
            this.Show();
            this.ShowInTaskbar = true;
            this.Visibility = Visibility.Visible;
            this.WindowState = WindowState.Normal;
            this.Activate();
        }

        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);
            RemoveNativeTray();

            if (DataContext is IDisposable disposable)
            {
                disposable.Dispose();
            }

            System.Windows.Application.Current?.Shutdown();
        }

        private void ExitApplication()
        {
            if (DataContext is MainViewModel vm)
            {
                vm.MinimizeToTray = false;
            }

            RemoveNativeTray();
            System.Windows.Application.Current.Shutdown();
        }

        private void RemoveNativeTray()
        {
            if (_isTrayActive)
            {
                Shell_NotifyIcon(NIM_DELETE, ref _notifyData);
                _isTrayActive = false;
            }

            if (_hIcon != IntPtr.Zero)
            {
                DestroyIcon(_hIcon);
                _hIcon = IntPtr.Zero;
            }
        }

        private void RefreshLocalizedHeaders()
        {
            if (ProcessDataGrid == null || ProcessDataGrid.Columns.Count < 5) return;

            ProcessDataGrid.Columns[0].Header = Application.Current.TryFindResource("Col.Application") as string ?? "Application";
            ProcessDataGrid.Columns[1].Header = Application.Current.TryFindResource("Col.DownloadSpeed") as string ?? "Download Speed";
            ProcessDataGrid.Columns[2].Header = Application.Current.TryFindResource("Col.UploadSpeed") as string ?? "Upload Speed";
            ProcessDataGrid.Columns[3].Header = Application.Current.TryFindResource("Col.FirewallStatus") as string ?? "Firewall Status";
            ProcessDataGrid.Columns[4].Header = Application.Current.TryFindResource("Col.FirewallControl") as string ?? "Firewall Control";
        }

        private void TabShaper_Checked(object sender, RoutedEventArgs e)
        {
            if (DataContext is MainViewModel vm)
            {
                vm.SelectedTabIndex = 0;
            }
        }

        private void TabRadar_Checked(object sender, RoutedEventArgs e)
        {
            if (DataContext is MainViewModel vm)
            {
                vm.SelectedTabIndex = 1;
            }
        }

        private void TabOptions_Checked(object sender, RoutedEventArgs e)
        {
            if (DataContext is MainViewModel vm)
            {
                vm.SelectedTabIndex = 2;
            }
        }
    }
}