# NetPulseShaper

<p align="center">
  <strong>Real-time Windows network telemetry, per-application bandwidth monitor, firewall control, and geo-routed radar visualization.</strong>
</p>

---

## ✨ Features

- 📊 **Real-Time Traffic Inspection:** Live download/upload speed tracking and sparkline telemetry for every active Windows process.
- 🔥 **One-Click Firewall Rule Control:** Block or restore internet access per application instantly via the Windows Firewall engine.
- 🌍 **Interactive Route Radar:** Real-time GeoJSON-powered vector map visualizing external network hops, remote autonomous systems (AS), and calculated fiber RTT latencies.
- 📈 **Aggregate Rolling Graph:** Configurable time-window bandwidth visualizer with smooth geometry rendering.
- ⚡ **Lightweight & High-Performance:** Built with .NET and hardware-accelerated WPF Direct-Render primitives.
- 🌐 **Multi-Language Support:** Dynamic localization engine supporting English, Japanese, German, Spanish, French, and Italian.

---

## 🚀 Getting Started

### Prerequisites
- Windows 10 (1809+) or Windows 11 (x64)
- [.NET 8.0+ Desktop Runtime](https://dotnet.microsoft.com/download) *(Included automatically in the self-contained installer)*
- Administrator privileges (required for Windows Firewall API rules and TCP table inspection)

### Installation

1. Download the latest **`NetPulseShaper-v1.0.0-Setup-x64.exe`** from the [Releases](https://github.com/ghostrager1990/NetPulseShaper/releases) page.
2. Run the installer and launch the application.

---

## 🛠️ Building from Source

1. Clone the repository:
   ```bash
   git clone [https://github.com/ghostrager1990/NetPulseShaper.git](https://github.com/ghostrager1990/NetPulseShaper.git)
   cd NetPulseShaper