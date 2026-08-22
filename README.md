# NetPulseShaper

![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%7C%2011%20(x64)-0078D6?style=flat-square&logo=windows)
![Framework](https://img.shields.io/badge/.NET%20Runtime-.NET%2010%20WPF-512BD4?style=flat-square&logo=dotnet)
![License](https://img.shields.io/badge/License-MIT-F5A623?style=flat-square)
[![Release](https://img.shields.io/github/v/release/ghostrager1990/NetPulseShaper?style=flat-square&color=00B4D8&label=release)](https://github.com/ghostrager1990/NetPulseShaper/releases/latest)

A lightweight, hardware-accelerated Windows network monitoring, traffic shaping, and application firewall utility with real-time per-process socket inspection, global Route Radar telemetry, and WFP driver integration.

---

## ✨ Features
...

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

## 📸 Interface Preview

### Network Monitor & Process Inspection
Real-time per-process socket inspection, bidirectional transfer speeds, and traffic sparklines.
![Network Monitor](docs/images/network_monitor.png)

### Route Radar & Geo-Routing Telemetry
Endpoint geographic tracking, real-time hop discovery, and latency measurement over a dark vector map.
![Route Radar](docs/images/route_radar.png)

### Settings & Firewall Management
Startup behavior toggles, system tray configuration, and runtime localization switching.
![Settings & Options](docs/images/options.png)

---

## 🚀 Getting Started

### Prerequisites
- Windows 10 (1809+) or Windows 11 (x64)
- [.NET 8.0+ Desktop Runtime](https://dotnet.microsoft.com/download) *(Included automatically in the self-contained installer)*
- Administrator privileges (required for Windows Firewall API rules and TCP table inspection)

### Installation

1. Download the latest **`NetPulseShaper_Setup_v1.0.0.exe`** from the [Releases](https://github.com/ghostrager1990/NetPulseShaper/releases) page.
2. Run the installer and launch the application.

---

## 🛠️ Building from Source

1. Clone the repository:
   ```bash
   git clone [https://github.com/ghostrager1990/NetPulseShaper.git](https://github.com/ghostrager1990/NetPulseShaper.git)
   cd NetPulseShaper
