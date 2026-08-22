using System;
using System.Runtime.InteropServices;

namespace NetPulseShaper.Core
{
    public enum WinDivertLayer
    {
        Network = 0,
        NetworkForward = 1,
        Flow = 2,
        Socket = 3,
        Reflect = 4
    }

    [Flags]
    public enum WinDivertFlags : ulong
    {
        None = 0,
        Sniff = 1,
        Drop = 2,
        Fragments = 4,
        NoChecksum = 8
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct WinDivertAddress
    {
        public long Timestamp;
        public uint Layer;
        public uint Event;
        public uint Flags;
        public byte Direction;
        public byte Looped;
        public byte Impostor;
        public byte Pseudo;
        public byte Reserved1;
        public byte Reserved2;
        public uint IfIdx;
        public uint SubIfIdx;
    }

    public static class WinDivertNative
    {
        private const string DllName = "WinDivert.dll";

        [DllImport(DllName, SetLastError = true, EntryPoint = "WinDivertOpen")]
        public static extern IntPtr WinDivertOpen(
            [MarshalAs(UnmanagedType.LPStr)] string filter,
            WinDivertLayer layer,
            short priority,
            ulong flags);

        [DllImport(DllName, SetLastError = true, EntryPoint = "WinDivertRecv")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool WinDivertRecv(
            IntPtr handle,
            [Out] byte[] packet,
            uint packetLen,
            ref uint readLen,
            ref WinDivertAddress addr);

        [DllImport(DllName, SetLastError = true, EntryPoint = "WinDivertSend")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool WinDivertSend(
            IntPtr handle,
            [In] byte[] packet,
            uint packetLen,
            ref WinDivertAddress addr,
            out uint writeLen);

        [DllImport(DllName, SetLastError = true, EntryPoint = "WinDivertHelperCalcChecksums")]
        public static extern void WinDivertHelperCalcChecksums(
            [In, Out] byte[] packet,
            uint packetLen,
            ref WinDivertAddress addr,
            ulong flags);

        [DllImport(DllName, SetLastError = true, EntryPoint = "WinDivertClose")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool WinDivertClose(IntPtr handle);
    }
}