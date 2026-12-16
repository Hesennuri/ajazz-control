using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace Ajazz
{
    // =====================================================================
    //  Win32 HID layer
    // =====================================================================
    static class Native
    {
        public const uint DIGCF_PRESENT = 0x02;
        public const uint DIGCF_DEVICEINTERFACE = 0x10;
        public const uint GENERIC_READ = 0x80000000;
        public const uint GENERIC_WRITE = 0x40000000;
        public const uint FILE_SHARE_READ = 0x01;
        public const uint FILE_SHARE_WRITE = 0x02;
        public const uint OPEN_EXISTING = 3;
        public const uint FILE_FLAG_OVERLAPPED = 0x40000000;

        [StructLayout(LayoutKind.Sequential)]
        public struct SP_DEVICE_INTERFACE_DATA
        {
            public int cbSize;
            public Guid InterfaceClassGuid;
            public int Flags;
            public IntPtr Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct HIDD_ATTRIBUTES
        {
            public int Size;
            public ushort VendorID;
            public ushort ProductID;
            public ushort VersionNumber;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct HIDP_CAPS
        {
            public ushort Usage;
            public ushort UsagePage;
            public ushort InputReportByteLength;
            public ushort OutputReportByteLength;
            public ushort FeatureReportByteLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)]
            public ushort[] Reserved;
            public ushort NumberLinkCollectionNodes;
            public ushort NumberInputButtonCaps;
            public ushort NumberInputValueCaps;
            public ushort NumberInputDataIndices;
            public ushort NumberOutputButtonCaps;
            public ushort NumberOutputValueCaps;
            public ushort NumberOutputDataIndices;
            public ushort NumberFeatureButtonCaps;
            public ushort NumberFeatureValueCaps;
            public ushort NumberFeatureDataIndices;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct OVERLAPPED
        {
            public IntPtr Internal;
            public IntPtr InternalHigh;
            public int Offset;
            public int OffsetHigh;
            public IntPtr hEvent;
        }

        [DllImport("hid.dll")] public static extern void HidD_GetHidGuid(out Guid guid);
        [DllImport("hid.dll", SetLastError = true)] public static extern bool HidD_GetAttributes(SafeFileHandle h, ref HIDD_ATTRIBUTES a);
        [DllImport("hid.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern bool HidD_GetManufacturerString(SafeFileHandle h, StringBuilder buf, int len);
        [DllImport("hid.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern bool HidD_GetProductString(SafeFileHandle h, StringBuilder buf, int len);
        [DllImport("hid.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern bool HidD_GetSerialNumberString(SafeFileHandle h, StringBuilder buf, int len);
        [DllImport("hid.dll", SetLastError = true)] public static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr pp);
        [DllImport("hid.dll", SetLastError = true)] public static extern bool HidD_FreePreparsedData(IntPtr pp);
        [DllImport("hid.dll")] public static extern int HidP_GetCaps(IntPtr pp, ref HIDP_CAPS caps);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr SetupDiGetClassDevs(ref Guid g, IntPtr enumerator, IntPtr hwnd, uint flags);
        [DllImport("setupapi.dll", SetLastError = true)]
        public static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr info, ref Guid g, int index, ref SP_DEVICE_INTERFACE_DATA data);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref SP_DEVICE_INTERFACE_DATA data, IntPtr detail, int detailSize, out int required, IntPtr info);
        [DllImport("setupapi.dll", SetLastError = true)]
        public static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern SafeFileHandle CreateFile(string path, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr tmpl);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool ReadFile(SafeFileHandle h, byte[] buf, int len, out int read, ref OVERLAPPED ov);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool WriteFile(SafeFileHandle h, byte[] buf, int len, out int written, IntPtr ov);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool GetOverlappedResult(SafeFileHandle h, ref OVERLAPPED ov, out int transferred, bool wait);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool CancelIo(SafeFileHandle h);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr CreateEvent(IntPtr sec, bool manual, bool initial, IntPtr name);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern uint WaitForSingleObject(IntPtr h, uint ms);
    }

    public class HidDeviceInfo
    {
        public string Path;
        public ushort Vid, Pid, Version;
        public string Manufacturer = "";
        public string Product = "";
        public string Serial = "";
        public ushort UsagePage, Usage;
        public int InLen, OutLen, FeatLen;

        public string Key { get { return string.Format("{0:X4}:{1:X4}", Vid, Pid); } }
        public string Id { get { return Key + ":" + UsagePage.ToString("X4"); } }
    }

    public static class HidApi
    {
        public static List<HidDeviceInfo> Enumerate()
        {
            var list = new List<HidDeviceInfo>();
            Guid hidGuid;
            Native.HidD_GetHidGuid(out hidGuid);
            IntPtr set = Native.SetupDiGetClassDevs(ref hidGuid, IntPtr.Zero, IntPtr.Zero,
                Native.DIGCF_PRESENT | Native.DIGCF_DEVICEINTERFACE);
            if (set == IntPtr.Zero || set == new IntPtr(-1)) return list;

            try
            {
                for (int i = 0; ; i++)
                {
                    var ifd = new Native.SP_DEVICE_INTERFACE_DATA();
                    ifd.cbSize = Marshal.SizeOf(ifd);
                    if (!Native.SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref hidGuid, i, ref ifd)) break;

                    int required;
                    Native.SetupDiGetDeviceInterfaceDetail(set, ref ifd, IntPtr.Zero, 0, out required, IntPtr.Zero);
                    if (required <= 0) continue;

                    IntPtr detail = Marshal.AllocHGlobal(required);
                    try
                    {
                        int cb = IntPtr.Size == 8 ? 8 : 6;
                        Marshal.WriteInt32(detail, cb);
                        if (!Native.SetupDiGetDeviceInterfaceDetail(set, ref ifd, detail, required, out required, IntPtr.Zero))
                            continue;
                        string path = Marshal.PtrToStringUni(new IntPtr(detail.ToInt64() + 4));

                        using (var h = Native.CreateFile(path, 0, Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE,
                                   IntPtr.Zero, Native.OPEN_EXISTING, 0, IntPtr.Zero))
                        {
                            if (h.IsInvalid) continue;
                            var info = new HidDeviceInfo();
                            info.Path = path;
                            var attr = new Native.HIDD_ATTRIBUTES();
                            attr.Size = Marshal.SizeOf(attr);
                            if (Native.HidD_GetAttributes(h, ref attr))
                            {
                                info.Vid = attr.VendorID;
                                info.Pid = attr.ProductID;
                                info.Version = attr.VersionNumber;
                            }
                            var sb = new StringBuilder(512);
                            if (Native.HidD_GetManufacturerString(h, sb, sb.Capacity * 2)) info.Manufacturer = sb.ToString();
                            sb.Clear();
                            if (Native.HidD_GetProductString(h, sb, sb.Capacity * 2)) info.Product = sb.ToString();
                            sb.Clear();
                            if (Native.HidD_GetSerialNumberString(h, sb, sb.Capacity * 2)) info.Serial = sb.ToString();

                            IntPtr pp;
                            if (Native.HidD_GetPreparsedData(h, out pp))
                            {
                                var caps = new Native.HIDP_CAPS();
                                if (Native.HidP_GetCaps(pp, ref caps) == 0x00110000)
                                {
                                    info.UsagePage = caps.UsagePage;
                                    info.Usage = caps.Usage;
                                    info.InLen = caps.InputReportByteLength;
                                    info.OutLen = caps.OutputReportByteLength;
                                    info.FeatLen = caps.FeatureReportByteLength;
                                }
                                Native.HidD_FreePreparsedData(pp);
                            }
                            list.Add(info);
                        }
                    }
                    finally { Marshal.FreeHGlobal(detail); }
                }
            }
            finally { Native.SetupDiDestroyDeviceInfoList(set); }
            return list;
        }
    }

    /// <summary>Open HID collection, send output reports, receive input reports on a background thread.</summary>
    public class HidConnection : IDisposable
    {
        readonly SafeFileHandle _read;
        readonly SafeFileHandle _write;
        Thread _thread;
        volatile bool _running;
        bool _writePrefixed = true;   // Windows hidclass wants the report-ID byte first
        bool _detected;
        readonly object _detectLock = new object();

        public readonly HidDeviceInfo Info;
        public int InputLength { get; private set; }
        public int OutputLength { get; private set; }

        public event Action<byte[]> Report;

        public HidConnection(HidDeviceInfo info)
        {
            Info = info;
            InputLength = Math.Max(info.InLen, 65);
            OutputLength = Math.Max(info.OutLen, 65);

            _read = Native.CreateFile(info.Path,
                Native.GENERIC_READ, Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE,
                IntPtr.Zero, Native.OPEN_EXISTING, Native.FILE_FLAG_OVERLAPPED, IntPtr.Zero);
            _write = Native.CreateFile(info.Path,
                Native.GENERIC_READ | Native.GENERIC_WRITE, Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE,
                IntPtr.Zero, Native.OPEN_EXISTING, 0, IntPtr.Zero);

            if (_read.IsInvalid || _write.IsInvalid)
                throw new InvalidOperationException("HID cihazı açıla bilmədi (err=" + Marshal.GetLastWin32Error() + ")");
        }

        public void Start()
        {
            if (_running) return;
            _running = true;
            _thread = new Thread(ReadLoop);
            _thread.IsBackground = true;
            _thread.Priority = ThreadPriority.AboveNormal;
            _thread.Start();
        }

        void ReadLoop()
        {
            var ov = new Native.OVERLAPPED();
            ov.hEvent = Native.CreateEvent(IntPtr.Zero, true, false, IntPtr.Zero);
            var buf = new byte[InputLength];
            int read = 0;

            try
            {
                while (_running)
                {
                    bool ok = Native.ReadFile(_read, buf, buf.Length, out read, ref ov);
                    if (!ok)
                    {
                        if (Marshal.GetLastWin32Error() != 997) { Thread.Sleep(5); continue; }
                        uint w = Native.WaitForSingleObject(ov.hEvent, 200);
                        if (w != 0)
                        {
                            Native.CancelIo(_read);
                            Native.GetOverlappedResult(_read, ref ov, out read, true);
                            continue;
                        }
                        if (!Native.GetOverlappedResult(_read, ref ov, out read, false)) continue;
                    }
                    if (read > 0 && _running)
                    {
                        var copy = new byte[read];
                        Array.Copy(buf, copy, read);
                        var handler = Report;
                        if (handler != null) { try { handler(copy); } catch { } }
                    }
                }
            }
            catch { }
            finally { Native.CloseHandle(ov.hEvent); }
        }

        /// <summary>Writes a payload (without report ID). Auto-detects whether the driver needs a 0x00 prefix.</summary>
        public bool Write(byte[] payload)
        {
            lock (_detectLock)
            {
                if (!_detected)
                {
                    // try the standard way first (prefix byte), fall back to raw
                    if (TryWrite(payload, true)) { _writePrefixed = true; _detected = true; return true; }
                    if (TryWrite(payload, false)) { _writePrefixed = false; _detected = true; return true; }
                    return false;
                }
                return TryWrite(payload, _writePrefixed);
            }
        }

        bool TryWrite(byte[] payload, bool prefix)
        {
            int len = payload.Length + (prefix ? 1 : 0);
            var buf = new byte[len];
            if (prefix) Array.Copy(payload, 0, buf, 1, payload.Length);
            else Array.Copy(payload, buf, payload.Length);
            int written;
            bool ok = Native.WriteFile(_write, buf, len, out written, IntPtr.Zero);
            if (!ok)
            {
                int err = Marshal.GetLastWin32Error();
                if (err == 87 && len != OutputLength)  // length mismatch -> retry with the exact report length
                {
                    var buf2 = new byte[OutputLength];
                    Array.Copy(buf, buf2, Math.Min(buf.Length, buf2.Length));
                    ok = Native.WriteFile(_write, buf2, OutputLength, out written, IntPtr.Zero);
                }
            }
            return ok;
        }

        public void Dispose()
        {
            _running = false;
            try { if (!_read.IsInvalid) Native.CancelIo(_read); } catch { }
            try { if (!_read.IsInvalid) _read.Close(); } catch { }
            try { if (!_write.IsInvalid) _write.Close(); } catch { }
        }
    }
}
