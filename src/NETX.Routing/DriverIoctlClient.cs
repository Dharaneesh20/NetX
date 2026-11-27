using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using NETX.Contracts.Models;

namespace NETX.Routing;

/// <summary>
/// Optional user-mode IOCTL client for the signed NETX.NetworkDriver kernel callout driver.
/// Used exclusively by NETX.Service (LocalSystem). Gracefully reports unavailable when
/// the signed kernel driver is not installed.
/// </summary>
public sealed unsafe class DriverIoctlClient : IDisposable
{
    private const string DevicePath = @"\\.\NetxNetworkDriver";
    private const uint GENERIC_WRITE = 0x40000000;
    private const uint OPEN_EXISTING = 3;

    // CTL_CODE(0x8000, 0x801, METHOD_BUFFERED=0, FILE_WRITE_ACCESS=2) = 0x8000A004
    private const uint IOCTL_NETX_SET_RULE = 0x8000A004;
    // CTL_CODE(0x8000, 0x802, METHOD_BUFFERED=0, FILE_WRITE_ACCESS=2) = 0x8000A008
    private const uint IOCTL_NETX_CLEAR_RULES = 0x8000A008;

    private SafeFileHandle? _handle;

    public bool IsDriverAvailable
    {
        get
        {
            if (_handle is { IsInvalid: false, IsClosed: false }) return true;
            _handle = CreateFileW(DevicePath, GENERIC_WRITE, 0, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
            if (_handle.IsInvalid)
            {
                _handle.Dispose();
                _handle = null;
                return false;
            }
            return true;
        }
    }

    public bool TrySyncRules(IReadOnlyList<RoutingRule> rules, IReadOnlyDictionary<Guid, (ulong Luid, IPAddress? Ipv4, IPAddress? Ipv6)> adapters)
    {
        if (!IsDriverAvailable || _handle is null) return false;

        if (!DeviceIoControl(_handle, IOCTL_NETX_CLEAR_RULES, IntPtr.Zero, 0, IntPtr.Zero, 0, out _, IntPtr.Zero))
            return false;

        foreach (var rule in rules)
        {
            if (rule.Action != RuleAction.Route || string.IsNullOrWhiteSpace(rule.ExecutablePath)) continue;
            if (!adapters.TryGetValue(rule.InterfaceGuid, out var info)) continue;

            var nativeRule = new NetxDriverRule
            {
                InterfaceLuid = info.Luid,
                HasIpv4 = (byte)(info.Ipv4 is { AddressFamily: AddressFamily.InterNetwork } ? 1 : 0),
                HasIpv6 = (byte)(info.Ipv6 is { AddressFamily: AddressFamily.InterNetworkV6 } ? 1 : 0),
                ProcessPathLength = (uint)Math.Min(rule.ExecutablePath.Length, 259)
            };

            if (info.Ipv4 is { AddressFamily: AddressFamily.InterNetwork })
            {
                var b = info.Ipv4.GetAddressBytes();
                nativeRule.LocalIpv4 = BitConverter.ToUInt32(b, 0);
            }
            if (info.Ipv6 is { AddressFamily: AddressFamily.InterNetworkV6 })
            {
                var b6 = info.Ipv6.GetAddressBytes();
                for (int i = 0; i < 16; i++) nativeRule.LocalIpv6[i] = b6[i];
            }

            var pathChars = rule.ExecutablePath.AsSpan(0, (int)nativeRule.ProcessPathLength);
            for (int i = 0; i < pathChars.Length; i++)
                nativeRule.ProcessPath[i] = pathChars[i];

            uint size = (uint)Marshal.SizeOf<NetxDriverRule>();
            if (!DeviceIoControl(_handle, IOCTL_NETX_SET_RULE, (IntPtr)(&nativeRule), size, IntPtr.Zero, 0, out _, IntPtr.Zero))
                return false;
        }

        return true;
    }

    public void ClearRules()
    {
        if (_handle is { IsInvalid: false, IsClosed: false })
        {
            DeviceIoControl(_handle, IOCTL_NETX_CLEAR_RULES, IntPtr.Zero, 0, IntPtr.Zero, 0, out _, IntPtr.Zero);
        }
    }

    public void Dispose()
    {
        _handle?.Dispose();
        _handle = null;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NetxDriverRule
    {
        public ulong InterfaceLuid;
        public uint LocalIpv4;
        public byte HasIpv4;
        public fixed byte LocalIpv6[16];
        public byte HasIpv6;
        public uint ProcessPathLength;
        public fixed char ProcessPath[260];
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(
        string lpFileName, uint dwDesiredAccess, uint dwShareMode,
        IntPtr lpSecurityAttributes, uint dwCreationDisposition,
        uint dwFlagsAndAttributes, IntPtr hTemplateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeviceIoControl(
        SafeFileHandle hDevice, uint dwIoControlCode,
        IntPtr lpInBuffer, uint nInBufferSize,
        IntPtr lpOutBuffer, uint nOutBufferSize,
        out uint lpBytesReturned, IntPtr lpOverlapped);
}
