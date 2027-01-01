using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace NetPulseShaper.Core.Inspection
{
    public static class ExtendedTcpTable
    {
        private const int AF_INET = 2;
        private const uint ERROR_INSUFFICIENT_BUFFER = 122;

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
        public struct MIB_UDPROW_OWNER_PID
        {
            public uint dwLocalAddr;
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

        public static Dictionary<int, uint> GetActivePortToPidMap()
        {
            var map = new Dictionary<int, uint>();
            int bufferSize = 0;

            for (int attempt = 0; attempt < 3; attempt++)
            {
                uint status = GetExtendedTcpTable(IntPtr.Zero, ref bufferSize, true, AF_INET, TCP_TABLE_CLASS.TCP_TABLE_OWNER_PID_ALL, 0);
                if (bufferSize <= 0) break;

                IntPtr tcpTablePtr = Marshal.AllocHGlobal(bufferSize);
                try
                {
                    status = GetExtendedTcpTable(tcpTablePtr, ref bufferSize, true, AF_INET, TCP_TABLE_CLASS.TCP_TABLE_OWNER_PID_ALL, 0);
                    if (status == 0)
                    {
                        int numEntries = Marshal.ReadInt32(tcpTablePtr);
                        IntPtr rowPtr = IntPtr.Add(tcpTablePtr, 4);
                        int rowSize = Marshal.SizeOf<MIB_TCPROW_OWNER_PID>();

                        for (int i = 0; i < numEntries; i++)
                        {
                            var row = Marshal.PtrToStructure<MIB_TCPROW_OWNER_PID>(rowPtr);
                            int localPort = (ushort)IPAddress.NetworkToHostOrder((short)row.dwLocalPort);
                            map[localPort] = row.dwOwningPid;
                            rowPtr = IntPtr.Add(rowPtr, rowSize);
                        }
                        break;
                    }
                    if (status != ERROR_INSUFFICIENT_BUFFER) break;
                }
                finally
                {
                    Marshal.FreeHGlobal(tcpTablePtr);
                }
            }

            bufferSize = 0;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                uint status = GetExtendedUdpTable(IntPtr.Zero, ref bufferSize, true, AF_INET, UDP_TABLE_CLASS.UDP_TABLE_OWNER_PID, 0);
                if (bufferSize <= 0) break;

                IntPtr udpTablePtr = Marshal.AllocHGlobal(bufferSize);
                try
                {
                    status = GetExtendedUdpTable(udpTablePtr, ref bufferSize, true, AF_INET, UDP_TABLE_CLASS.UDP_TABLE_OWNER_PID, 0);
                    if (status == 0)
                    {
                        int numEntries = Marshal.ReadInt32(udpTablePtr);
                        IntPtr rowPtr = IntPtr.Add(udpTablePtr, 4);
                        int rowSize = Marshal.SizeOf<MIB_UDPROW_OWNER_PID>();

                        for (int i = 0; i < numEntries; i++)
                        {
                            var row = Marshal.PtrToStructure<MIB_UDPROW_OWNER_PID>(rowPtr);
                            int localPort = (ushort)IPAddress.NetworkToHostOrder((short)row.dwLocalPort);
                            map[localPort] = row.dwOwningPid;
                            rowPtr = IntPtr.Add(rowPtr, rowSize);
                        }
                        break;
                    }
                    if (status != ERROR_INSUFFICIENT_BUFFER) break;
                }
                finally
                {
                    Marshal.FreeHGlobal(udpTablePtr);
                }
            }

            return map;
        }

        public static Dictionary<uint, string> GetActivePidToRemoteIpMap()
        {
            var map = new Dictionary<uint, string>();
            int bufferSize = 0;

            GetExtendedTcpTable(IntPtr.Zero, ref bufferSize, true, AF_INET, TCP_TABLE_CLASS.TCP_TABLE_OWNER_PID_ALL, 0);
            IntPtr tcpTablePtr = Marshal.AllocHGlobal(bufferSize);

            try
            {
                if (GetExtendedTcpTable(tcpTablePtr, ref bufferSize, true, AF_INET, TCP_TABLE_CLASS.TCP_TABLE_OWNER_PID_ALL, 0) == 0)
                {
                    int numEntries = Marshal.ReadInt32(tcpTablePtr);
                    IntPtr rowPtr = IntPtr.Add(tcpTablePtr, 4);
                    int rowSize = Marshal.SizeOf<MIB_TCPROW_OWNER_PID>();

                    for (int i = 0; i < numEntries; i++)
                    {
                        var row = Marshal.PtrToStructure<MIB_TCPROW_OWNER_PID>(rowPtr);
                        var remoteIp = new IPAddress(row.dwRemoteAddr).ToString();

                        // Ignore broadcast, localhost, internal subnets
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
                }
            }
            finally
            {
                Marshal.FreeHGlobal(tcpTablePtr);
            }

            return map;
        }
    }
}