# NetPulseShaper

![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%7C%2011%20(x64)-0078D6?style=flat-square&logo=windows)
![Framework](https://img.shields.io/badge/.NET%20Runtime-.NET%2010%20WPF-512BD4?style=flat-square&logo=dotnet)
![License](https://img.shields.io/badge/License-MIT-F5A623?style=flat-square)
[![Release](https://img.shields.io/github/v/release/ghostrager1990/NetPulseShaper?style=flat-square&color=00B4D8&label=release)](https://github.com/ghostrager1990/NetPulseShaper/releases/latest)

A lightweight, hardware-accelerated Windows network monitoring, traffic shaping, and application firewall utility with real-time per-process socket inspection, global Route Radar telemetry, and WFP driver integration.

---

## ✨ Features

- **Real-Time Traffic Inspection:** Live download/upload speed tracking and sparkline telemetry for every active Windows process.
- **One-Click Firewall Rule Control:** Block or restore internet access per application instantly via the Windows Firewall engine.
- **Interactive Route Radar:** Real-time GeoJSON-powered vector map visualizing external network hops, remote autonomous systems (AS), and calculated fiber RTT latencies.
- **Aggregate Rolling Graph:** Configurable time-window bandwidth visualizer with smooth geometry rendering.
- **Lightweight & High-Performance:** Built with .NET and hardware-accelerated WPF Direct-Render primitives.
- **Multi-Language Support:** Dynamic runtime localization supporting English, German, Spanish, French, Italian, Japanese, Polish, Portuguese, Russian, and Simplified Chinese.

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
- Administrator privileges (required for Windows Filtering Platform rules and TCP socket table inspection)

### Installation
1. Download the latest **`NetPulseShaper_Setup_v1.0.0.exe`** from the [Releases](https://github.com/ghostrager1990/NetPulseShaper/releases) page.
2. Run the installer and launch **NetPulseShaper**.

---

## 🛠️ Credits & Attribution

NetPulseShaper is developed and maintained by **Stanorius** ([@ghostrager1990](https://github.com/ghostrager1990)).

This project is made possible through the following open-source projects and libraries:

* **[WPF-UI](https://github.com/lepoco/wpfui)** — Modern Fluent 2 UI components and design systems for WPF.
* **[WinDivert](https://reqrypt.org/windivert.html)** — User-mode packet capture and kernel-level network diversion for Windows.
* **[MaxMind GeoLite2 / IP2Location](https://dev.maxmind.com/geoip/geolite2-free-geolocation-data)** — IP geolocation lookups and ASN resolution datasets.
* **[Inno Setup](https://jrsoftware.org/isinfo.php)** — Packaging and deployment installer automation engine.

---

## 📄 License

This project is licensed under the [MIT License](LICENSE) — see the LICENSE file for details.
