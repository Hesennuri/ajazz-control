using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;

namespace Ajazz
{
    /// <summary>
    /// Transport for the AJAZZ AJ139 V2 MC (YJX chip, 2.4G dongle).
    ///
    ///   request : 00 | 55 | cmd | args...
    ///   response: 00 | AA | cmd | data...
    ///
    /// Report size is 65 bytes (report id + 64).  Replies are matched on the
    /// echoed command byte, so unsolicited "AA FA" status frames are ignored.
    /// </summary>
    public class MouseLink : IDisposable
    {
        const byte REQ = 0x55;
        const byte RESP = 0xAA;

        readonly HidConnection _hid;
        readonly object _sync = new object();
        byte[] _pending;
        bool _waiting;
        byte _waitCmd;
        public bool Debug;
        public event Action<string> Log;

        public HidDeviceInfo Info { get { return _hid.Info; } }

        public MouseLink(HidDeviceInfo info)
        {
            _hid = new HidConnection(info);
            _hid.Report += OnReport;
            _hid.Start();
        }

        void Emit(string s) { var h = Log; if (h != null) try { h(s); } catch { } }

        void OnReport(byte[] raw)
        {
            byte[] p = raw;
            if (p.Length > 1 && p[0] != RESP && p[1] == RESP)
            {
                var s = new byte[p.Length - 1];
                Array.Copy(p, 1, s, 0, s.Length);
                p = s;
            }
            if (p.Length < 8 || p[0] != RESP) return;
            if (Debug) Emit("RX " + DeviceLink.Hex(p));

            lock (_sync)
            {
                if (!_waiting) return;
                if (p[1] != _waitCmd) return;
                _pending = p;
                Monitor.PulseAll(_sync);
            }
        }

        /// <summary>
        /// Sends a full 65-byte packet laid out exactly like the vendor driver:
        /// [0]=report id, [1]=0x55, [2]=command, [3..64]=arguments.
        /// Returns the 64-byte reply (report id already stripped).
        /// </summary>
        public byte[] SendPacket(byte[] full, int timeoutMs)
        {
            var pkt = new byte[64];
            Array.Copy(full, 1, pkt, 0, 64);
            byte cmd = full[2];

            lock (_sync)
            {
                _pending = null;
                _waiting = true;
                _waitCmd = cmd;
            }

            if (Debug) Emit("TX " + DeviceLink.Hex(pkt));
            _hid.Write(pkt);

            byte[] got;
            lock (_sync)
            {
                var until = DateTime.UtcNow.AddMilliseconds(timeoutMs <= 0 ? 900 : timeoutMs);
                while (_pending == null)
                {
                    int left = (int)(until - DateTime.UtcNow).TotalMilliseconds;
                    if (left <= 0) break;
                    Monitor.Wait(_sync, left);
                }
                got = _pending;
                _pending = null;
                _waiting = false;
            }
            if (got == null)
                throw new TimeoutException("Siçan cavab vermədi (cmd=0x" + cmd.ToString("X2") + ")");
            return got;
        }

        public void Dispose() { _hid.Dispose(); }
    }

    /// <summary>High level API for the AJAZZ AJ139 V2 MC mouse.</summary>
    public class Aj139
    {
        public const byte CMD_VERSION = 0x03;
        public const byte CMD_GET_KEYS = 0x08;
        public const byte CMD_SET_KEYS = 0x09;
        public const byte CMD_GET_CONFIG = 0x0E;
        public const byte CMD_SET_CONFIG = 0x0F;
        public const byte CMD_LIGHT_MODE = 0x21;
        public const byte CMD_BATTERY = 0x30;
        public const byte CMD_ONLINE = 0xED;

        /// <summary>Report-rate presets. The device stores index + 1.</summary>
        public static readonly int[] ReportRates24G = new int[] { 125, 250, 500, 1000 };
        public static readonly int[] ReportRatesUsb = new int[] { 1000 };

        public readonly MouseLink Link;

        public Aj139(MouseLink link) { Link = link; }

        static int U16(byte[] d, int i) { return d[i] | (d[i + 1] << 8); }

        static byte[] NewPacket(byte cmd)
        {
            var t = new byte[65];
            t[0] = 0x00;
            t[1] = 0x55;
            t[2] = cmd;
            return t;
        }

        // ---- info -------------------------------------------------------
        public string ReadVersion()
        {
            var r = Link.SendPacket(NewPacket(CMD_VERSION), 900);
            char a = (char)r[23], b = (char)r[24], c = (char)r[25];
            return (a >= '0' && a <= '9' ? a.ToString() : "0") + "." +
                   (b >= '0' && b <= '9' ? b.ToString() : "0") + "." +
                   (c >= '0' && c <= '9' ? c.ToString() : "0");
        }

        public Dictionary<string, object> ReadBattery()
        {
            var t = NewPacket(CMD_BATTERY);
            t[3] = 0xA5; t[4] = 0x0B; t[5] = 0x2E; t[6] = 0x01; t[7] = 0x01;
            var r = Link.SendPacket(t, 900);
            var o = new Dictionary<string, object>();
            o["battery"] = (int)r[8];
            o["charging"] = (int)r[9] != 0;
            return o;
        }

        public bool ReadOnline()
        {
            var t = NewPacket(CMD_ONLINE);
            t[3] = 0x00; t[4] = 0x01; t[5] = 0x2E;
            var r = Link.SendPacket(t, 900);
            return r[8] == 2;
        }

        // ---- configuration block ---------------------------------------
        public Dictionary<string, object> ReadConfig()
        {
            var t = NewPacket(CMD_GET_CONFIG);
            t[3] = 0xA5; t[4] = 0x0B; t[5] = 0x2F; t[6] = 0x01; t[7] = 0x01;
            var r = Link.SendPacket(t, 900);

            var o = new Dictionary<string, object>();
            o["lightMode"] = (int)r[9];
            o["reportRateRaw"] = (int)r[10];
            o["reportRateIndex"] = (int)r[10] - 1;
            o["dpiCount"] = (int)r[11];
            o["dpiIndex"] = (int)r[12] - 1;
            for (int i = 0; i < 6; i++) o["dpi" + (i + 1)] = U16(r, 13 + i * 2);
            o["scrollFlag"] = (int)r[48];
            o["lod"] = (int)r[49];
            o["sensorFlag"] = (int)r[50];
            o["keyRespond"] = (int)r[51];
            o["sleepLight"] = (int)r[52];
            o["highspeed"] = (int)r[53];
            o["wakeupFlag"] = (int)r[55];
            return o;
        }

        /// <summary>Writes the config block. Layout mirrors the vendor driver byte for byte.</summary>
        public void WriteConfig(Dictionary<string, object> v)
        {
            var t = NewPacket(CMD_SET_CONFIG);
            t[3] = 0xAE; t[4] = 0x0A; t[5] = 0x2F; t[6] = 0x01; t[7] = 0x01;

            t[10] = B(v, "lightMode");
            t[11] = (byte)(I(v, "reportRateIndex") + 1);
            t[12] = B(v, "dpiCount");
            t[13] = (byte)(I(v, "dpiIndex") + 1);
            for (int i = 0; i < 6; i++)
            {
                int dpi = I(v, "dpi" + (i + 1));
                t[14 + i * 2] = (byte)(dpi & 0xFF);
                t[15 + i * 2] = (byte)((dpi >> 8) & 0xFF);
            }
            // the set-block sits one byte later than the get-block
            t[49] = B(v, "scrollFlag");
            t[50] = B(v, "lod");
            t[51] = B(v, "sensorFlag");
            t[52] = B(v, "keyRespond");
            t[53] = B(v, "sleepLight");
            t[54] = B(v, "highspeed");
            t[55] = B(v, "wakeupFlag");

            Link.SendPacket(t, 1200);
        }

        public void SetLightMode(int mode)
        {
            var t = NewPacket(CMD_LIGHT_MODE);
            t[5] = 0x03;
            t[11] = (byte)mode;
            Link.SendPacket(t, 900);
        }

        /// <summary>
        /// 0x21 light packet with the extra bytes filled in. The vendor driver only
        /// ever writes the mode byte, but the device definition declares colour,
        /// brightness and speed support for modes 1 (steady) and 2 (breathing).
        /// Byte layout: t[8..10] = R,G,B, t[11] = mode, t[12] = brightness, t[13] = speed.
        /// </summary>
        public void SetLight(int mode, int brightness, int speed, int r, int g, int b)
        {
            var t = NewPacket(CMD_LIGHT_MODE);
            t[5] = 0x03;
            t[8] = (byte)r;
            t[9] = (byte)g;
            t[10] = (byte)b;
            t[11] = (byte)mode;
            t[12] = (byte)brightness;
            t[13] = (byte)speed;
            Link.SendPacket(t, 900);
        }

        /// <summary>Raw 0x21 sender: <paramref name="bytes"/> land at t[8] and onwards.</summary>
        public void SetLightBytes(int[] bytes)
        {
            var t = NewPacket(CMD_LIGHT_MODE);
            t[5] = 0x03;
            for (int i = 0; i < bytes.Length && 8 + i < t.Length; i++) t[8 + i] = (byte)bytes[i];
            Link.SendPacket(t, 900);
        }

        // ---- buttons ----------------------------------------------------
        public List<Dictionary<string, object>> ReadKeys()
        {
            var t = NewPacket(CMD_GET_KEYS);
            t[3] = 0xA5; t[4] = 0x0B; t[5] = 0x20;
            var r = Link.SendPacket(t, 900);

            var list = new List<Dictionary<string, object>>();
            for (int i = 0; i < 8; i++)
            {
                int p = 8 + i * 4;
                var o = new Dictionary<string, object>();
                o["index"] = i;
                o["type"] = (int)r[p];
                o["code1"] = (int)r[p + 1];
                o["code2"] = (int)r[p + 2];
                o["code3"] = (int)r[p + 3];
                list.Add(o);
            }
            return list;
        }

        public void WriteKeys(List<Dictionary<string, object>> rows)
        {
            var t = NewPacket(CMD_SET_KEYS);
            t[3] = 0xA5; t[4] = 0x22; t[5] = 0x31;
            for (int i = 0; i < 8 && i < rows.Count; i++)
            {
                var r = rows[i];
                if (r == null) continue;
                int p = 9 + i * 4;
                t[p] = B(r, "type");
                t[p + 1] = B(r, "code1");
                t[p + 2] = B(r, "code2");
                t[p + 3] = B(r, "code3");
            }
            Link.SendPacket(t, 1200);
        }

        // ---- value helpers ---------------------------------------------
        static byte B(Dictionary<string, object> d, string k)
        {
            object v;
            if (d != null && d.TryGetValue(k, out v) && v != null)
                return (byte)Convert.ToInt32(v, CultureInfo.InvariantCulture);
            return 0;
        }

        static int I(Dictionary<string, object> d, string k)
        {
            object v;
            if (d != null && d.TryGetValue(k, out v) && v != null)
                return Convert.ToInt32(v, CultureInfo.InvariantCulture);
            return 0;
        }
    }
}
