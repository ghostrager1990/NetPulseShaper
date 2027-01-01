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
        private IntPtr _sniffHandle = IntPtr.Zero;
        private CancellationTokenSource? _cts;
        private Task? _portTrackerTask;

        private volatile Dictionary<ushort, string> _portToAppCache = new();

        public ConcurrentDictionary<string, long> CumulativeDownBytes { get; } = new(StringComparer.OrdinalIgnoreCase);
        public ConcurrentDictionary<string, long> CumulativeUpBytes { get; } = new(StringComparer.OrdinalIgnoreCase);

        public bool IsRunning => _sniffHandle != IntPtr.Zero && _sniffHandle != new IntPtr(-1);

        public void Start()
        {
            if (IsRunning) return;

            // Open WinDivert purely in 100% passive Sniff Mode (WINDIVERT_FLAG_SNIFF = 1)
            // It never intercepts, drops, or alters live OS packets.
            const ulong flagSniff = 1;
            _sniffHandle = WinDivertNative.WinDivertOpen("true and !loopback", WinDivertLayer.Network, 0, flagSniff);

            if (_sniffHandle == new IntPtr(-1) || _sniffHandle == IntPtr.Zero)
            {
                int error = Marshal.GetLastWin32Error();
                throw new InvalidOperationException($"WinDivertOpen failed with error code: {error}. Run as Administrator.");
            }

            _cts = new CancellationTokenSource();

            _portTrackerTask = Task.Run(() => PortTrackingLoop(_cts.Token));

            var snifferThread = new Thread(() => SniffLoop(_cts.Token))
            {
                IsBackground = true,
                Priority = ThreadPriority.BelowNormal,
                Name = "NetPulseShaper.Sniffer"
            };
            snifferThread.Start();
        }

        public void Stop()
        {
            try
            {
                _cts?.Cancel();
                if (_sniffHandle != IntPtr.Zero && _sniffHandle != new IntPtr(-1))
                {
                    WinDivertNative.WinDivertClose(_sniffHandle);
                    _sniffHandle = IntPtr.Zero;
                }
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
                    var pids = portToPid.Values.Distinct().Where(p => p > 0).ToList();

                    var pidToExe = new Dictionary<uint, string>();
                    foreach (var pid in pids)
                    {
                        try
                        {
                            using var proc = Process.GetProcessById((int)pid);
                            pidToExe[pid] = NormalizeName(proc.ProcessName);
                        }
                        catch
                        {
                            pidToExe[pid] = string.Empty;
                        }
                    }

                    var newMap = new Dictionary<ushort, string>();
                    foreach (var kvp in portToPid)
                    {
                        if (pidToExe.TryGetValue(kvp.Value, out var exe) && !string.IsNullOrEmpty(exe))
                        {
                            newMap[(ushort)kvp.Key] = exe;
                        }
                    }

                    _portToAppCache = newMap;
                }
                catch { }

                Thread.Sleep(250);
            }
        }

        private void SniffLoop(CancellationToken token)
        {
            byte[] packet = new byte[65535];
            WinDivertAddress addr = new();
            uint readLen = 0;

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
                    continue;
                }

                if (TryExtractPorts(packet, readLen, out ushort srcPort, out ushort dstPort))
                {
                    var portMap = _portToAppCache;

                    // Outbound / Upload
                    if (portMap.TryGetValue(srcPort, out var outApp) && !string.IsNullOrEmpty(outApp))
                    {
                        CumulativeUpBytes.AddOrUpdate(outApp, readLen, (_, old) => old + readLen);
                    }

                    // Inbound / Download
                    if (portMap.TryGetValue(dstPort, out var inApp) && !string.IsNullOrEmpty(inApp))
                    {
                        CumulativeDownBytes.AddOrUpdate(inApp, readLen, (_, old) => old + readLen);
                    }
                }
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
                if (length < ipHeaderLen + 4) return false;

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
            _cts?.Dispose();
            GC.SuppressFinalize(this);
        }
    }
}