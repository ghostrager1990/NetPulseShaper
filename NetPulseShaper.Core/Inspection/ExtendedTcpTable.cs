using System;
using System.Collections.Generic;
using System.Net;
using System.Runtime.InteropServices;

namespace NetPulseShaper.Core.Inspection
{
    public static class ExtendedTcpTable
    {
        private const int AF_INET = 2;
        private const int AF_INET6 = 23;
        private const uint ERROR_INSUFFICIENT_BUFFER = 122;

        // Reusable unmanaged scratch buffer to avoid AllocHGlobal/FreeHGlobal churn every poll tick
        private static readonly object BufferLock = new();
        private static IntPtr _sharedBuffer = IntPtr.Zero;
        private static int _sharedBufferSize = 0;

        public enum TCP_TABLE_CLASS
        {
            TCP_TABLE_BASIC_LISTENER,
            TCP_TABLE_BASIC_CONNECTIONS,
            TCP_TABLE_BASIC_ALL,
            TCP_TABLE_OWNER_PID_LISTENER,
            TCP_TABLE_OWNER_PID_CONNECTIONS,
            TCP_TABLE_OWNER_PID_ALL,
            TCP_TABLE_OWNER_MODULE_LISTENER,
            TCP_TABLE_OWNER_MODULE_CONNECTIONS,
            TCP_TABLE_OWNER_MODULE_ALL
        }

        public enum UDP_TABLE_CLASS
        {
            UDP_TABLE_BASIC,
            UDP_TABLE_OWNER_PID,
            UDP_TABLE_OWNER_MODULE
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MIB_TCPROW_OWNER_PID
        {
            public uint dwState;
            public uint dwLocalAddr;
            public uint dwLocalPort;
            public uint dwRemoteAddr;
            public uint dwRemotePort;
            public uint dwOwningPid;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MIB_TCP6ROW_OWNER_PID
        {
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)]
            public byte[] ucLocalAddr;
            public uint dwLocalScopeId;
            public uint dwLocalPort;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)]
            public byte[] ucRemoteAddr;
            public uint dwRemoteScopeId;
            public uint dwRemotePort;
            public uint dwState;
            public uint dwOwningPid;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MIB_UDPROW_OWNER_PID
        {
            public uint dwLocalAddr;
            public uint dwLocalPort;
            public uint dwOwningPid;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MIB_UDP6ROW_OWNER_PID
        {
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)]
            public byte[] ucLocalAddr;
            public uint dwLocalScopeId;
            public uint dwLocalPort;
            public uint dwOwningPid;
        }

        [DllImport("iphlpapi.dll", SetLastError = true)]
        private static extern uint GetExtendedTcpTable(
            IntPtr pTcpTable,
            ref int pdwSize,
            bool bOrder,
            int ulAf,
            TCP_TABLE_CLASS tableClass,
            uint reserved);

        [DllImport("iphlpapi.dll", SetLastError = true)]
        private static extern uint GetExtendedUdpTable(
            IntPtr pUdpTable,
            ref int pdwSize,
            bool bOrder,
            int ulAf,
            UDP_TABLE_CLASS tableClass,
            uint reserved);

        private static IntPtr EnsureBuffer(int requiredSize)
        {
            if (requiredSize <= _sharedBufferSize && _sharedBuffer != IntPtr.Zero)
            {
                return _sharedBuffer;
            }

            if (_sharedBuffer != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(_sharedBuffer);
            }

            // Round up to reduce reallocations on slight socket growth
            _sharedBufferSize = Math.Max(requiredSize + 4096, 16384);
            _sharedBuffer = Marshal.AllocHGlobal(_sharedBufferSize);
            return _sharedBuffer;
        }

        public static Dictionary<int, uint> GetActivePortToPidMap()
        {
            var map = new Dictionary<int, uint>();

            lock (BufferLock)
            {
                PopulateTcpPorts(map, AF_INET);
                PopulateTcpPorts(map, AF_INET6);
                PopulateUdpPorts(map, AF_INET);
                PopulateUdpPorts(map, AF_INET6);
            }

            return map;
        }

        private static void PopulateTcpPorts(Dictionary<int, uint> map, int addressFamily)
        {
            int bufferSize = 0;
            int rowSize = addressFamily == AF_INET
                ? Marshal.SizeOf<MIB_TCPROW_OWNER_PID>()
                : Marshal.SizeOf<MIB_TCP6ROW_OWNER_PID>();

            for (int attempt = 0; attempt < 3; attempt++)
            {
                GetExtendedTcpTable(IntPtr.Zero, ref bufferSize, true, addressFamily, TCP_TABLE_CLASS.TCP_TABLE_OWNER_PID_ALL, 0);
                if (bufferSize <= 0) return;

                IntPtr ptr = EnsureBuffer(bufferSize);
                uint status = GetExtendedTcpTable(ptr, ref bufferSize, true, addressFamily, TCP_TABLE_CLASS.TCP_TABLE_OWNER_PID_ALL, 0);
                if (status == 0)
                {
                    int numEntries = Marshal.ReadInt32(ptr);
                    IntPtr rowPtr = IntPtr.Add(ptr, 4);

                    for (int i = 0; i < numEntries; i++)
                    {
                        if (addressFamily == AF_INET)
                        {
                            var row = Marshal.PtrToStructure<MIB_TCPROW_OWNER_PID>(rowPtr);
                            int localPort = (ushort)IPAddress.NetworkToHostOrder((short)row.dwLocalPort);
                            map[localPort] = row.dwOwningPid;
                        }
                        else
                        {
                            var row = Marshal.PtrToStructure<MIB_TCP6ROW_OWNER_PID>(rowPtr);
                            int localPort = (ushort)IPAddress.NetworkToHostOrder((short)row.dwLocalPort);
                            map[localPort] = row.dwOwningPid;
                        }
                        rowPtr = IntPtr.Add(rowPtr, rowSize);
                    }
                    return;
                }

                if (status != ERROR_INSUFFICIENT_BUFFER) return;
            }
        }

        private static void PopulateUdpPorts(Dictionary<int, uint> map, int addressFamily)
        {
            int bufferSize = 0;
            int rowSize = addressFamily == AF_INET
                ? Marshal.SizeOf<MIB_UDPROW_OWNER_PID>()
                : Marshal.SizeOf<MIB_UDP6ROW_OWNER_PID>();

            for (int attempt = 0; attempt < 3; attempt++)
            {
                GetExtendedUdpTable(IntPtr.Zero, ref bufferSize, true, addressFamily, UDP_TABLE_CLASS.UDP_TABLE_OWNER_PID, 0);
                if (bufferSize <= 0) return;

                IntPtr ptr = EnsureBuffer(bufferSize);
                uint status = GetExtendedUdpTable(ptr, ref bufferSize, true, addressFamily, UDP_TABLE_CLASS.UDP_TABLE_OWNER_PID, 0);
                if (status == 0)
                {
                    int numEntries = Marshal.ReadInt32(ptr);
                    IntPtr rowPtr = IntPtr.Add(ptr, 4);

                    for (int i = 0; i < numEntries; i++)
                    {
                        if (addressFamily == AF_INET)
                        {
                            var row = Marshal.PtrToStructure<MIB_UDPROW_OWNER_PID>(rowPtr);
                            int localPort = (ushort)IPAddress.NetworkToHostOrder((short)row.dwLocalPort);
                            map[localPort] = row.dwOwningPid;
                        }
                        else
                        {
                            var row = Marshal.PtrToStructure<MIB_UDP6ROW_OWNER_PID>(rowPtr);
                            int localPort = (ushort)IPAddress.NetworkToHostOrder((short)row.dwLocalPort);
                            map[localPort] = row.dwOwningPid;
                        }
                        rowPtr = IntPtr.Add(rowPtr, rowSize);
                    }
                    return;
                }

                if (status != ERROR_INSUFFICIENT_BUFFER) return;
            }
        }

        public static Dictionary<uint, string> GetActivePidToRemoteIpMap()
        {
            var map = new Dictionary<uint, string>();

            lock (BufferLock)
            {
                // IPv4 remote connections
                int bufferSize = 0;
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    GetExtendedTcpTable(IntPtr.Zero, ref bufferSize, true, AF_INET, TCP_TABLE_CLASS.TCP_TABLE_OWNER_PID_ALL, 0);
                    if (bufferSize <= 0) break;

                    IntPtr ptr = EnsureBuffer(bufferSize);
                    uint status = GetExtendedTcpTable(ptr, ref bufferSize, true, AF_INET, TCP_TABLE_CLASS.TCP_TABLE_OWNER_PID_ALL, 0);
                    if (status == 0)
                    {
                        int numEntries = Marshal.ReadInt32(ptr);
                        IntPtr rowPtr = IntPtr.Add(ptr, 4);
                        int rowSize = Marshal.SizeOf<MIB_TCPROW_OWNER_PID>();

                        for (int i = 0; i < numEntries; i++)
                        {
                            var row = Marshal.PtrToStructure<MIB_TCPROW_OWNER_PID>(rowPtr);
                            var remoteIp = new IPAddress(row.dwRemoteAddr).ToString();

                            if (!remoteIp.StartsWith("127.") &&
                                !remoteIp.StartsWith("0.") &&
                                !remoteIp.StartsWith("192.168.") &&
                                !remoteIp.StartsWith("10.") &&
                                remoteIp != "255.255.255.255")
                            {
                                map[row.dwOwningPid] = remoteIp;
                            }
                            rowPtr = IntPtr.Add(rowPtr, rowSize);
                        }
                        break;
                    }
                    if (status != ERROR_INSUFFICIENT_BUFFER) break;
                }

                // IPv6 remote connections (only for PIDs without an IPv4 entry yet)
                bufferSize = 0;
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    GetExtendedTcpTable(IntPtr.Zero, ref bufferSize, true, AF_INET6, TCP_TABLE_CLASS.TCP_TABLE_OWNER_PID_ALL, 0);
                    if (bufferSize <= 0) break;

                    IntPtr ptr = EnsureBuffer(bufferSize);
                    uint status = GetExtendedTcpTable(ptr, ref bufferSize, true, AF_INET6, TCP_TABLE_CLASS.TCP_TABLE_OWNER_PID_ALL, 0);
                    if (status == 0)
                    {
                        int numEntries = Marshal.ReadInt32(ptr);
                        IntPtr rowPtr = IntPtr.Add(ptr, 4);
                        int rowSize = Marshal.SizeOf<MIB_TCP6ROW_OWNER_PID>();

                        for (int i = 0; i < numEntries; i++)
                        {
                            var row = Marshal.PtrToStructure<MIB_TCP6ROW_OWNER_PID>(rowPtr);
                            if (!map.ContainsKey(row.dwOwningPid) && row.ucRemoteAddr != null)
                            {
                                var ip = new IPAddress(row.ucRemoteAddr);
                                if (!IPAddress.IsLoopback(ip) && !ip.Equals(IPAddress.IPv6Any) && !ip.IsIPv6LinkLocal && !ip.IsIPv6SiteLocal)
                                {
                                    map[row.dwOwningPid] = ip.ToString();
                                }
                            }
                            rowPtr = IntPtr.Add(rowPtr, rowSize);
                        }
                        break;
                    }
                    if (status != ERROR_INSUFFICIENT_BUFFER) break;
                }
            }

            return map;
        }
    }
}
