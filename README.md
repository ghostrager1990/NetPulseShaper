<div align="center">

<img src="NetPulseShaper.UI/Assets/app_icon.png" alt="NetPulseShaper Logo" width="76">

# NetPulseShaper

**See every byte. Block any app. Map every route.**

A modern, lightweight Windows network monitor, per-app firewall & global Route Radar utility powered by WinDivert.

[![Release](https://img.shields.io/github/v/release/ghostrager1990/NetPulseShaper?color=00A4EF&style=flat-square&logo=github)](https://github.com/ghostrager1990/NetPulseShaper/releases)
[![CI](https://img.shields.io/github/actions/workflow/status/ghostrager1990/NetPulseShaper/build.yml?branch=main&style=flat-square&label=build)](https://github.com/ghostrager1990/NetPulseShaper/actions)
[![Platform](https://img.shields.io/badge/Windows-10%20%7C%2011%20x64-0078D6?style=flat-square&logo=windows)](https://microsoft.com)
[![.NET](https://img.shields.io/badge/.NET-10.0%20WPF-512BD4?style=flat-square&logo=dotnet)](https://dotnet.microsoft.com/)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue?style=flat-square)](LICENSE)

<br>

<img src="docs/images/network_monitor.png" alt="NetPulseShaper Live Network Monitor" width="880">

</div>

<details>
<summary><b>📸 More Screenshots (Route Radar & Options)</b></summary>
<br>
<p align="center">
  <img src="docs/images/route_radar.png" alt="NetPulseShaper Global Route Radar" width="49%">
  <img src="docs/images/options.png" alt="NetPulseShaper Options & Localization" width="49%">
</p>
</details>

---

## ⚡ Why NetPulseShaper?

Ever wonder what's silently chewing through your bandwidth or pinging servers across the globe?

**NetPulseShaper** combines **passive packet-level speed monitoring**, **one-click Windows Firewall control**, and a **global Route Radar map** in a sleek, low-overhead WPF app—**without slowing down or intercepting your live traffic**.

---

## ✨ Highlights

| Feature | What It Gives You |
| :--- | :--- |
| **📡 Passive WinDivert Sniffing** | Uses `WINDIVERT_FLAG_SNIFF` with batched per-thread counters & cached PID lookups—zero packet drops and ultra-low CPU overhead. |
| **🔥 One-Click App Firewall** | Block or unblock any running app's outbound access directly via Windows Firewall, plus reliable PowerShell wildcard rule cleanup. |
| **🌍 Global Route Radar** | Visualizes active remote connections on a dark world map with latency & autonomous system telemetry—auto-detecting your origin location. |
| **🌍 10 Built-In Languages** | Switch cleanly between English, Deutsch, Español, Français, Italiano, 日本語, Polski, Português, Русский, and 简体中文. |
| **🚀 Silent Elevated Startup** | Registers via Windows Task Scheduler (`/SC ONLOGON /RL HIGHEST`, with `HKCU\...\Run` fallback) to launch quietly into your tray. |
| **🔒 Built-In Safety** | Named `Mutex` single-instance guard, `ERROR_INSUFFICIENT_BUFFER` socket retries, clean icon & driver disposal on exit, and automated CI builds. |

---

## 🚀 Download & Run

Grab the latest release from **[Releases](https://github.com/ghostrager1990/NetPulseShaper/releases)**:

| Package | Best For |
| :--- | :--- |
| **`NetPulseShaper-v2.0.0-win-x64.zip`** | Standalone 3-file package — **no `.NET 10` runtime required** |
| **`NetPulseShaper-v2.0.0-win-x64-slim.zip`** | Compact build for systems that already have **.NET 10 Desktop Runtime** |

Each zip contains just **3 clean files**: `NetPulseShaper.exe`, `WinDivert.dll`, and `WinDivert64.sys`.

1. Extract all **3 files** into the same folder.
2. Run **`NetPulseShaper.exe`** (requests Administrator via manifest for WinDivert and Windows Firewall).

> [!NOTE]
> Keep `WinDivert.dll` and `WinDivert64.sys` in the same folder as `NetPulseShaper.exe`—Windows loads the `.sys` driver directly from disk.

> [!NOTE]
> **Windows SmartScreen / Antivirus warning?** Because this is a free, open-source solo project without a paid Authenticode certificate—and bundles the legitimate **WinDivert** kernel packet driver—Windows or AV tools may flag it on first launch. Click **More info → Run anyway** (or whitelist the folder). Every release zip is built transparently from this source code by GitHub Actions, and you can scan any file on [VirusTotal](https://www.virustotal.com/) or build from source yourself.

---

## 🛠️ Building from Source

```bash
git clone https://github.com/ghostrager1990/NetPulseShaper.git
cd NetPulseShaper

# Build
dotnet build NetPulseShaper.UI/NetPulseShaper.UI.csproj -c Release -p:Platform=x64

# Publish single-file win-x64 exe (plus WinDivert driver files)
dotnet publish NetPulseShaper.UI/NetPulseShaper.UI.csproj -c Release -r win-x64 --self-contained true \
  -p:Platform=x64 -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true \
  -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o ./publish/win-x64
```

**Tech Stack:** C# · .NET 10.0 (WPF) · [WPF-UI](https://github.com/lepoco/wpfui) · [WinDivert](https://reqrypt.org/windivert.html) · IP Helper API (`iphlpapi.dll`) · GitHub Actions

---

## 📄 License & Credits

* Licensed under the **[MIT License](LICENSE)**.
* **WinDivert:** Copyright © basil00 (LGPLv3 / GPLv2 dual-licensed).
* Developed by **Stanorius**.
