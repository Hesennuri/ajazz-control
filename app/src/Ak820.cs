using System;
using System.Collections.Generic;
using System.Globalization;

namespace Ajazz
{
    /// <summary>High level API for the AJAZZ AK820 Max Ultra (magnetic axis).</summary>
    public class Ak820
    {
        // ---- command ids -------------------------------------------------
        public const byte CMD_GET_DEVICE_INFO = 0x10;
        public const byte CMD_GET_GAME_MODE = 0x11;
        public const byte CMD_SET_GAME_MODE = 0x21;
        public const byte CMD_GET_KEY = 0x12;
        public const byte CMD_SET_KEY = 0x22;
        public const byte CMD_GET_LED_EFFECT = 0x13;
        public const byte CMD_SET_LED_EFFECT = 0x23;
        public const byte CMD_GET_CUSTOM_LED = 0x14;
        public const byte CMD_SET_CUSTOM_LED = 0x24;
        public const byte CMD_GET_MACRO = 0x15;
        public const byte CMD_SET_MACRO = 0x25;
        public const byte CMD_GET_FN_KEY = 0x16;
        public const byte CMD_SET_FN_KEY = 0x26;
        public const byte CMD_GET_AXIS_RT = 0x17;
        public const byte CMD_SET_AXIS_RT = 0x27;
        public const byte CMD_GET_AXIS_DKS = 0x18;
        public const byte CMD_SET_AXIS_DKS = 0x28;
        public const byte CMD_GET_TRIGGER = 0x1E;
        public const byte CMD_SET_TRIGGER = 0x2E;
        public const byte CMD_GET_SIDE_LIGHT = 0x1D;
        public const byte CMD_SET_SIDE_LIGHT = 0x2D;
        public const byte CMD_GET_LIGHT_BOX = 0x1B;
        public const byte CMD_SET_LIGHT_BOX = 0x2B;
        public const byte CMD_GET_MAGNETIC_STATUS = 0x68;
        public const byte CMD_CALIB_ON = 0x64;
        public const byte CMD_CALIB_OFF = 0x65;
        public const byte CMD_SET_PROFILE = 0x90;
        public const byte CMD_GET_ALL_RGB = 0x33;
        public const byte CMD_GET_LED_DATA = 0x32;

        public readonly DeviceLink Link;
        public Dictionary<string, object> Info = new Dictionary<string, object>();

        public Ak820(DeviceLink link)
        {
            Link = link;
        }

        // ---- helpers -----------------------------------------------------
        static int U16(byte[] d, int i) { return d[i] | (d[i + 1] << 8); }

        // ---- device info -------------------------------------------------
        public Dictionary<string, object> ReadInfo()
        {
            var d = Link.Request(CMD_GET_DEVICE_INFO, 48);
            var o = new Dictionary<string, object>();
            int versionRaw = d[8] | (d[9] << 8);
            double ver = ((d[8] & 0x0F) + ((d[8] & 0xF0) >> 4) * 10 + d[9] * 100) / 100.0;
            o["romSize"] = d[0];
            o["macroSpaceSize"] = U16(d, 2);
            o["vid"] = U16(d, 4);
            o["pid"] = U16(d, 6);
            o["version"] = Math.Round(ver, 2);
            o["versionRaw"] = versionRaw;
            o["sensor"] = U16(d, 10);
            o["manufacturer"] = U16(d, 12);
            o["product"] = U16(d, 14);
            o["workMode"] = d[16];
            o["battery"] = d[17];
            o["chargeStatus"] = d[18];
            o["currentProfile"] = d[19];
            o["axisInfo"] = U16(d, 20);
            o["tftMaxFrames"] = U16(d, 22);
            o["gifMaxFrames"] = U16(d, 24);
            o["ledMaxFrames"] = U16(d, 26);
            o["tftDirection"] = d[28];
            o["rtPrecision"] = d[29];
            o["frameVersion"] = d[30];
            o["lightingVersion"] = d[31];
            o["firmwareStatus"] = d[32];
            o["maxProfile"] = d[33];
            Info = o;
            return o;
        }

        // ---- game mode / settings ---------------------------------------
        public Dictionary<string, object> ReadGameMode()
        {
            var d = Link.Request(CMD_GET_GAME_MODE, 56);
            var o = new Dictionary<string, object>();
            o["gameMode"] = d[1];
            o["fnSwitch"] = d[2];
            o["sleepTime"] = d[3];
            o["keyDelay"] = d[4];
            o["reportRate"] = d[5];
            o["systemMode"] = d[6];
            o["tftDisplayTime"] = d[7];
            o["topDeadZone"] = d[8] / 100.0;
            o["bottomDeadZone"] = d[9] / 100.0;
            o["stabilityMode"] = d[11];
            o["autoCalibration"] = d[14];
            o["singleKeyWakeup"] = d[15];
            o["pushButtonMode"] = d[16];
            o["nkroSwitch"] = d[17];
            o["wirelessReportRate"] = U16(d, 18);
            o["powerMode"] = d[20];
            return o;
        }

        public void WriteGameMode(Dictionary<string, object> v)
        {
            var a = new byte[56];
            a[1] = B(v, "gameMode");
            a[2] = B(v, "fnSwitch");
            a[3] = B(v, "sleepTime");
            a[4] = B(v, "keyDelay");
            a[5] = B(v, "reportRate");
            a[6] = B(v, "systemMode");
            a[7] = B(v, "tftDisplayTime");
            a[8] = (byte)Math.Round(D(v, "topDeadZone") * 100);
            a[9] = (byte)Math.Round(D(v, "bottomDeadZone") * 100);
            a[11] = B(v, "stabilityMode");
            a[14] = B(v, "autoCalibration");
            a[15] = B(v, "singleKeyWakeup");
            a[16] = B(v, "pushButtonMode");
            a[17] = B(v, "nkroSwitch");
            int wr = (int)D(v, "wirelessReportRate");
            a[18] = (byte)(wr & 0xFF);
            a[19] = (byte)((wr >> 8) & 0xFF);
            a[20] = B(v, "powerMode");
            Link.Request(CMD_SET_GAME_MODE, 56, a, 0, 1500, 2);
        }

        // ---- trigger (actuation point) -----------------------------------
        public List<Dictionary<string, object>> ReadTriggers()
        {
            return ReadTriggers(2000, 2);
        }

        /// <summary>
        /// The legacy trigger block is not implemented on firmware 1.31, so the
        /// caller may ask for a single short probe instead of a full 512-byte
        /// read (10 chunks × retries would otherwise stall the UI for seconds).
        /// </summary>
        public List<Dictionary<string, object>> ReadTriggers(int timeoutMs, int retries)
        {
            var d = Link.Request(CMD_GET_TRIGGER, 512, null, 0, timeoutMs, retries);
            var list = new List<Dictionary<string, object>>();
            for (int i = 0; i < 128; i++)
            {
                int t = i * 4;
                var o = new Dictionary<string, object>();
                o["index"] = i;
                o["fastTrigger"] = d[t] == 1;
                o["triggerPoint"] = (int)d[t + 1];
                o["releasePoint"] = (int)d[t + 2];
                o["axisType"] = (int)d[t + 3];
                list.Add(o);
            }
            return list;
        }

        public void WriteTriggers(List<Dictionary<string, object>> rows)
        {
            var a = new byte[512];
            for (int i = 0; i < 128 && i < rows.Count; i++)
            {
                var r = rows[i];
                if (r == null) continue;
                int t = i * 4;
                a[t] = (byte)(Bo(r, "fastTrigger") ? 1 : 0);
                a[t + 1] = (byte)(int)D(r, "triggerPoint");
                a[t + 2] = (byte)(int)D(r, "releasePoint");
                a[t + 3] = (byte)(int)D(r, "axisType");
            }
            Link.Request(CMD_SET_TRIGGER, 512, a, 0, 2000, 2);
        }

        // ---- rapid trigger ----------------------------------------------
        public List<Dictionary<string, object>> ReadAxisRT()
        {
            var d = Link.Request(CMD_GET_AXIS_RT, 1024, null, 0, 2000, 2);
            int precision = 0;
            object p;
            if (Info.TryGetValue("rtPrecision", out p) && p is int) precision = (int)p;
            double pressDiv = precision > 0 ? 1000.0 : 100.0;
            double strokeDiv = precision == 2 ? 1000.0 : 100.0;

            var list = new List<Dictionary<string, object>>();
            for (int i = 0; i < 128; i++)
            {
                int t = i * 8;
                var o = new Dictionary<string, object>();
                o["index"] = i;
                o["axisType"] = (int)d[t];
                o["wholeFast"] = (d[t + 1] & 1) != 0;
                o["rampage"] = (d[t + 1] & 2) != 0;
                o["stroke"] = Math.Round(U16(d, t + 2) / strokeDiv, 2);
                o["pressRT"] = Math.Round(U16(d, t + 4) / pressDiv, 2);
                o["releaseRT"] = Math.Round(U16(d, t + 6) / pressDiv, 2);
                list.Add(o);
            }
            return list;
        }

        public void WriteAxisRT(List<Dictionary<string, object>> rows)
        {
            int precision = 0;
            object p;
            if (Info.TryGetValue("rtPrecision", out p) && p is int) precision = (int)p;
            double pressDiv = precision > 0 ? 1000.0 : 100.0;
            double strokeDiv = precision == 2 ? 1000.0 : 100.0;

            var a = new byte[1024];
            for (int i = 0; i < 128 && i < rows.Count; i++)
            {
                var r = rows[i];
                if (r == null) continue;
                int t = i * 8;
                a[t] = B(r, "axisType");
                int flags = 0;
                if (Bo(r, "wholeFast")) flags |= 1;
                if (Bo(r, "rampage")) flags |= 2;
                a[t + 1] = (byte)flags;
                int stroke = (int)Math.Round(D(r, "stroke") * strokeDiv);
                int press = (int)Math.Round(D(r, "pressRT") * pressDiv);
                int rel = (int)Math.Round(D(r, "releaseRT") * pressDiv);
                a[t + 2] = (byte)(stroke & 0xFF); a[t + 3] = (byte)((stroke >> 8) & 0xFF);
                a[t + 4] = (byte)(press & 0xFF); a[t + 5] = (byte)((press >> 8) & 0xFF);
                a[t + 6] = (byte)(rel & 0xFF); a[t + 7] = (byte)((rel >> 8) & 0xFF);
            }
            Link.Request(CMD_SET_AXIS_RT, 1024, a, 0, 2000, 2);
        }

        // ---- lighting ----------------------------------------------------
        public Dictionary<string, object> ReadLedEffect()
        {
            var d = Link.Request(CMD_GET_LED_EFFECT, 16);
            var o = new Dictionary<string, object>();
            o["mode"] = (int)d[0];
            o["red"] = (int)d[1]; o["green"] = (int)d[2]; o["blue"] = (int)d[3];
            o["driverSetting"] = (int)d[4];
            o["secondaryRed"] = (int)d[5]; o["secondaryGreen"] = (int)d[6]; o["secondaryBlue"] = (int)d[7];
            o["colorMode"] = (int)d[8];
            o["brightness"] = (int)d[9];
            o["speed"] = (int)d[10];
            o["direction"] = (int)d[11];
            o["effectModeType"] = (int)d[12];
            return o;
        }

        public void WriteLedEffect(Dictionary<string, object> v)
        {
            var a = new byte[16];
            a[0] = B(v, "mode");
            a[1] = B(v, "red"); a[2] = B(v, "green"); a[3] = B(v, "blue");
            a[4] = 255;
            a[5] = B(v, "secondaryRed"); a[6] = B(v, "secondaryGreen"); a[7] = B(v, "secondaryBlue");
            a[8] = B(v, "colorMode");
            a[9] = B(v, "brightness");
            a[10] = B(v, "speed");
            a[11] = B(v, "direction");
            a[12] = B(v, "effectModeType");
            a[14] = 0xAA; a[15] = 0x55;
            Link.Request(CMD_SET_LED_EFFECT, 16, a, 0, 1500, 2);
        }

        public List<Dictionary<string, object>> ReadCustomLed()
        {
            var d = Link.Request(CMD_GET_CUSTOM_LED, 512);
            var list = new List<Dictionary<string, object>>();
            for (int i = 0; i < 128; i++)
            {
                int t = i * 4;
                var o = new Dictionary<string, object>();
                o["ledId"] = (int)d[t];
                o["red"] = (int)d[t + 1];
                o["green"] = (int)d[t + 2];
                o["blue"] = (int)d[t + 3];
                list.Add(o);
            }
            return list;
        }

        public void WriteCustomLed(List<Dictionary<string, object>> rows)
        {
            Link.Request(CMD_SET_CUSTOM_LED, 512, CustomLedBytes(rows), 0, 2000, 2);
        }

        /// <summary>Same write, but streamed without per-chunk ACKs (animator path).</summary>
        public void WriteCustomLedFast(List<Dictionary<string, object>> rows)
        {
            Link.WriteStream(CMD_SET_CUSTOM_LED, CustomLedBytes(rows), 0);
        }

        /// <summary>Writes a single 56-byte chunk (14 LEDs) of the per-key block.</summary>
        public void WriteCustomLedChunk(List<Dictionary<string, object>> rows, int chunk)
        {
            Link.WriteChunk(CMD_SET_CUSTOM_LED, CustomLedBytes(rows), chunk, 0);
        }

        /// <summary>Writes one chunk of a ready-made 512-byte per-key block (animator path).</summary>
        public void WriteCustomLedRaw(byte[] data, int chunk)
        {
            Link.WriteChunk(CMD_SET_CUSTOM_LED, data, chunk, 0);
        }

        byte[] CustomLedBytes(List<Dictionary<string, object>> rows)
        {
            var a = new byte[512];
            for (int i = 0; i < 128 && i < rows.Count; i++)
            {
                var r = rows[i];
                if (r == null) continue;
                int t = i * 4;
                a[t] = (byte)i;
                a[t + 1] = B(r, "red");
                a[t + 2] = B(r, "green");
                a[t + 3] = B(r, "blue");
            }
            return a;
        }

        // ---- keymap ------------------------------------------------------
        public List<Dictionary<string, object>> ReadKeys()
        {
            var d = Link.Request(CMD_GET_KEY, 512);
            var list = new List<Dictionary<string, object>>();
            for (int i = 0; i < 128; i++)
            {
                int t = i * 4;
                var o = new Dictionary<string, object>();
                o["index"] = i;
                o["pageType"] = (int)d[t];
                o["param1"] = (int)d[t + 1];
                o["param2"] = (int)d[t + 2];
                o["param3"] = (int)d[t + 3];
                list.Add(o);
            }
            return list;
        }

        public void WriteKeys(List<Dictionary<string, object>> rows)
        {
            var a = new byte[512];
            for (int i = 0; i < 128 && i < rows.Count; i++)
            {
                var r = rows[i];
                if (r == null) continue;
                int t = i * 4;
                a[t] = B(r, "pageType");
                a[t + 1] = B(r, "param1");
                a[t + 2] = B(r, "param2");
                a[t + 3] = B(r, "param3");
            }
            Link.Request(CMD_SET_KEY, 512, a, 0, 2000, 2);
        }

        // ---- misc --------------------------------------------------------
        public void SetProfile(int index) { Link.Request(CMD_SET_PROFILE, 1, new byte[] { (byte)index }, 0, 1500, 2); }

        public void Calibration(bool on)
        {
            Link.Request(on ? CMD_CALIB_ON : CMD_CALIB_OFF, 0, null, 0, 1500, 1);
        }

        /// <summary>Live ADC / stroke values for the given key indexes (for the test view).</summary>
        public List<Dictionary<string, object>> ReadMagneticStatus(byte[] keyIndexes)
        {
            var a = new byte[keyIndexes.Length * 8];
            for (int i = 0; i < keyIndexes.Length; i++) a[i * 8] = keyIndexes[i];
            var d = Link.Request(CMD_GET_MAGNETIC_STATUS, a.Length, a, 0, 2000, 1);
            var list = new List<Dictionary<string, object>>();
            for (int i = 0; i < keyIndexes.Length; i++)
            {
                int t = i * 8;
                if (t + 8 > d.Length) break;
                var o = new Dictionary<string, object>();
                o["keyValue"] = (int)keyIndexes[i];
                o["calibrationStatus"] = (int)d[t];
                o["adcValue"] = U16(d, t + 1);
                o["currentStroke"] = U16(d, t + 3);
                list.Add(o);
            }
            return list;
        }

        // ---- macros ------------------------------------------------------
        // Macro storage layout (from the vendor driver):
        //   addr 0      : table of 100 uint32 little-endian offsets, 0 = empty slot
        //   addr off    : u16 "unit count" (actionCount * 2), 2 reserved bytes
        //   addr off+4  : actionCount * 4 bytes:
        //                   [0..1] delay in ms (u16le)
        //                   [2]    HID usage code
        //                   [3]    bit7 = press, bits 4..6 = action type
        // The vendor writes the table with lastFlag = 0 and the payload with lastFlag = 1.
        public List<Dictionary<string, object>> ReadMacros()
        {
            var table = Link.Request(CMD_GET_MACRO, 400, null, 0, 1500, 1);
            var list = new List<Dictionary<string, object>>();
            for (int id = 0; id < 100; id++)
            {
                int t = id * 4;
                long off = (long)(table[t] | (table[t + 1] << 8) | (table[t + 2] << 16) | (table[t + 3] << 24));
                var m = new Dictionary<string, object>();
                m["macroId"] = id;
                var acts = new List<Dictionary<string, object>>();
                if (off > 0)
                {
                    try
                    {
                        var hdr = Link.Request(CMD_GET_MACRO, 4, null, (int)off, 1500, 1);
                        int count = (hdr[0] | (hdr[1] << 8)) / 2;
                        if (count > 0)
                        {
                            var raw = Link.Request(CMD_GET_MACRO, count * 4, null, (int)off + 4, 1500, 1);
                            for (int i = 0; i < count; i++)
                            {
                                int p = i * 4;
                                int flags = raw[p + 3];
                                var a = new Dictionary<string, object>();
                                a["delay"] = raw[p] | (raw[p + 1] << 8);
                                a["keyCode"] = (int)raw[p + 2];
                                a["actionType"] = (flags >> 4) & 7;
                                a["isPress"] = (flags & 0x80) != 0;
                                acts.Add(a);
                            }
                        }
                    }
                    catch { /* unreadable slot: leave it empty */ }
                }
                m["actions"] = acts;
                list.Add(m);
            }
            return list;
        }

        public void WriteMacros(List<Dictionary<string, object>> macros)
        {
            var table = new byte[400];
            var body = new List<byte>();
            int cursor = 400;

            foreach (var m in macros)
            {
                if (m == null) continue;
                int id = I(m, "macroId");
                if (id < 0 || id >= 100) throw new Exception("Makro ID 0-99 aralığında olmalıdır: " + id);
                var acts = SubRows(m, "actions");
                if (acts.Count == 0) continue;

                int size = 4 + acts.Count * 4;
                var blob = new byte[size];
                int units = acts.Count * 2;
                blob[0] = (byte)(units & 0xFF);
                blob[1] = (byte)((units >> 8) & 0xFF);
                blob[2] = 0;
                blob[3] = 0;

                for (int i = 0; i < acts.Count; i++)
                {
                    var a = acts[i];
                    int p = 4 + i * 4;
                    int delay = I(a, "delay");
                    blob[p] = (byte)(delay & 0xFF);
                    blob[p + 1] = (byte)((delay >> 8) & 0xFF);
                    blob[p + 2] = B(a, "keyCode");
                    int at = I(a, "actionType");
                    bool press = Bo(a, "isPress");
                    blob[p + 3] = (byte)((at == 1 || at == 2) ? (press ? 0x90 : 0x10) : (press ? 0xB0 : 0x30));
                }

                int t = id * 4;
                table[t] = (byte)(cursor & 0xFF);
                table[t + 1] = (byte)((cursor >> 8) & 0xFF);
                table[t + 2] = (byte)((cursor >> 16) & 0xFF);
                table[t + 3] = (byte)((cursor >> 24) & 0xFF);
                cursor += size;
                body.AddRange(blob);
            }

            Link.Request(CMD_SET_MACRO, 400, table, 0, 2000, 1, false);
            if (body.Count > 0)
                Link.Request(CMD_SET_MACRO, body.Count, body.ToArray(), 400, 2000, 1, true);
        }

        static List<Dictionary<string, object>> SubRows(Dictionary<string, object> d, string key)
        {
            object v;
            if (d == null || !d.TryGetValue(key, out v) || v == null) return new List<Dictionary<string, object>>();
            var list = new List<Dictionary<string, object>>();
            var arr = v as System.Collections.IEnumerable;
            if (arr != null && !(v is string))
                foreach (var item in arr)
                {
                    var dd = item as Dictionary<string, object>;
                    if (dd != null) list.Add(dd);
                }
            return list;
        }

        // ---- value helpers ----------------------------------------------
        static int I(Dictionary<string, object> d, string k)
        {
            object v;
            if (d != null && d.TryGetValue(k, out v) && v != null) return Convert.ToInt32(v, CultureInfo.InvariantCulture);
            return 0;
        }

        static byte B(Dictionary<string, object> d, string k)
        {
            object v;
            if (d != null && d.TryGetValue(k, out v) && v != null) return (byte)Convert.ToInt32(v, CultureInfo.InvariantCulture);
            return 0;
        }

        static bool Bo(Dictionary<string, object> d, string k)
        {
            object v;
            if (d != null && d.TryGetValue(k, out v) && v != null) return Convert.ToBoolean(v, CultureInfo.InvariantCulture);
            return false;
        }

        static double D(Dictionary<string, object> d, string k)
        {
            object v;
            if (d != null && d.TryGetValue(k, out v) && v != null) return Convert.ToDouble(v, CultureInfo.InvariantCulture);
            return 0;
        }
    }
}
