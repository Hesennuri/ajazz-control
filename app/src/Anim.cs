using System;
using System.Collections.Generic;
using System.Threading;

namespace Ajazz
{
    /// <summary>
    /// Software LED animator for the AK820 Max Ultra.
    ///
    /// The firmware's own effects switch LEDs completely off (a wave leaves most
    /// of the keyboard dark), and no effect field can raise that floor. This
    /// class renders every frame on the PC instead and streams it to the per-key
    /// block (0x24), so it can keep a minimum level on every key — the "night"
    /// floor.
    ///
    /// Throughput: one 65-byte HID report takes ~17.5 ms on this keyboard, so a
    /// full 128-LED frame (10 chunks) is ~175 ms. Only chunks whose bytes really
    /// changed are written, which keeps calm effects above ~10 fps.
    /// </summary>
    public class LedAnimator
    {
        // Physical layout: key index and width (in key units) for every row.
        // Mirrors LAYOUT in app.js / tools/gen-images.ps1.
        static readonly int[][] RowKeys = new int[][]
        {
            new int[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 106 },
            new int[] { 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 92, 104 },
            new int[] { 32, 33, 34, 35, 36, 37, 38, 39, 40, 41, 42, 43, 44, 60, 105 },
            new int[] { 48, 49, 50, 51, 52, 53, 54, 55, 56, 57, 58, 59, 76, 108 },
            new int[] { 64, 65, 66, 67, 68, 69, 70, 71, 72, 73, 74, 75, 90, 107 },
            new int[] { 80, 81, 82, 83, 84, 85, 87, 88, 89, 91 }
        };

        static readonly double[][] RowWidths = new double[][]
        {
            new double[] { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 },
            new double[] { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 2, 1 },
            new double[] { 1.5, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1.5, 1 },
            new double[] { 1.75, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 2.25, 1 },
            new double[] { 2.25, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1.75, 1, 1 },
            new double[] { 1.25, 1.25, 1.25, 6.25, 1.25, 1.25, 1.25, 1, 1, 1 }
        };

        const int LedCount = 128;
        const int BlockSize = 512;   // 128 LEDs * 4 bytes (id, r, g, b)
        const int ChunkBytes = 56;   // one HID report carries 56 payload bytes
        const int ChunkCount = 10;

        readonly Ak820 _kb;
        readonly object _gate;

        readonly double[] _x = new double[LedCount];
        readonly double[] _y = new double[LedCount];
        readonly bool[] _has = new bool[LedCount];

        readonly byte[] _cur = new byte[BlockSize];
        readonly byte[] _last = new byte[BlockSize];

        Thread _thread;
        volatile bool _run;
        volatile bool _active;
        int _gen;
        int _frames;
        string _name = "wave";
        int _speed = 3;
        int _bright = 4;
        int _baseR = 255, _baseG = 45, _baseB = 85;
        bool _night = true;
        int _floor = 22;

        public LedAnimator(Ak820 kb, object gate)
        {
            _kb = kb;
            _gate = gate;
            BuildLayout();
        }

        public bool Active { get { return _active; } }
        public string Name { get { return _name; } }
        public int Frames { get { return _frames; } }

        public Dictionary<string, object> Status()
        {
            var o = new Dictionary<string, object>();
            o["running"] = _active;
            o["name"] = _name;
            return o;
        }

        void BuildLayout()
        {
            const double U = 46.0;   // key unit
            const double G = 4.0;    // gap

            double maxW = 0;
            var rowW = new double[RowKeys.Length];
            for (int r = 0; r < RowKeys.Length; r++)
            {
                double sum = 0;
                for (int i = 0; i < RowWidths[r].Length; i++) sum += RowWidths[r][i];
                rowW[r] = sum * U + (sum - 1) * G;
                if (rowW[r] > maxW) maxW = rowW[r];
            }

            for (int r = 0; r < RowKeys.Length; r++)
            {
                double cx = (maxW - rowW[r]) / 2.0;
                for (int i = 0; i < RowKeys[r].Length; i++)
                {
                    double w = RowWidths[r][i];
                    double drawn = w * U + (w - 1) * G;
                    int k = RowKeys[r][i];
                    if (k >= 0 && k < LedCount)
                    {
                        _x[k] = (cx + drawn / 2.0) / maxW;
                        _y[k] = (r + 0.5) / RowKeys.Length;
                        _has[k] = true;
                    }
                    cx += drawn + G;
                }
            }
        }

        // ---------------------------------------------------------------- run

        public void Start(string name, int r, int g, int b, int speed, int bright, bool night, int floor)
        {
            Stop();
            _name = string.IsNullOrEmpty(name) ? "wave" : name;
            _baseR = r; _baseG = g; _baseB = b;
            _speed = speed < 1 ? 1 : (speed > 6 ? 6 : speed);
            _bright = bright < 1 ? 1 : (bright > 6 ? 6 : bright);
            _night = night;
            _floor = floor < 5 ? 5 : (floor > 70 ? 70 : floor);
            Array.Clear(_last, 0, _last.Length);
            _frames = 0;

            _run = true;
            _active = true;
            int gen = ++_gen;
            _thread = new Thread(delegate() { Loop(gen); });
            _thread.IsBackground = true;
            _thread.Name = "LedAnimator";
            _thread.Start();
        }

        public void Stop()
        {
            _run = false;
            _active = false;
            _gen++;
            Thread th = _thread;
            _thread = null;
            if (th != null)
            {
                try { th.Join(500); } catch { }
            }
        }

        void Loop(int gen)
        {
            try
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                while (_run && gen == _gen)
                {
                    long t0 = sw.ElapsedMilliseconds;
                    double t = t0 / 1000.0 * (0.35 + _speed * 0.22);
                    Render(t);
                    _frames++;
                    for (int c = 0; c < ChunkCount && _run && gen == _gen; c++) WriteDirty(c);
                    int spent = (int)(sw.ElapsedMilliseconds - t0);
                    int wait = 45 - spent;
                    if (wait > 4) Thread.Sleep(wait);
                }
            }
            catch
            {
                // device unplugged or a HID write failed: stop quietly instead of
                // letting an unhandled background exception kill the process
            }
            if (gen == _gen) _active = false;
        }

        void WriteDirty(int chunk)
        {
            bool got = false;
            try
            {
                // never block the UI: if a bridge call is in flight, skip this
                // chunk and retry on the next pass
                got = Monitor.TryEnter(_gate, 0);
                if (!got) return;

                int off = chunk * ChunkBytes;
                int len = Math.Min(ChunkBytes, BlockSize - off);
                bool diff = false;
                for (int i = off; i < off + len; i++)
                {
                    if (_cur[i] != _last[i]) { diff = true; break; }
                }
                if (!diff) return;
                _kb.WriteCustomLedRaw(_cur, chunk);
                Array.Copy(_cur, off, _last, off, len);
            }
            finally
            {
                if (got) Monitor.Exit(_gate);
            }
        }

        // ------------------------------------------------------------ render

        void Render(double t)
        {
            double bright = _bright / 6.0;
            double floorv = _night ? (_floor / 100.0) : 0.05;
            double br = _baseR, bg = _baseG, bb = _baseB;

            for (int i = 0; i < LedCount; i++)
            {
                int p = i * 4;
                _cur[p] = (byte)i;

                if (!_has[i]) { _cur[p + 1] = 0; _cur[p + 2] = 0; _cur[p + 3] = 0; continue; }

                double x = _x[i], y = _y[i];
                double r = br, g = bg, b = bb;
                double v = 1.0;

                switch (_name)
                {
                    case "rainbow":
                        {
                            double h = Frac(x * 0.9 + y * 0.18 - t * 0.06);
                            double rr, gg, bb2;
                            HsvToRgb(h, 0.92, 1.0, out rr, out gg, out bb2);
                            r = rr; g = gg; b = bb2;
                            v = 1.0;
                            break;
                        }
                    case "breath":
                        {
                            v = 0.16 + 0.84 * (0.5 + 0.5 * Math.Sin(t * 1.5));
                            break;
                        }
                    case "heartbeat":
                        {
                            double ph = Frac(t * 0.9);
                            double p1 = Pulse(ph, 0.00, 0.055);
                            double p2 = Pulse(ph, 0.20, 0.045);
                            v = p1 + 0.55 * p2;
                            if (v > 1) v = 1;
                            break;
                        }
                    case "comet":
                        {
                            double hx = Frac(t * 0.16) * 1.3 - 0.15;
                            double hy = 0.5 + 0.18 * Math.Sin(t * 0.7);
                            double dx = x - hx;
                            double dy = (y - hy) * 0.75;
                            v = Math.Exp(-(dx * dx + dy * dy) * 42);
                            if (dx > 0 && dx < 0.55)
                            {
                                double tail = 1.0 - dx / 0.55;
                                double tv = tail * tail * 0.5 * Math.Exp(-dy * dy * 26);
                                if (tv > v) v = tv;
                            }
                            // whiter head
                            double mix = 0.55 * v;
                            r = br + (255 - br) * mix;
                            g = bg + (255 - bg) * mix;
                            b = bb + (255 - bb) * mix;
                            break;
                        }
                    case "ripple":
                        {
                            double dx = x - 0.5;
                            double dy = (y - 0.5) * 0.65;
                            double d = Math.Sqrt(dx * dx + dy * dy);
                            double s = 0.5 + 0.5 * Math.Cos((d * 7.0 - t * 2.0) * Math.PI);
                            v = Math.Pow(s, 3.0);
                            break;
                        }
                    case "stars":
                        {
                            double h = Hash(i);
                            double s = 0.5 + 0.5 * Math.Sin(t * (1.0 + h * 2.3) + h * 60.0);
                            v = Math.Pow(s, 7.0) * (0.35 + 0.65 * h);
                            break;
                        }
                    case "rain":
                        {
                            double h = Hash(i * 7 + 3);
                            double spd = 0.30 + h * 0.55;
                            double dy = y - Frac(t * spd + h * 1.7);
                            v = Math.Exp(-(dy * dy) * 95.0);
                            double mix = 0.55;
                            r = br + (90 - br) * mix;
                            g = bg + (170 - bg) * mix;
                            b = bb + (255 - bb) * mix;
                            break;
                        }
                    case "sunset":
                        {
                            double hue = 0.06 + 0.72 * y;
                            double rr, gg, bb2;
                            HsvToRgb(hue, 0.78, 1.0, out rr, out gg, out bb2);
                            r = rr; g = gg; b = bb2;
                            v = 0.55 + 0.45 * Math.Sin(t * 0.6 + y * 3.0);
                            break;
                        }
                    default: // "wave"
                        {
                            double d = x * 1.55 + y * 0.25 - t * 0.5;
                            double s = 0.5 + 0.5 * Math.Cos(d * 2.0 * Math.PI);
                            v = Math.Pow(s, 2.2);
                            break;
                        }
                }

                if (v < 0) v = 0;
                if (v > 1) v = 1;

                // night floor: every key keeps at least `floor` percent of the
                // colour, no matter what the effect does
                double k = floorv + (1.0 - floorv) * (v * bright);

                _cur[p + 1] = Clamp(r * k);
                _cur[p + 2] = Clamp(g * k);
                _cur[p + 3] = Clamp(b * k);
            }
        }

        // ------------------------------------------------------------ helpers

        static double Frac(double v)
        {
            v = v - Math.Floor(v);
            return v < 0 ? v + 1 : v;
        }

        static double Pulse(double p, double at, double w)
        {
            double d = p - at;
            if (d < -w * 3 || d > w * 3) return 0;
            return Math.Exp(-(d * d) / (2.0 * w * w));
        }

        static double Hash(int i)
        {
            unchecked
            {
                uint x = (uint)(i * 374761393 + 668265263);
                x = (x ^ (x >> 13)) * 1274126177;
                x = x ^ (x >> 16);
                return (x & 0xFFFFFF) / 16777215.0;
            }
        }

        static byte Clamp(double v)
        {
            int n = (int)(v + 0.5);
            if (n < 0) n = 0;
            if (n > 255) n = 255;
            return (byte)n;
        }

        static void HsvToRgb(double h, double s, double v, out double r, out double g, out double b)
        {
            h = Frac(h) * 6.0;
            int i = (int)Math.Floor(h);
            double f = h - i;
            double p = v * (1.0 - s);
            double q = v * (1.0 - s * f);
            double t = v * (1.0 - s * (1.0 - f));
            switch (i % 6)
            {
                case 0: r = v; g = t; b = p; break;
                case 1: r = q; g = v; b = p; break;
                case 2: r = p; g = v; b = t; break;
                case 3: r = p; g = q; b = v; break;
                case 4: r = t; g = p; b = v; break;
                default: r = v; g = p; b = q; break;
            }
            r *= 255.0; g *= 255.0; b *= 255.0;
        }
    }
}
