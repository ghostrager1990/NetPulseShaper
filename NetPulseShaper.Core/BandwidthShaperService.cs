using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using NetPulseShaper.Core.Inspection;

namespace NetPulseShaper.Core
{
    public class BandwidthShaperService : IDisposable
    {
        private const int ERROR_FILE_NOT_FOUND = 2;
        private const int ERROR_INVALID_HANDLE = 6;
        private const int ERROR_OPERATION_ABORTED = 995;

        private readonly object _lifecycleLock = new();
        private IntPtr _sniffHandle = IntPtr.Zero;
        private CancellationTokenSource? _cts;
        private Task? _portTrackerTask;
        private Thread? _snifferThread;

        private volatile Dictionary<ushort, string> _portToAppCache = new();
        private readonly Dictionary<uint, string> _pidToExeCache = new();

        public ConcurrentDictionary<string, long> CumulativeDownBytes { get; } = new(StringComparer.OrdinalIgnoreCase);
        public ConcurrentDictionary<string, long> CumulativeUpBytes { get; } = new(StringComparer.OrdinalIgnoreCase);

        public bool IsRunning => _sniffHandle != IntPtr.Zero && _sniffHandle != new IntPtr(-1);
        public string LastError { get; private set; } = string.Empty;

        public void Start()
        {
            lock (_lifecycleLock)
            {
                if (IsRunning) return;
                LastError = string.Empty;

                string baseDir = AppContext.BaseDirectory;
                string dllPath = Path.Combine(baseDir, "WinDivert.dll");
                string sysPath = Path.Combine(baseDir, "WinDivert64.sys");
                if (!File.Exists(dllPath) || !File.Exists(sysPath))
                {
                    LastError = "WinDivert.dll / WinDivert64.sys not found beside NetPulseShaper.exe. Extract all 3 files from the zip.";
                    throw new FileNotFoundException(LastError);
                }

                // Ensure WinDivert.dll is loaded from AppContext.BaseDirectory right beside WinDivert64.sys
                // (never from a temp single-file extraction folder where WinDivert64.sys is missing).
                try
                {
                    NativeLibrary.TryLoad(dllPath, out _);
                }
                catch { }

                // Open WinDivert purely in 100% passive Sniff Mode (WINDIVERT_FLAG_SNIFF = 1)
                // It never intercepts, drops, or alters live OS packets.
                const ulong flagSniff = 1;
                _sniffHandle = WinDivertNative.WinDivertOpen("true and !loopback", WinDivertLayer.Network, 0, flagSniff);

                // Self-heal stale WinDivert service registration (e.g. after moving the folder or upgrading from an older build)
                if (_sniffHandle == new IntPtr(-1) || _sniffHandle == IntPtr.Zero)
                {
                    int firstError = Marshal.GetLastWin32Error();
                    if (firstError == ERROR_FILE_NOT_FOUND)
                    {
                        TryDeleteStaleWinDivertService();
                        _sniffHandle = WinDivertNative.WinDivertOpen("true and !loopback", WinDivertLayer.Network, 0, flagSniff);
                    }
                }

                if (_sniffHandle == new IntPtr(-1) || _sniffHandle == IntPtr.Zero)
                {
                    int error = Marshal.GetLastWin32Error();
                    _sniffHandle = IntPtr.Zero;
                    LastError = $"WinDivertOpen failed (Win32 error {error}). Run as Administrator and ensure WinDivert64.sys is not blocked.";
                    throw new InvalidOperationException(LastError);
                }

                _cts?.Dispose();
                _cts = new CancellationTokenSource();

                CancellationToken token = _cts.Token;
                _portTrackerTask = Task.Run(() => PortTrackingLoop(token));

                _snifferThread = new Thread(() => SniffLoop(token))
                {
                    IsBackground = true,
                    Priority = ThreadPriority.BelowNormal,
                    Name = "NetPulseShaper.Sniffer"
                };
                _snifferThread.Start();
            }
        }

        public void Stop()
        {
            Thread? threadToJoin;
            CancellationTokenSource? ctsToCancel;

            lock (_lifecycleLock)
            {
                ctsToCancel = _cts;
                _cts = null;
                threadToJoin = _snifferThread;
                _snifferThread = null;

                try { ctsToCancel?.Cancel(); } catch { }

                IntPtr handle = Interlocked.Exchange(ref _sniffHandle, IntPtr.Zero);
                if (handle != IntPtr.Zero && handle != new IntPtr(-1))
                {
                    try { WinDivertNative.WinDivertClose(handle); } catch { }
                }
            }

            try
            {
                if (threadToJoin != null && threadToJoin.IsAlive && threadToJoin != Thread.CurrentThread)
                {
                    threadToJoin.Join(1000);
                }
            }
            catch { }

            try { ctsToCancel?.Dispose(); } catch { }
        }

        private static void TryDeleteStaleWinDivertService()
        {
            try
            {
                using var stopProc = Process.Start(new ProcessStartInfo
                {
                    FileName = "sc.exe",
                    Arguments = "stop WinDivert",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                });
                stopProc?.WaitForExit(3000);

                using var deleteProc = Process.Start(new ProcessStartInfo
                {
                    FileName = "sc.exe",
                    Arguments = "delete WinDivert",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                });
                deleteProc?.WaitForExit(3000);
            }
            catch { }
        }

        private static string NormalizeName(string raw)
        {
            return Path.GetFileNameWithoutExtension(raw).Trim().ToLowerInvariant();
        }

        private void PortTrackingLoop(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    var portToPid = ExtendedTcpTable.GetActivePortToPidMap();
                    var activePids = new HashSet<uint>(portToPid.Values);

                    // Prune exited PIDs so cache stays bounded
                    if (_pidToExeCache.Count > 256)
                    {
                        var stalePids = _pidToExeCache.Keys.Where(pid => !activePids.Contains(pid)).ToList();
                        foreach (var stale in stalePids)
                        {
                            _pidToExeCache.Remove(stale);
                        }
                    }

                    // Resolve only newly seen PIDs instead of opening handles for every process every tick
                    foreach (var pid in activePids)
                    {
                        if (pid == 0 || _pidToExeCache.ContainsKey(pid)) continue;

                        try
                        {
                            using var proc = Process.GetProcessById((int)pid);
                            _pidToExeCache[pid] = NormalizeName(proc.ProcessName);
                        }
                        catch
                        {
                            _pidToExeCache[pid] = string.Empty;
                        }
                    }

                    var newMap = new Dictionary<ushort, string>(portToPid.Count);
                    foreach (var kvp in portToPid)
                    {
                        if (_pidToExeCache.TryGetValue(kvp.Value, out var exe) && !string.IsNullOrEmpty(exe))
                        {
                            newMap[(ushort)kvp.Key] = exe;
                        }
                    }

                    _portToAppCache = newMap;
                }
                catch { }

                try
                {
                    if (token.WaitHandle.WaitOne(500)) break;
                }
                catch
                {
                    break;
                }
            }
        }

        private void SniffLoop(CancellationToken token)
        {
            byte[] packet = new byte[65535];
            WinDivertAddress addr = new();
            uint readLen = 0;

            // Batch packet byte counters locally to eliminate ConcurrentDictionary contention on the hot path
            var pendingDown = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            var pendingUp = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            long lastFlushTick = Environment.TickCount64;

            while (!token.IsCancellationRequested)
            {
                IntPtr handle = _sniffHandle;
                if (handle == IntPtr.Zero || handle == new IntPtr(-1))
                {
                    break;
                }

                if (!WinDivertNative.WinDivertRecv(handle, packet, (uint)packet.Length, ref readLen, ref addr))
                {
                    if (token.IsCancellationRequested) break;
                    int err = Marshal.GetLastWin32Error();
                    if (err == ERROR_INVALID_HANDLE || err == ERROR_OPERATION_ABORTED) break;
                    Thread.Sleep(5);
                    continue;
                }

                if (TryExtractPorts(packet, readLen, out ushort srcPort, out ushort dstPort))
                {
                    var portMap = _portToAppCache;

                    // Outbound / Upload
                    if (portMap.TryGetValue(srcPort, out var outApp) && !string.IsNullOrEmpty(outApp))
                    {
                        pendingUp[outApp] = pendingUp.TryGetValue(outApp, out long curUp) ? curUp + readLen : readLen;
                    }

                    // Inbound / Download
                    if (portMap.TryGetValue(dstPort, out var inApp) && !string.IsNullOrEmpty(inApp))
                    {
                        pendingDown[inApp] = pendingDown.TryGetValue(inApp, out long curDown) ? curDown + readLen : readLen;
                    }
                }

                long now = Environment.TickCount64;
                if (now - lastFlushTick >= 200)
                {
                    FlushAccumulators(pendingDown, pendingUp);
                    lastFlushTick = now;
                }
            }

            FlushAccumulators(pendingDown, pendingUp);
        }

        private void FlushAccumulators(Dictionary<string, long> pendingDown, Dictionary<string, long> pendingUp)
        {
            if (pendingDown.Count > 0)
            {
                foreach (var kvp in pendingDown)
                {
                    CumulativeDownBytes.AddOrUpdate(kvp.Key, kvp.Value, (_, old) => old + kvp.Value);
                }
                pendingDown.Clear();
            }

            if (pendingUp.Count > 0)
            {
                foreach (var kvp in pendingUp)
                {
                    CumulativeUpBytes.AddOrUpdate(kvp.Key, kvp.Value, (_, old) => old + kvp.Value);
                }
                pendingUp.Clear();
            }
        }

        private static bool TryExtractPorts(byte[] packet, uint length, out ushort srcPort, out ushort dstPort)
        {
            srcPort = 0;
            dstPort = 0;
            if (length < 20) return false;

            byte version = (byte)(packet[0] >> 4);
            if (version == 4) // IPv4
            {
                int ipHeaderLen = (packet[0] & 0x0F) * 4;
                if (ipHeaderLen < 20 || length < ipHeaderLen + 4) return false;

                byte protocol = packet[9];
                if (protocol == 6 || protocol == 17) // TCP or UDP
                {
                    srcPort = (ushort)((packet[ipHeaderLen] << 8) | packet[ipHeaderLen + 1]);
                    dstPort = (ushort)((packet[ipHeaderLen + 2] << 8) | packet[ipHeaderLen + 3]);
                    return true;
                }
            }
            else if (version == 6) // IPv6
            {
                if (length < 44) return false;
                byte nextHeader = packet[6];
                if (nextHeader == 6 || nextHeader == 17)
                {
                    srcPort = (ushort)((packet[40] << 8) | packet[41]);
                    dstPort = (ushort)((packet[42] << 8) | packet[43]);
                    return true;
                }
            }

            return false;
        }

        public void Dispose()
        {
            Stop();
            TryDeleteStaleWinDivertService();
            GC.SuppressFinalize(this);
        }
    }
}
