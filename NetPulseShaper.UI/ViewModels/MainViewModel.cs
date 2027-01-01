using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Data;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using NetPulseShaper.Core;
using NetPulseShaper.Core.Inspection;
using NetPulseShaper.UI.Models;
using NetPulseShaper.UI.Services;
using NetPulseShaper.Core.Services;

namespace NetPulseShaper.UI.ViewModels
{
    public class LanguageOption
    {
        public string DisplayName { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
    }

    public class MainViewModel : INotifyPropertyChanged, IDisposable
    {
        private static readonly string SettingsDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "NetPulseShaper"
        );
        private static readonly string SettingsFilePath = Path.Combine(SettingsDir, "settings.json");

        private readonly BandwidthShaperService _shaperService = new();
        private readonly DispatcherTimer _telemetryTimer = new();
        private readonly List<double> _rawDownloadHistory = new();
        private readonly List<double> _rawUploadHistory = new();

        private readonly Dictionary<string, long> _lastDownBytes = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, long> _lastUpBytes = new(StringComparer.OrdinalIgnoreCase);

        private readonly Dictionary<string, DateTime> _radarLastActiveTime = new(StringComparer.OrdinalIgnoreCase);

        private bool _isMonitoring = true;
        private bool _isBlockAllActive = false;
        private bool _isInfoDialogOpen = false;
        private bool _startWithWindows = false;
        private bool _startHidden = false;
        private bool _minimizeToTray = true;
        private int _selectedTabIndex = 0;
        private int _selectedTimeWindowSeconds = 60;
        private string _searchFilter = string.Empty;
        private LanguageOption _selectedLanguage;

        private double _totalDownloadRate;
        private double _totalUploadRate;
        private IEnumerable<double> _graphDownloadHistory = Array.Empty<double>();
        private IEnumerable<double> _graphUploadHistory = Array.Empty<double>();
        private NetworkRouteInfo? _currentRoute;
        private ProcessTrafficInfo? _selectedProcess;
        private ProcessTrafficInfo? _selectedRadarProcess;
        private BitmapImage? _optimizedBackgroundImage;
        private string _statusMessage = "Ready • Passive Packet Sniffer Active";

        public event PropertyChangedEventHandler? PropertyChanged;

        public ObservableCollection<ProcessTrafficInfo> DisplayProcesses { get; } = new();
        public ObservableCollection<ProcessTrafficInfo> RadarActiveProcesses { get; } = new();

        public List<LanguageOption> SupportedLanguages { get; } = new()
        {
            new() { DisplayName = "English", Code = "en" },
            new() { DisplayName = "Deutsch", Code = "de" },
            new() { DisplayName = "Español", Code = "es" },
            new() { DisplayName = "Français", Code = "fr" },
            new() { DisplayName = "Italiano", Code = "it" },
            new() { DisplayName = "日本語", Code = "ja" },
            new() { DisplayName = "Polski", Code = "pl" },
            new() { DisplayName = "Português", Code = "pt" },
            new() { DisplayName = "Русский", Code = "ru" },
            new() { DisplayName = "中文", Code = "zh-Hans" }
        };

        public List<int> AvailableTimeWindows => new() { 30, 60, 120, 300 };

        public string AppVersionFull { get; } = GetAppVersionString();
        public string InfoHeaderTitle => $"NetPulseShaper {AppVersionFull}";

        private static string GetAppVersionString()
        {
            var v = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
            return v == null ? "v1.0.0" : $"v{v.Major}.{v.Minor}.{v.Build}";
        }

        public RelayCommand ToggleEngineCommand { get; }
        public RelayCommand ToggleBlockAllCommand { get; }
        public RelayCommand ToggleInfoDialogCommand { get; }
        public RelayCommand ResetDefaultsCommand { get; }
        public RelayCommand OpenGithubCommand { get; }
        public RelayCommand CopyDiagnosticsCommand { get; }
        public RelayCommand<ProcessTrafficInfo> OpenFileLocationCommand { get; }
        public RelayCommand<ProcessTrafficInfo> CopyExecutablePathCommand { get; }
        public RelayCommand<ProcessTrafficInfo> ToggleBlockCommand { get; }

        public MainViewModel()
        {
            _selectedLanguage = SupportedLanguages[0];

            LoadOptimizedBackground();

            for (int i = 0; i < 60; i++)
            {
                _rawDownloadHistory.Add(0.0);
                _rawUploadHistory.Add(0.0);
            }
            ResampleGraphHistory();

            ToggleEngineCommand = new RelayCommand(ToggleEngine);
            ToggleBlockAllCommand = new RelayCommand(ToggleBlockAll);
            ToggleInfoDialogCommand = new RelayCommand(() => IsInfoDialogOpen = !IsInfoDialogOpen);
            ResetDefaultsCommand = new RelayCommand(ResetAllRules);
            OpenGithubCommand = new RelayCommand(OpenGithub);
            CopyDiagnosticsCommand = new RelayCommand(CopyDiagnostics);
            OpenFileLocationCommand = new RelayCommand<ProcessTrafficInfo>(OpenFileLocation);
            CopyExecutablePathCommand = new RelayCommand<ProcessTrafficInfo>(CopyExecutablePath);
            ToggleBlockCommand = new RelayCommand<ProcessTrafficInfo>(ToggleProcessBlock);

            LanguageManager.LanguageChanged += () =>
            {
                OnPropertyChanged(nameof(BlockAllButtonText));
                OnPropertyChanged(nameof(EngineButtonText));
                OnPropertyChanged(nameof(StatusMessage));

                foreach (var p in DisplayProcesses)
                {
                    p.NotifyStatusChanged();
                }
            };

            LoadPersistedSettings();
            LanguageManager.SetLanguage(_selectedLanguage.DisplayName);

            var view = CollectionViewSource.GetDefaultView(DisplayProcesses);
            if (view != null)
            {
                view.Filter = FilterProcesses;
                view.SortDescriptions.Clear();
                view.SortDescriptions.Add(new SortDescription(nameof(ProcessTrafficInfo.ProcessName), ListSortDirection.Ascending));
            }

            try
            {
                _shaperService.Start();
            }
            catch (Exception ex)
            {
                StatusMessage = $"Sniffer unavailable: {ex.Message}";
            }

            _telemetryTimer.Interval = TimeSpan.FromSeconds(1);
            _telemetryTimer.Tick += OnTelemetryTick;
            _telemetryTimer.Start();
        }

        public string SearchFilter
        {
            get => _searchFilter;
            set
            {
                if (_searchFilter != value)
                {
                    _searchFilter = value;
                    OnPropertyChanged(nameof(SearchFilter));
                    CollectionViewSource.GetDefaultView(DisplayProcesses)?.Refresh();
                }
            }
        }

        public int SelectedTabIndex
        {
            get => _selectedTabIndex;
            set { _selectedTabIndex = value; OnPropertyChanged(nameof(SelectedTabIndex)); }
        }

        public bool IsMonitoring
        {
            get => _isMonitoring;
            set
            {
                _isMonitoring = value;
                OnPropertyChanged(nameof(IsMonitoring));
                OnPropertyChanged(nameof(EngineButtonText));
                OnPropertyChanged(nameof(EngineStatusBadge));
            }
        }

        public string EngineButtonText => IsMonitoring
    ? (Application.Current.TryFindResource("Btn.PauseEngine") as string ?? "Pause Engine")
    : (Application.Current.TryFindResource("Btn.StartEngine") as string ?? "Start Engine");
        public string EngineStatusBadge => IsMonitoring ? "ACTIVE" : "PAUSED";

        public bool IsBlockAllActive
        {
            get => _isBlockAllActive;
            set
            {
                _isBlockAllActive = value;
                OnPropertyChanged(nameof(IsBlockAllActive));
                OnPropertyChanged(nameof(BlockAllButtonText));
            }
        }

        public string BlockAllButtonText => IsBlockAllActive
    ? (Application.Current.TryFindResource("Btn.UnblockAll") as string ?? "UNBLOCK ALL")
    : (Application.Current.TryFindResource("Btn.BlockAll") as string ?? "BLOCK ALL");

        public bool IsInfoDialogOpen
        {
            get => _isInfoDialogOpen;
            set { _isInfoDialogOpen = value; OnPropertyChanged(nameof(IsInfoDialogOpen)); }
        }

        public bool StartWithWindows
        {
            get => _startWithWindows;
            set
            {
                if (_startWithWindows != value)
                {
                    _startWithWindows = value;
                    OnPropertyChanged(nameof(StartWithWindows));
                    StartupManager.SetStartWithWindows(value, _startHidden);
                    SavePersistedSettings();
                }
            }
        }

        public bool StartHidden
        {
            get => _startHidden;
            set
            {
                if (_startHidden != value)
                {
                    _startHidden = value;
                    OnPropertyChanged(nameof(StartHidden));
                    StartupManager.SetStartWithWindows(_startWithWindows, value);
                    SavePersistedSettings();
                }
            }
        }

        public bool MinimizeToTray
        {
            get => _minimizeToTray;
            set
            {
                if (_minimizeToTray != value)
                {
                    _minimizeToTray = value;
                    OnPropertyChanged(nameof(MinimizeToTray));
                    SavePersistedSettings();
                }
            }
        }

        public LanguageOption SelectedLanguage
        {
            get => _selectedLanguage;
            set
            {
                if (value != null && _selectedLanguage != value)
                {
                    _selectedLanguage = value;
                    OnPropertyChanged(nameof(SelectedLanguage));
                    LanguageManager.SetLanguage(value.DisplayName);

                    // Notify buttons to update their translated labels
                    OnPropertyChanged(nameof(BlockAllButtonText));
                    OnPropertyChanged(nameof(EngineButtonText));

                    SavePersistedSettings();
                }
            }
        }

        public int SelectedTimeWindowSeconds
        {
            get => _selectedTimeWindowSeconds;
            set
            {
                if (_selectedTimeWindowSeconds != value)
                {
                    _selectedTimeWindowSeconds = value;
                    OnPropertyChanged(nameof(SelectedTimeWindowSeconds));
                    ResampleGraphHistory();
                    SavePersistedSettings();
                }
            }
        }

        public double TotalDownloadRate
        {
            get => _totalDownloadRate;
            set
            {
                _totalDownloadRate = value;
                OnPropertyChanged(nameof(TotalDownloadRate));
                OnPropertyChanged(nameof(TotalDownloadSpeedDisplay));
            }
        }

        public double TotalUploadRate
        {
            get => _totalUploadRate;
            set
            {
                _totalUploadRate = value;
                OnPropertyChanged(nameof(TotalUploadRate));
                OnPropertyChanged(nameof(TotalUploadSpeedDisplay));
            }
        }

        public string TotalDownloadSpeedDisplay => FormatRate(_totalDownloadRate);
        public string TotalUploadSpeedDisplay => FormatRate(_totalUploadRate);

        public string StatusMessage
        {
            get => _statusMessage;
            set { _statusMessage = value; OnPropertyChanged(nameof(StatusMessage)); }
        }

        public IEnumerable<double> GraphDownloadHistory
        {
            get => _graphDownloadHistory;
            set { _graphDownloadHistory = value; OnPropertyChanged(nameof(GraphDownloadHistory)); }
        }

        public IEnumerable<double> GraphUploadHistory
        {
            get => _graphUploadHistory;
            set { _graphUploadHistory = value; OnPropertyChanged(nameof(GraphUploadHistory)); }
        }

        public NetworkRouteInfo? CurrentRoute
        {
            get => _currentRoute;
            set { _currentRoute = value; OnPropertyChanged(nameof(CurrentRoute)); }
        }

        public ProcessTrafficInfo? SelectedProcess
        {
            get => _selectedProcess;
            set
            {
                if (_selectedProcess != value)
                {
                    _selectedProcess = value;
                    OnPropertyChanged(nameof(SelectedProcess));
                    _ = RefreshRouteInfoAsync(value?.RemoteIp ?? "1.1.1.1");
                }
            }
        }

        public ProcessTrafficInfo? SelectedRadarProcess
        {
            get => _selectedRadarProcess;
            set
            {
                if (_selectedRadarProcess != value)
                {
                    _selectedRadarProcess = value;
                    OnPropertyChanged(nameof(SelectedRadarProcess));

                    if (value != null)
                    {
                        // Run immediate probe on selection
                        _ = FetchAndProbeProcessRouteAsync(value);
                    }
                }
            }
        }
        private async Task FetchAndProbeProcessRouteAsync(ProcessTrafficInfo process)
        {
            try
            {
                // 1. Instantly query current socket tables to find the live remote IP
                string targetIp = await Task.Run(() =>
                {
                    var pidMap = ExtendedTcpTable.GetActivePidToRemoteIpMap();
                    var procs = Process.GetProcessesByName(process.ProcessName);

                    foreach (var p in procs)
                    {
                        if (pidMap.TryGetValue((uint)p.Id, out var ip) && !string.IsNullOrWhiteSpace(ip))
                        {
                            return ip;
                        }
                    }

                    return !string.IsNullOrEmpty(process.RemoteIp) && process.RemoteIp != "1.1.1.1"
                        ? process.RemoteIp
                        : "1.1.1.1";
                });

                // 2. Update process IP and probe route immediately
                process.RemoteIp = targetIp;
                CurrentRoute = await NetworkRouteProber.ProbeRouteAsync(targetIp);
            }
            catch { }
        }

        public BitmapImage? OptimizedBackgroundImage
        {
            get => _optimizedBackgroundImage;
            set { _optimizedBackgroundImage = value; OnPropertyChanged(nameof(OptimizedBackgroundImage)); }
        }

        private bool FilterProcesses(object obj)
        {
            if (obj is ProcessTrafficInfo item)
            {
                if (string.IsNullOrWhiteSpace(SearchFilter)) return true;
                return item.ProcessName.Contains(SearchFilter, StringComparison.OrdinalIgnoreCase);
            }
            return false;
        }

        private async void OnTelemetryTick(object? sender, EventArgs e)
        {
            if (!IsMonitoring) return;

            try
            {
                var snapshot = await Task.Run(() => CaptureRealProcessSnapshot());

                double downSum = snapshot.Sum(s => s.DownloadSpeedKbps);
                double upSum = snapshot.Sum(s => s.UploadSpeedKbps);

                TotalDownloadRate = downSum;
                TotalUploadRate = upSum;

                _rawDownloadHistory.Add(downSum);
                _rawUploadHistory.Add(upSum);

                if (_rawDownloadHistory.Count > 300)
                {
                    _rawDownloadHistory.RemoveAt(0);
                    _rawUploadHistory.RemoveAt(0);
                }

                ResampleGraphHistory();
                UpdateProcessList(snapshot);
                UpdateRadarList(snapshot);

                StatusMessage = $"Monitoring {DisplayProcesses.Count} active processes • Inbound: {TotalDownloadSpeedDisplay} • Outbound: {TotalUploadSpeedDisplay}";
            }
            catch { }
        }

        private List<ProcessTrafficInfo> CaptureRealProcessSnapshot()
        {
            var results = new List<ProcessTrafficInfo>();
            var processes = Process.GetProcesses();
            var pidToRemoteIp = ExtendedTcpTable.GetActivePidToRemoteIpMap();

            foreach (var proc in processes)
            {
                try
                {
                    if (proc.Id <= 4) continue;

                    string name = proc.ProcessName;
                    if (string.Equals(name, "Idle", StringComparison.OrdinalIgnoreCase)) continue;

                    string normName = Path.GetFileNameWithoutExtension(name).Trim().ToLowerInvariant();

                    long currentDown = _shaperService.CumulativeDownBytes.TryGetValue(normName, out var cd) ? cd : 0;
                    long currentUp = _shaperService.CumulativeUpBytes.TryGetValue(normName, out var cu) ? cu : 0;

                    _lastDownBytes.TryGetValue(normName, out var prevDown);
                    _lastUpBytes.TryGetValue(normName, out var prevUp);

                    double downRateKb = Math.Max(0, (currentDown - prevDown) / 1024.0);
                    double upRateKb = Math.Max(0, (currentUp - prevUp) / 1024.0);

                    _lastDownBytes[normName] = currentDown;
                    _lastUpBytes[normName] = currentUp;

                    string remoteIp = pidToRemoteIp.TryGetValue((uint)proc.Id, out var ip) ? ip : string.Empty;

                    BitmapSource? icon = null;
                    string exePath = string.Empty;
                    try
                    {
                        exePath = proc.MainModule?.FileName ?? string.Empty;
                        if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
                        {
                            using var ico = Icon.ExtractAssociatedIcon(exePath);
                            if (ico != null)
                            {
                                icon = Imaging.CreateBitmapSourceFromHIcon(ico.Handle, System.Windows.Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                                icon.Freeze();
                            }
                        }
                    }
                    catch { }

                    results.Add(new ProcessTrafficInfo
                    {
                        ProcessName = name,
                        ExecutablePath = exePath,
                        DownloadSpeedKbps = downRateKb,
                        UploadSpeedKbps = upRateKb,
                        RemoteIp = string.IsNullOrEmpty(remoteIp) ? "1.1.1.1" : remoteIp,
                        IsBlocked = false,
                        AppIcon = icon
                    });
                }
                catch { }
                finally
                {
                    proc.Dispose();
                }
            }

            return results
                .OrderByDescending(r => r.DownloadSpeedKbps + r.UploadSpeedKbps)
                .ThenBy(r => r.ProcessName)
                .Take(50)
                .ToList();
        }

        private void UpdateProcessList(List<ProcessTrafficInfo> snapshot)
        {
            var currentNames = snapshot.Select(s => s.ProcessName).ToHashSet(StringComparer.OrdinalIgnoreCase);

            for (int i = DisplayProcesses.Count - 1; i >= 0; i--)
            {
                if (!currentNames.Contains(DisplayProcesses[i].ProcessName))
                {
                    DisplayProcesses.RemoveAt(i);
                }
            }

            foreach (var item in snapshot)
            {
                var existing = DisplayProcesses.FirstOrDefault(p => string.Equals(p.ProcessName, item.ProcessName, StringComparison.OrdinalIgnoreCase));
                if (existing != null)
                {
                    existing.PushSpeed(item.DownloadSpeedKbps, item.UploadSpeedKbps);
                    if (!string.IsNullOrEmpty(item.RemoteIp))
                    {
                        existing.RemoteIp = item.RemoteIp;
                    }
                    if (existing.AppIcon == null && item.AppIcon != null)
                    {
                        existing.AppIcon = item.AppIcon;
                    }
                    if (string.IsNullOrEmpty(existing.ExecutablePath) && !string.IsNullOrEmpty(item.ExecutablePath))
                    {
                        existing.ExecutablePath = item.ExecutablePath;
                    }
                }
                else
                {
                    item.PushSpeed(item.DownloadSpeedKbps, item.UploadSpeedKbps);
                    DisplayProcesses.Add(item);
                }
            }

            if (SelectedProcess == null && DisplayProcesses.Count > 0)
            {
                SelectedProcess = DisplayProcesses[0];
            }
        }

        private void UpdateRadarList(List<ProcessTrafficInfo> snapshot)
        {
            var now = DateTime.UtcNow;

            // 1. Refresh or add actively transferring processes
            foreach (var proc in snapshot)
            {
                if (proc.DownloadSpeedKbps > 0.05 || proc.UploadSpeedKbps > 0.05)
                {
                    _radarLastActiveTime[proc.ProcessName] = now;

                    var existing = RadarActiveProcesses.FirstOrDefault(r => string.Equals(r.ProcessName, proc.ProcessName, StringComparison.OrdinalIgnoreCase));
                    if (existing != null)
                    {
                        existing.PushSpeed(proc.DownloadSpeedKbps, proc.UploadSpeedKbps);
                        if (!string.IsNullOrEmpty(proc.RemoteIp))
                        {
                            existing.RemoteIp = proc.RemoteIp;
                        }
                        if (existing.AppIcon == null && proc.AppIcon != null)
                        {
                            existing.AppIcon = proc.AppIcon;
                        }
                    }
                    else
                    {
                        RadarActiveProcesses.Add(new ProcessTrafficInfo
                        {
                            ProcessName = proc.ProcessName,
                            ExecutablePath = proc.ExecutablePath,
                            RemoteIp = proc.RemoteIp,
                            AppIcon = proc.AppIcon,
                            DownloadSpeedKbps = proc.DownloadSpeedKbps,
                            UploadSpeedKbps = proc.UploadSpeedKbps
                        });
                    }
                }
            }

            // 2. Remove unselected expired items (> 5s inactive), while locking the user's selected app
            for (int i = RadarActiveProcesses.Count - 1; i >= 0; i--)
            {
                var item = RadarActiveProcesses[i];
                bool isUserSelected = SelectedRadarProcess != null &&
                                     string.Equals(SelectedRadarProcess.ProcessName, item.ProcessName, StringComparison.OrdinalIgnoreCase);

                if (_radarLastActiveTime.TryGetValue(item.ProcessName, out var lastSeen))
                {
                    double elapsed = (now - lastSeen).TotalSeconds;

                    if (elapsed > 5.0)
                    {
                        // Never remove the application if the user currently has it selected
                        if (!isUserSelected)
                        {
                            RadarActiveProcesses.RemoveAt(i);
                        }
                        else
                        {
                            item.PushSpeed(0.0, 0.0);
                        }
                    }
                    else if (elapsed >= 1.0)
                    {
                        item.PushSpeed(0.0, 0.0);
                    }
                }
                else
                {
                    if (!isUserSelected)
                    {
                        RadarActiveProcesses.RemoveAt(i);
                    }
                    else
                    {
                        item.PushSpeed(0.0, 0.0);
                    }
                }
            }

            // Default select first available transfer if nothing is selected
            if (SelectedRadarProcess == null && RadarActiveProcesses.Count > 0)
            {
                SelectedRadarProcess = RadarActiveProcesses[0];
            }
        }

        private async Task RefreshRouteInfoAsync(string targetIp)
        {
            CurrentRoute = await NetworkRouteProber.ProbeRouteAsync(targetIp);
        }

        private void ResampleGraphHistory()
        {
            int requiredCount = _selectedTimeWindowSeconds;
            int currentCount = _rawDownloadHistory.Count;

            var downArr = new double[requiredCount];
            var upArr = new double[requiredCount];

            if (currentCount < requiredCount)
            {
                int pad = requiredCount - currentCount;
                for (int i = 0; i < pad; i++)
                {
                    downArr[i] = 0.0;
                    upArr[i] = 0.0;
                }
                for (int i = 0; i < currentCount; i++)
                {
                    downArr[pad + i] = _rawDownloadHistory[i];
                    upArr[pad + i] = _rawUploadHistory[i];
                }
            }
            else
            {
                int startIndex = currentCount - requiredCount;
                _rawDownloadHistory.CopyTo(startIndex, downArr, 0, requiredCount);
                _rawUploadHistory.CopyTo(startIndex, upArr, 0, requiredCount);
            }

            GraphDownloadHistory = downArr;
            GraphUploadHistory = upArr;
        }

        private static string FormatRate(double rateKb)
        {
            if (rateKb <= 0.01) return "0.0 KB/s";
            if (rateKb >= 1024.0) return $"{rateKb / 1024.0:F1} MB/s";
            return $"{rateKb:F1} KB/s";
        }

        private void ToggleEngine()
        {
            IsMonitoring = !IsMonitoring;
            if (IsMonitoring)
            {
                try
                {
                    _shaperService.Start();
                    StatusMessage = "Ready • Passive Packet Sniffer Active";
                }
                catch (Exception ex)
                {
                    StatusMessage = $"Sniffer unavailable: {ex.Message}";
                }
            }
            else
            {
                try { _shaperService.Stop(); } catch { }
            }
        }

        private void ToggleBlockAll()
        {
            IsBlockAllActive = !IsBlockAllActive;
            foreach (var p in DisplayProcesses)
            {
                p.IsBlocked = IsBlockAllActive;
                if (!string.IsNullOrEmpty(p.ExecutablePath))
                {
                    WindowsFirewallService.BlockApp(p.ExecutablePath, IsBlockAllActive);
                }
            }
        }

        private void ToggleProcessBlock(ProcessTrafficInfo? process)
        {
            if (process == null) return;
            process.IsBlocked = !process.IsBlocked;
            if (!string.IsNullOrEmpty(process.ExecutablePath))
            {
                WindowsFirewallService.BlockApp(process.ExecutablePath, process.IsBlocked);
            }
        }

        private void ResetAllRules()
        {
            var confirm = MessageBox.Show(
                "Remove all NetPulseShaper firewall block rules?\n\nThis will unblock every app currently blocked by NetPulseShaper.",
                "Confirm Clear All Blocks",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (confirm != MessageBoxResult.Yes) return;

            WindowsFirewallService.ClearAllBlocks();
            IsBlockAllActive = false;
            foreach (var p in DisplayProcesses)
            {
                p.IsBlocked = false;
            }
            StatusMessage = "All NetPulseShaper firewall rules cleared.";
        }

        private void CopyDiagnostics()
        {
            try
            {
                int blockedCount = DisplayProcesses.Count(p => p.IsBlocked);
                string diag =
                    $"NetPulseShaper {AppVersionFull}\n" +
                    $"OS: {Environment.OSVersion}\n" +
                    $"64-bit Process: {Environment.Is64BitProcess}\n" +
                    $"WinDivert Active: {_shaperService.IsRunning}\n" +
                    (string.IsNullOrEmpty(_shaperService.LastError) ? string.Empty : $"WinDivert Error: {_shaperService.LastError}\n") +
                    $"Monitoring: {_isMonitoring}\n" +
                    $"Tracked Apps: {DisplayProcesses.Count}\n" +
                    $"Blocked Apps: {blockedCount}\n" +
                    $"Total Speed: ↓ {TotalDownloadSpeedDisplay} | ↑ {TotalUploadSpeedDisplay}";

                Clipboard.SetText(diag);
                StatusMessage = "Diagnostics copied to clipboard.";
            }
            catch { }
        }

        private static void OpenFileLocation(ProcessTrafficInfo? info)
        {
            if (info == null || string.IsNullOrWhiteSpace(info.ExecutablePath) || !File.Exists(info.ExecutablePath))
                return;

            try
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{info.ExecutablePath}\"") { UseShellExecute = true });
            }
            catch { }
        }

        private static void CopyExecutablePath(ProcessTrafficInfo? info)
        {
            if (info == null || string.IsNullOrWhiteSpace(info.ExecutablePath))
                return;

            try
            {
                Clipboard.SetText(info.ExecutablePath);
            }
            catch { }
        }

        private bool _isDisposed;

        public void Dispose()
        {
            if (_isDisposed) return;
            _isDisposed = true;

            try { _telemetryTimer.Stop(); } catch { }
            try { _shaperService.Dispose(); } catch { }
            GC.SuppressFinalize(this);
        }

        private void OpenGithub()
        {
            try
            {
                Process.Start(new ProcessStartInfo("https://github.com/ghostrager1990") { UseShellExecute = true });
            }
            catch { }
        }

        private void LoadPersistedSettings()
        {
            try
            {
                if (File.Exists(SettingsFilePath))
                {
                    string json = File.ReadAllText(SettingsFilePath);
                    using var doc = JsonDocument.Parse(json);
                    var root = doc.RootElement;

                    if (root.TryGetProperty("SelectedLanguage", out var langProp))
                    {
                        string lang = langProp.GetString() ?? "English";
                        var match = SupportedLanguages.FirstOrDefault(l => l.DisplayName.Equals(lang, StringComparison.OrdinalIgnoreCase));
                        if (match != null) _selectedLanguage = match;
                    }

                    if (root.TryGetProperty("SelectedTimeWindowSeconds", out var twProp))
                    {
                        _selectedTimeWindowSeconds = twProp.GetInt32();
                    }

                    if (root.TryGetProperty("StartWithWindows", out var swProp))
                    {
                        _startWithWindows = swProp.GetBoolean();
                    }

                    // --- Added Missing Properties ---
                    if (root.TryGetProperty("StartHidden", out var shProp))
                    {
                        _startHidden = shProp.GetBoolean();
                    }

                    if (root.TryGetProperty("MinimizeToTray", out var mtProp))
                    {
                        _minimizeToTray = mtProp.GetBoolean();
                    }
                }
            }
            catch { }

            // Notify WPF UI of the restored values
            OnPropertyChanged(nameof(StartWithWindows));
            OnPropertyChanged(nameof(StartHidden));
            OnPropertyChanged(nameof(MinimizeToTray));
            OnPropertyChanged(nameof(SelectedLanguage));
            OnPropertyChanged(nameof(SelectedTimeWindowSeconds));
        }

        private void SavePersistedSettings()
        {
            try
            {
                if (!Directory.Exists(SettingsDir))
                {
                    Directory.CreateDirectory(SettingsDir);
                }

                var options = new
                {
                    SelectedLanguage = _selectedLanguage.DisplayName,
                    SelectedTimeWindowSeconds = _selectedTimeWindowSeconds,
                    StartWithWindows = _startWithWindows,
                    StartHidden = _startHidden,
                    MinimizeToTray = _minimizeToTray
                };

                string json = JsonSerializer.Serialize(options, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(SettingsFilePath, json);
            }
            catch { }
        }

        private void LoadOptimizedBackground()
        {
            try
            {
                // Try direct pack URI with component path
                var uri = new Uri("pack://application:,,,/Assets/bg-network.jpg", UriKind.RelativeOrAbsolute);

                var streamInfo = Application.GetResourceStream(uri)
                              ?? Application.GetContentStream(uri);

                if (streamInfo != null)
                {
                    using var stream = streamInfo.Stream;
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.DecodePixelWidth = 1920; // Keeps RAM usage down around ~90-110 MB
                    bmp.StreamSource = stream;
                    bmp.EndInit();
                    bmp.Freeze();

                    OptimizedBackgroundImage = bmp;
                    return;
                }

                // Fallback for relative path if pack stream fails
                var fallbackBmp = new BitmapImage();
                fallbackBmp.BeginInit();
                fallbackBmp.UriSource = new Uri("Assets/bg-network.jpg", UriKind.Relative);
                fallbackBmp.DecodePixelWidth = 1920;
                fallbackBmp.CacheOption = BitmapCacheOption.OnLoad;
                fallbackBmp.EndInit();
                fallbackBmp.Freeze();

                OptimizedBackgroundImage = fallbackBmp;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to load background image: {ex.Message}");
            }
        }

        private void OnPropertyChanged(string name)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }
}