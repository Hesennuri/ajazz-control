using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;

namespace Ajazz
{
    /// <summary>
    /// Packet layer for the "driveall" HID protocol used by AJAZZ keyboards.
    ///
    ///   request : AA | cmd | len | addrLo | addrHi | 00 | lastFlag | 00 | data[0..]
    ///   response: 55 | cmd | len | addrLo | addrHi | 00 | lastFlag | 00 | data[0..]
    ///
    /// Big payloads are split into chunks of (reportSize - 8) bytes, each chunk carrying
    /// its own address; the last chunk has lastFlag = 1.
    /// </summary>
    public class DeviceLink : IDisposable
    {
        public const byte REQ_HEADER = 0xAA;
        public const byte RESP_HEADER = 0x55;
        const int HeaderCount = 8;

        readonly HidConnection _hid;
        public int ReportSize = 64;
        public bool Debug;
        public event Action<string> Log;

        readonly object _sync = new object();
        byte[] _pending;
        bool _waiting;
        byte _waitCmd;
        int _waitAddr;
        bool _checkAddr;

        public HidDeviceInfo Info { get { return _hid.Info; } }

        public DeviceLink(HidDeviceInfo info)
        {
            _hid = new HidConnection(info);
            _hid.Report += OnReport;
            _hid.Start();
            int outLen = Math.Max(info.OutLen, 65);
            ReportSize = outLen - 1;              // minus report-ID byte
            if (ReportSize < 8) ReportSize = 64;
        }

        void Emit(string s) { var h = Log; if (h != null) try { h(s); } catch { } }

        void OnReport(byte[] raw)
        {
            byte[] p = raw;
            // strip the report-ID byte if present
            if (p.Length > 1 && p[0] != RESP_HEADER && p[1] == RESP_HEADER)
            {
                var s = new byte[p.Length - 1];
                Array.Copy(p, 1, s, 0, s.Length);
                p = s;
            }
            if (p.Length < 8 || p[0] != RESP_HEADER) return;
            if (Debug) Emit("RX " + Hex(p));

            lock (_sync)
            {
                if (!_waiting) return;
                if (p[1] != _waitCmd) return;
                if (_checkAddr && (p[3] | (p[4] << 8)) != _waitAddr) return;
                _pending = p;
                Monitor.PulseAll(_sync);
            }
        }

        public static string Hex(byte[] b)
        {
            var sb = new StringBuilder(b.Length * 3);
            for (int i = 0; i < b.Length; i++) { sb.Append(b[i].ToString("X2")); sb.Append(' '); }
            return sb.ToString().TrimEnd();
        }

        byte[] BuildPacket(byte cmd, int len, int addr, byte[] data, int dataOffset, bool last)
        {
            var c = new byte[ReportSize];
            c[0] = REQ_HEADER;
            c[1] = cmd;
            c[2] = (byte)len;
            c[3] = (byte)(addr & 0xFF);
            c[4] = (byte)((addr >> 8) & 0xFF);
            c[5] = 0;
            c[6] = (byte)(last ? 1 : 0);
            c[7] = 0;
            if (data != null && len > 0)
            {
                int n = Math.Min(len, ReportSize - HeaderCount);
                n = Math.Min(n, data.Length - dataOffset);
                if (n > 0) Array.Copy(data, dataOffset, c, HeaderCount, n);
            }
            return c;
        }

        byte[] SendOne(byte[] packet, byte cmd, int addr, int timeoutMs, int retries)
        {
            for (int attempt = 0; attempt <= retries; attempt++)
            {
                lock (_sync)
                {
                    _pending = null;
                    _waiting = true;
                    _waitCmd = cmd;
                    _waitAddr = addr;
                    _checkAddr = false;
                }

                if (Debug) Emit("TX " + Hex(packet));
                bool ok = _hid.Write(packet);
                if (!ok) Emit("WriteFile uğursuz");

                lock (_sync)
                {
                    var until = DateTime.UtcNow.AddMilliseconds(timeoutMs);
                    while (_pending == null)
                    {
                        int left = (int)(until - DateTime.UtcNow).TotalMilliseconds;
                        if (left <= 0) break;
                        Monitor.Wait(_sync, left);
                    }
                    var got = _pending;
                    _waiting = false;
                    _pending = null;
                    if (got != null) return got;
                }
            }
            return null;
        }

        /// <summary>Sends a command (chunked if needed) and returns exactly contentSize bytes.</summary>
        public byte[] Request(byte cmd, int contentSize, byte[] data, int addrStart, int timeoutMs, int retries)
        {
            return Request(cmd, contentSize, data, addrStart, timeoutMs, retries, true);
        }

        /// <summary>
        /// Same as above, but lets the caller suppress the "last packet" flag on the
        /// final chunk — the vendor driver does that for the macro pointer table.
        /// </summary>
        public byte[] Request(byte cmd, int contentSize, byte[] data, int addrStart, int timeoutMs, int retries, bool lastFlag)
        {
            if (timeoutMs <= 0) timeoutMs = 1000;
            if (retries < 0) retries = 0;
            int b = ReportSize - HeaderCount;
            if (b <= 0) b = 56;
            int count = (int)Math.Ceiling((double)contentSize / b);
            if (count < 1) count = 1;

            var result = new byte[contentSize];

            for (int t = 0; t < count; t++)
            {
                int addr = addrStart + t * b;
                int remain = contentSize - t * b;
                int len = Math.Min(remain, b);
                bool last = (t == count - 1) && lastFlag;
                var pkt = BuildPacket(cmd, len, addr, data, t * b, last);
                var resp = SendOne(pkt, cmd, addr, timeoutMs, retries);
                if (resp == null)
                    throw new TimeoutException("Cihaz cavab vermədi (cmd=0x" + cmd.ToString("X2") + ", addr=" + addr + ")");

                int avail = Math.Min(len, resp.Length - HeaderCount);
                if (avail > 0) Array.Copy(resp, HeaderCount, result, t * b, avail);
            }
            return result;
        }

        public byte[] Request(byte cmd, int contentSize) { return Request(cmd, contentSize, null, 0, 1000, 2); }

        /// <summary>
        /// Streams a chunked write without waiting for each chunk's ACK. Used by the
        /// LED animator: waiting for a round trip per 56 bytes caps the frame rate at
        /// ~5 fps, while the device happily queues back-to-back chunks.
        /// </summary>
        public void WriteStream(byte cmd, byte[] data, int addrStart)
        {
            if (data == null || data.Length == 0) return;
            int b = ReportSize - HeaderCount;
            if (b <= 0) b = 56;
            int count = (int)Math.Ceiling((double)data.Length / b);

            lock (_sync) { _waiting = false; _pending = null; }

            for (int t = 0; t < count; t++)
            {
                int addr = addrStart + t * b;
                int len = Math.Min(data.Length - t * b, b);
                bool last = (t == count - 1);
                var pkt = BuildPacket(cmd, len, addr, data, t * b, last);
                if (Debug) Emit("TX~ " + Hex(pkt));
                _hid.Write(pkt);
            }
        }

        /// <summary>Sends exactly one 56-byte chunk of a block (used for partial LED updates).</summary>
        public void WriteChunk(byte cmd, byte[] data, int chunkIndex, int addrStart)
        {
            int b = ReportSize - HeaderCount;
            if (b <= 0) b = 56;
            int off = chunkIndex * b;
            if (off >= data.Length) return;
            int len = Math.Min(b, data.Length - off);
            lock (_sync) { _waiting = false; _pending = null; }
            var pkt = BuildPacket(cmd, len, addrStart + off, data, off, true);
            _hid.Write(pkt);
        }

        public void Send(byte cmd, byte[] data) { Request(cmd, data.Length, data, 0, 1000, 2); }

        public void Dispose() { _hid.Dispose(); }
    }
}
