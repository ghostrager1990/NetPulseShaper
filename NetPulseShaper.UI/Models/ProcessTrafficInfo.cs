using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Media.Imaging;

namespace NetPulseShaper.UI.Models
{
    public class ProcessTrafficInfo : INotifyPropertyChanged
    {
        private string _processName = string.Empty;
        private string _executablePath = string.Empty;
        private double _downloadSpeedKbps;
        private double _uploadSpeedKbps;
        private string _remoteIp = string.Empty;
        private bool _isBlocked;
        private BitmapSource? _appIcon;
        private readonly List<double> _downloadHistory = new();
        private readonly List<double> _uploadHistory = new();

        public event PropertyChangedEventHandler? PropertyChanged;

        public string ProcessName
        {
            get => _processName;
            set { _processName = value; OnPropertyChanged(nameof(ProcessName)); }
        }

        public string ExecutablePath
        {
            get => _executablePath;
            set { _executablePath = value; OnPropertyChanged(nameof(ExecutablePath)); }
        }

        public double DownloadSpeedKbps
        {
            get => _downloadSpeedKbps;
            set
            {
                _downloadSpeedKbps = value;
                OnPropertyChanged(nameof(DownloadSpeedKbps));
                OnPropertyChanged(nameof(DownloadSpeedDisplay));
            }
        }

        public double UploadSpeedKbps
        {
            get => _uploadSpeedKbps;
            set
            {
                _uploadSpeedKbps = value;
                OnPropertyChanged(nameof(UploadSpeedKbps));
                OnPropertyChanged(nameof(UploadSpeedDisplay));
            }
        }

        public string DownloadSpeedDisplay => FormatRate(_downloadSpeedKbps);
        public string UploadSpeedDisplay => FormatRate(_uploadSpeedKbps);

        public string RemoteIp
        {
            get => _remoteIp;
            set { _remoteIp = value; OnPropertyChanged(nameof(RemoteIp)); }
        }

        public bool IsBlocked
        {
            get => _isBlocked;
            set
            {
                _isBlocked = value;
                OnPropertyChanged(nameof(IsBlocked));
                OnPropertyChanged(nameof(StatusBadge));
                OnPropertyChanged(nameof(BlockButtonText));
            }
        }

        public string StatusBadge => IsBlocked ? "BLOCKED" : "ALLOW";
        public string BlockButtonText => IsBlocked ? "Unblock" : "Block";

        public BitmapSource? AppIcon
        {
            get => _appIcon;
            set { _appIcon = value; OnPropertyChanged(nameof(AppIcon)); }
        }

        public IEnumerable<double> DownloadHistory => _downloadHistory.ToArray();
        public IEnumerable<double> UploadHistory => _uploadHistory.ToArray();

        public ProcessTrafficInfo()
        {
            // Pre-seed 15 baseline points so the sparkline has immediate visual geometry to render
            for (int i = 0; i < 15; i++)
            {
                _downloadHistory.Add(0.0);
                _uploadHistory.Add(0.0);
            }
        }

        public void NotifyStatusChanged()
        {
            OnPropertyChanged(nameof(StatusBadge));
            OnPropertyChanged(nameof(BlockButtonText));
        }

        public void PushSpeed(double downKb, double upKb)
        {
            DownloadSpeedKbps = downKb;
            UploadSpeedKbps = upKb;

            _downloadHistory.Add(downKb);
            if (_downloadHistory.Count > 20) _downloadHistory.RemoveAt(0);

            _uploadHistory.Add(upKb);
            if (_uploadHistory.Count > 20) _uploadHistory.RemoveAt(0);

            OnPropertyChanged(nameof(DownloadHistory));
            OnPropertyChanged(nameof(UploadHistory));
        }

        private static string FormatRate(double rateKb)
        {
            if (rateKb <= 0.01) return "0.0 KB/s";
            if (rateKb >= 1024.0) return $"{rateKb / 1024.0:F1} MB/s";
            return $"{rateKb:F1} KB/s";
        }

        private void OnPropertyChanged(string name)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }
}