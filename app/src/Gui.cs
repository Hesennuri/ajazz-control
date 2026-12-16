using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Ajazz
{
    public static class Gui
    {
        public static void Run(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var f = new MainForm();
            Application.Run(f);
        }
    }

    public class MainForm : Form
    {
        WebView2 _wv;
        Bridge _bridge;
        string _uiDir;

        public MainForm()
        {
            Text = "AJAZZ Control (Unofficial) · 1.1.0 Beta";
            Width = 1180;
            Height = 760;
            MinimumSize = new Size(980, 640);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(16, 17, 22);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            _uiDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ui");
            _bridge = new Bridge();
            _bridge.Log += s => { };

            FormClosing += delegate { try { _bridge.Shutdown(); } catch { } };

            _wv = new WebView2();
            _wv.Dock = DockStyle.Fill;
            _wv.DefaultBackgroundColor = Color.FromArgb(16, 17, 22);
            Controls.Add(_wv);

            Load += async (s, e) =>
            {
                try
                {
                    var dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AjazzControl");
                    try { Directory.CreateDirectory(dataDir); } catch { }

                    CoreWebView2Environment env = null;
                    try { env = await CoreWebView2Environment.CreateAsync(null, dataDir, null); }
                    catch { env = null; }   // fall back to the default environment

                    await _wv.EnsureCoreWebView2Async(env);
                    var core = _wv.CoreWebView2;
                    core.Settings.AreDefaultContextMenusEnabled = false;
                    core.Settings.IsStatusBarEnabled = false;
                    core.Settings.AreDevToolsEnabled = false;
                    core.SetVirtualHostNameToFolderMapping("app.local", _uiDir, CoreWebView2HostResourceAccessKind.Allow);
                    core.NavigationStarting += (o, ev) => { ev.Cancel = !ev.Uri.Split('#')[0].Equals("https://app.local/index.html"); };
                    core.NewWindowRequested += (o, ev) => { ev.Handled = true; };
                    core.WebMessageReceived += OnWebMessage;

                    // optional deep link: AJAZZ_UI_HASH=mouse opens the "Siçan" tab directly
                    string hash = Environment.GetEnvironmentVariable("AJAZZ_UI_HASH");
                    string url = "https://app.local/index.html" + (string.IsNullOrEmpty(hash) ? "" : "#" + hash);
                    core.Navigate(url);
                }
                catch (Exception ex)
                {
                    try { File.WriteAllText(Path.Combine(Path.GetTempPath(), "ajazz-error.txt"), ex.ToString()); } catch { }
                    MessageBox.Show("WebView2 başladılmadı:\n" + ex.Message, "Xəta");
                    Close();
                }
            };
        }

        // Let Windows trigger a fresh inventory when hardware arrives or leaves.
        protected override void WndProc(ref Message message)
        {
            base.WndProc(ref message);
            const int WM_DEVICECHANGE = 0x0219, DBT_DEVNODES_CHANGED = 7;
            if (message.Msg != WM_DEVICECHANGE || message.WParam.ToInt32() != DBT_DEVNODES_CHANGED) return;
            if (_wv == null || _wv.IsDisposed || _wv.CoreWebView2 == null) return;
            try { _wv.CoreWebView2.PostWebMessageAsString("devicesChanged"); }
            catch (InvalidOperationException) { } // WebView may be shutting down
        }

        void OnWebMessage(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            if (new Uri(e.Source).GetLeftPart(UriPartial.Path) != "https://app.local/index.html") return;
            string json;
            try { json = e.WebMessageAsJson; } catch { json = e.TryGetWebMessageAsString(); }

            ThreadPool.QueueUserWorkItem(_ =>
            {
                string resp = _bridge.Handle(json);
                try
                {
                    if (IsDisposed) return;
                    BeginInvoke(new Action(() =>
                    {
                        try { _wv.CoreWebView2.PostWebMessageAsJson(resp); } catch { }
                    }));
                }
                catch { }
            });
        }
    }

    /// <summary>JSON bridge between the HTML UI and the HID layer.</summary>
    public class Bridge
    {
        readonly JavaScriptSerializer _json = new JavaScriptSerializer();
        readonly object _lock = new object();

        // keyboard
        DeviceLink _link;
        Ak820 _kb;

        // v1.31 firmware does not answer the legacy 0x1E trigger block
        bool _noTrigger;

        // mouse
        MouseLink _msLink;
        Aj139 _ms;

        // software LED animations
        LedAnimator _anim;

        public event Action<string> Log;

        public Bridge() { _json.MaxJsonLength = 16 * 1024 * 1024; }

        void Emit(string s) { var h = Log; if (h != null) try { h(s); } catch { } }

        public string Handle(string requestJson)
        {
            Dictionary<string, object> req;
            object id = null;
            string method = "?";
            try
            {
                req = _json.Deserialize<Dictionary<string, object>>(requestJson) ?? new Dictionary<string, object>();
                if (req.ContainsKey("id")) id = req["id"];
                if (req.ContainsKey("method")) method = Convert.ToString(req["method"]);
                object pObj;
                req.TryGetValue("params", out pObj);
                var prm = pObj as Dictionary<string, object>;

                object result = Dispatch(method, prm);
                return _json.Serialize(new Dictionary<string, object> { { "id", id }, { "ok", true }, { "result", result } });
            }
            catch (Exception ex)
            {
                return _json.Serialize(new Dictionary<string, object> {
                    { "id", id }, { "ok", false }, { "error", ex.Message }, { "method", method } });
            }
        }

        object Dispatch(string method, Dictionary<string, object> p)
        {
            lock (_lock)
            {
                switch (method)
                {
                    // ---- shared -------------------------------------------
                    case "status": return Status();
                    case "devices": return Inventory();
                    case "openDriver": return Catalog.Open(Convert.ToInt32(p["index"]));
                    case "inputs": return InputSettings.Current();
                    case "inputSet": return InputSettings.Change(p);
                    case "audio": return Audio.List();
                    case "audioSet": return Audio.Set(p);

                    // ---- keyboard -----------------------------------------
                    case "connect": return Connect();
                    case "disconnect": Disconnect(); return true;
                    case "readAll": return ReadAll();
                    case "setLed": AnimStop(); LogWrite("setLed " + p["mode"]); Kb().WriteLedEffect(p); return true;
                    case "setSolidColor": return SolidColor(p);
                    case "animStart": return AnimStart(p);
                    case "animStop": AnimStop(); return AnimStatus();
                    case "animStatus": return AnimStatus();
                    case "setTriggers": Kb().WriteTriggers(Rows(p, "rows")); return true;
                    case "setAxisRT":
                        {
                            var rows = Rows(p, "rows");
                            string first = rows.Count > 0 ? (rows[0]["stroke"] + "/" + rows[0]["pressRT"] + "/" + rows[0]["releaseRT"]) : "?";
                            LogWrite("setAxisRT rows=" + rows.Count + " first=" + first);
                            Kb().WriteAxisRT(rows);
                            return true;
                        }
                    case "setGameMode": return SetGameMode(p);
                    case "setProfile": Kb().SetProfile(ToInt(p, "index")); return true;
                    case "calibration": Kb().Calibration(ToBool(p, "on")); return true;
                    case "readMagnetic": return Kb().ReadMagneticStatus(Bytes(p, "keys"));
                    case "readKeys": return Kb().ReadKeys();
                    case "writeKeys": Kb().WriteKeys(Rows(p, "rows")); return true;
                    case "readMacros": return Kb().ReadMacros();
                    case "writeMacros": Kb().WriteMacros(Rows(p, "rows")); return true;

                    // ---- mouse --------------------------------------------
                    case "mouseConnect": return MouseConnect();
                    case "mouseDisconnect": MouseDisconnect(); return true;
                    case "mouseReadAll": return MouseReadAll();
                    case "mouseSetConfig": return MouseSetConfig(p);
                    case "mouseSetKeys": Ms().WriteKeys(Rows(p, "rows")); return true;
                    case "mouseBattery": return Ms().ReadBattery();
                    case "mouseSetLight": return MouseSetLight(p);
                    case "mouseProbe": return MouseProbe();

                    // ---- profiles on disk ---------------------------------
                    case "profilesDir": return ProfilesDir();
                    case "profileList": return ProfileList();
                    case "profileSave": return ProfileSave(p);
                    case "profileLoad": return ProfileLoad(p);
                    case "profileDelete": ProfileDelete(p); return true;
                    case "openProfilesFolder": OpenProfilesFolder(); return true;

                    default: throw new Exception("naməlum metod: " + method);
                }
            }
        }

        // ================= keyboard =================
        Ak820 Kb()
        {
            if (_kb == null) throw new Exception("Klaviatura qoşulmayıb");
            return _kb;
        }

        object Connect()
        {
            if (_kb != null) return _kb.Info;
            HidDeviceInfo found = null;
            foreach (var d in HidApi.Enumerate())
                if (d.Vid == 0x0C45 && d.Pid == 0x8033 && d.UsagePage == 0xFF68) { found = d; break; }
            if (found == null) throw new Exception("AK820 Max Ultra tapılmadı. USB kabeli ilə qoşun və bir düyməyə basın.");

            _link = new DeviceLink(found);
            _link.Log += Emit;
            _kb = new Ak820(_link);
            return _kb.ReadInfo();
        }

        void Disconnect()
        {
            AnimStop();
            if (_link != null) { try { _link.Dispose(); } catch { } }
            _link = null; _kb = null;
        }

        object ReadAll()
        {
            var kb = Kb();
            var r = new Dictionary<string, object>();
            var errors = new Dictionary<string, object>();

            // Each block is independent: this firmware (v1.31) does not answer
            // the legacy 0x1E trigger command, and a single missing command must
            // not make the whole device look "broken" in the UI.
            try { r["info"] = kb.Info.Count > 0 ? kb.Info : kb.ReadInfo(); }
            catch (Exception ex) { errors["info"] = ex.Message; }
            try { r["gameMode"] = kb.ReadGameMode(); }
            catch (Exception ex) { errors["gameMode"] = ex.Message; }
            try { r["led"] = kb.ReadLedEffect(); }
            catch (Exception ex) { errors["led"] = ex.Message; }

            // Trigger (0x1E) is dead on v1.31. Probe it once with a single
            // 56-byte chunk and a short timeout, then remember the answer so
            // later reads do not pay for ten timeouts on every refresh.
            if (_noTrigger) { errors["triggers"] = "dəstəklənmir"; }
            else
            {
                try
                {
                    kb.Link.Request(Ak820.CMD_GET_TRIGGER, 56, null, 0, 500, 0);
                    r["triggers"] = kb.ReadTriggers();
                }
                catch (Exception)
                {
                    _noTrigger = true;
                    errors["triggers"] = "dəstəklənmir";
                }
            }
            try { r["axisRT"] = kb.ReadAxisRT(); }
            catch (Exception ex) { errors["axisRT"] = ex.Message; }
            try { r["keys"] = kb.ReadKeys(); }
            catch (Exception ex) { errors["keys"] = ex.Message; }

            r["errors"] = errors;
            return r;
        }

        /// <summary>
        /// Writes one colour to every LED in the per-key block (0x24) and, unless
        /// <c>keepEffect</c> is set, switches the main effect to the custom mode.
        /// On firmware 1.31 the effect block ignores its colour fields, so the
        /// per-key block is the only reliable way to get an exact fixed colour.
        /// </summary>
        object SolidColor(Dictionary<string, object> p)
        {
            AnimStop();
            var kb = Kb();
            int r = ToInt(p, "red"), g = ToInt(p, "green"), b = ToInt(p, "blue");
            int bright = ToInt(p, "brightness");
            bool keepEffect = ToBool(p, "keepEffect");

            var rows = new List<Dictionary<string, object>>();
            for (int i = 0; i < 128; i++)
                rows.Add(new Dictionary<string, object> {
                    { "ledId", i }, { "red", r }, { "green", g }, { "blue", b } });
            kb.WriteCustomLed(rows);

            if (!keepEffect)
            {
                var v = new Dictionary<string, object>();
                v["mode"] = 20;            // custom per-key mode (0x80 is aliased to 20)
                v["red"] = r; v["green"] = g; v["blue"] = b;
                v["driverSetting"] = 0;
                v["secondaryRed"] = r; v["secondaryGreen"] = g; v["secondaryBlue"] = b;
                v["colorMode"] = 0;
                v["brightness"] = bright;
                v["speed"] = 3;
                v["direction"] = 0;
                v["effectModeType"] = 0;
                kb.WriteLedEffect(v);
            }

            LogWrite("setSolidColor " + r + "," + g + "," + b + " bright=" + bright + " keep=" + keepEffect);
            return new Dictionary<string, object> { { "mode", keepEffect ? -1 : 20 } };
        }

        // ================= software animations =================
        object AnimStart(Dictionary<string, object> p)
        {
            var kb = Kb();

            string name = (p != null && p.ContainsKey("name")) ? Convert.ToString(p["name"]) : "wave";
            int r = ToInt(p, "red"), g = ToInt(p, "green"), b = ToInt(p, "blue");
            if (r == 0 && g == 0 && b == 0) { r = 255; g = 45; b = 85; }
            int speed = ToInt(p, "speed"); if (speed < 1) speed = 3; if (speed > 6) speed = 6;
            int bright = ToInt(p, "brightness"); if (bright < 1) bright = 4; if (bright > 6) bright = 6;
            bool night = !(p != null && p.ContainsKey("night")) || ToBool(p, "night");
            int floor = ToInt(p, "floor"); if (floor < 5) floor = 22; if (floor > 70) floor = 70;

            if (_anim == null) _anim = new LedAnimator(kb, _lock);
            _anim.Stop();

            // the per-key block is only played back in "custom" mode
            var v = new Dictionary<string, object>();
            v["mode"] = 20;
            v["red"] = r; v["green"] = g; v["blue"] = b;
            v["driverSetting"] = 0;
            v["secondaryRed"] = r; v["secondaryGreen"] = g; v["secondaryBlue"] = b;
            v["colorMode"] = 0;
            v["brightness"] = 6;
            v["speed"] = 3;
            v["direction"] = 0;
            v["effectModeType"] = 0;
            kb.WriteLedEffect(v);

            _anim.Start(name, r, g, b, speed, bright, night, floor);
            LogWrite("animStart " + name + " " + r + "," + g + "," + b
                + " spd=" + speed + " br=" + bright + " night=" + night + "/" + floor);
            return _anim.Status();
        }

        void AnimStop()
        {
            if (_anim == null) return;
            if (_anim.Active) LogWrite("animStop " + _anim.Name);
            _anim.Stop();
        }

        object AnimStatus()
        {
            if (_anim == null)
                return new Dictionary<string, object> { { "running", false }, { "name", "" } };
            return _anim.Status();
        }

        /// <summary>Called from the form's FormClosing: stop the animator before
        /// the HID handles go away.</summary>
        public void Shutdown()
        {
            lock (_lock)
            {
                AnimStop();
                Disconnect();
                MouseDisconnect();
            }
        }

        /// <summary>Diagnostics: every write that reaches the device is timestamped,
        /// so an unexpected change can be traced back to a UI action.</summary>
        static void LogWrite(string what)
        {
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AjazzControl");
                Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "writes.log"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "  " + what + Environment.NewLine);
            }
            catch { }
        }

        /// <summary>
        /// Read-modify-write: the settings tab and the keyboard presets send only
        /// the fields they change, and everything else must stay untouched.
        /// </summary>
        object SetGameMode(Dictionary<string, object> p)
        {
            var kb = Kb();
            var cur = kb.ReadGameMode();
            if (p != null)
                foreach (var kv in p)
                    if (kv.Value != null) cur[kv.Key] = kv.Value;
            LogWrite("setGameMode gameMode=" + cur["gameMode"] + " nkro=" + cur["nkroSwitch"]);
            kb.WriteGameMode(cur);
            return kb.ReadGameMode();
        }

        // ================= mouse =================
        Aj139 Ms()
        {
            if (_ms == null) throw new Exception("Siçan qoşulmayıb");
            return _ms;
        }

        object MouseConnect()
        {
            if (_ms != null) return MouseReadAll();
            HidDeviceInfo found = null;
            foreach (var d in HidApi.Enumerate())
                if (d.Vid == 0xA8A5 && d.Pid == 0x2255 && d.UsagePage == 0xFF01 && d.InLen >= 64 && d.OutLen >= 64) { found = d; break; }
            if (found == null)
                throw new Exception("AJ139 V2 MC tapılmadı. 2.4G adapterini qoşun və siçanı hərəkət etdirin.");

            _msLink = new MouseLink(found);
            _msLink.Log += Emit;
            _ms = new Aj139(_msLink);
            return MouseReadAll();
        }

        void MouseDisconnect()
        {
            if (_msLink != null) { try { _msLink.Dispose(); } catch { } }
            _msLink = null; _ms = null;
        }

        object MouseReadAll()
        {
            var ms = Ms();
            var r = new Dictionary<string, object>();

            var info = new Dictionary<string, object>();
            try { info["version"] = ms.ReadVersion(); } catch { info["version"] = null; }
            try
            {
                var b = ms.ReadBattery();
                info["battery"] = b["battery"];
                info["charging"] = b["charging"];
            }
            catch { info["battery"] = null; info["charging"] = false; }
            try { info["online"] = ms.ReadOnline(); } catch { info["online"] = true; }
            r["info"] = info;

            r["config"] = ms.ReadConfig();
            r["keys"] = ms.ReadKeys();
            return r;
        }

        /// <summary>
        /// Reads the current config block, overlays the supplied fields and writes
        /// it back.  Working this way keeps the unknown/read-only bytes intact.
        /// </summary>
        object MouseSetConfig(Dictionary<string, object> p)
        {
            var ms = Ms();
            var cur = ms.ReadConfig();
            if (p != null)
                foreach (var kv in p)
                    if (kv.Value != null) cur[kv.Key] = kv.Value;
            ms.WriteConfig(cur);
            return ms.ReadConfig();
        }

        /// <summary>
        /// Sends the 0x21 light packet. The vendor driver only fills the mode byte,
        /// so the remaining bytes are exposed through <paramref name="layout"/> so
        /// the three plausible colour positions can be tried on real hardware.
        /// </summary>
        object MouseSetLight(Dictionary<string, object> p)
        {
            var ms = Ms();
            int mode = ToInt(p, "mode");
            int bright = ToInt(p, "brightness");
            int speed = ToInt(p, "speed");
            int r = ToInt(p, "red");
            int g = ToInt(p, "green");
            int b = ToInt(p, "blue");
            int layout = p.ContainsKey("layout") ? ToInt(p, "layout") : 0;

            if (layout == 1)
                ms.SetLightBytes(new int[] { 0, 0, 0, mode, r, g, b, bright, speed });
            else if (layout == 2)
                ms.SetLightBytes(new int[] { 0, 0, 0, mode, bright, speed, r, g, b });
            else
                ms.SetLight(mode, bright, speed, r, g, b);

            // the config block stores the mode as well, so keep the two in sync
            try
            {
                var cur = ms.ReadConfig();
                cur["lightMode"] = mode;
                ms.WriteConfig(cur);
            }
            catch { }

            return new Dictionary<string, object> { { "layout", layout }, { "mode", mode } };
        }

        object MouseProbe()
        {
            var r = new Dictionary<string, object>();
            foreach (var d in HidApi.Enumerate())
                if (d.Vid == 0xA8A5 && d.Pid == 0x2255)
                    r[d.UsagePage.ToString("X4")] = new Dictionary<string, object> {
                        { "usage", d.Usage }, { "in", d.InLen }, { "out", d.OutLen }, { "feat", d.FeatLen }, { "product", d.Product } };
            return r;
        }

        // ================= profiles on disk =================
        /// <summary>%LOCALAPPDATA%\AjazzControl\profiles</summary>
        public static string ProfilesDir()
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "AjazzControl", "profiles");
            Directory.CreateDirectory(dir);
            return dir;
        }

        static string SafeName(Dictionary<string, object> p)
        {
            object v;
            string name = (p != null && p.TryGetValue("name", out v) && v != null) ? Convert.ToString(v) : "";
            name = name.Trim();
            if (name.Length == 0) throw new Exception("Profil adı boşdur");
            foreach (char c in Path.GetInvalidFileNameChars())
                name = name.Replace(c, '_');
            name = name.Replace('\\', '_').Replace('/', '_');
            if (name.Length > 60) name = name.Substring(0, 60);
            return name;
        }

        object ProfileList()
        {
            var list = new List<Dictionary<string, object>>();
            foreach (var f in Directory.GetFiles(ProfilesDir(), "*.json"))
            {
                var fi = new FileInfo(f);
                list.Add(new Dictionary<string, object> {
                    { "name", Path.GetFileNameWithoutExtension(fi.Name) },
                    { "size", (int)fi.Length },
                    { "modified", fi.LastWriteTime.ToString("yyyy-MM-dd HH:mm") } });
            }
            list.Sort(delegate (Dictionary<string, object> a, Dictionary<string, object> b)
            {
                return string.Compare(Convert.ToString(a["name"]), Convert.ToString(b["name"]), StringComparison.OrdinalIgnoreCase);
            });
            return list;
        }

        object ProfileSave(Dictionary<string, object> p)
        {
            object data;
            if (p == null || !p.TryGetValue("data", out data) || data == null)
                throw new Exception("Yazılacaq məlumat yoxdur");
            string name = SafeName(p);
            string path = Path.Combine(ProfilesDir(), name + ".json");
            string json = _json.Serialize(data);
            File.WriteAllText(path, json, new UTF8Encoding(false));
            return new Dictionary<string, object> { { "path", path }, { "name", name } };
        }

        object ProfileLoad(Dictionary<string, object> p)
        {
            string name = SafeName(p);
            string path = Path.Combine(ProfilesDir(), name + ".json");
            if (!File.Exists(path)) throw new Exception("Profil tapılmadı: " + name);
            return _json.Deserialize<Dictionary<string, object>>(File.ReadAllText(path));
        }

        void ProfileDelete(Dictionary<string, object> p)
        {
            string name = SafeName(p);
            string path = Path.Combine(ProfilesDir(), name + ".json");
            if (File.Exists(path)) File.Delete(path);
        }

        void OpenProfilesFolder()
        {
            System.Diagnostics.Process.Start("explorer.exe", "\"" + ProfilesDir() + "\"");
        }

        // ================= status =================

        object Inventory()
        {
            var list = new List<object>();
            var seen = new HashSet<string>();
            foreach (var d in HidApi.Enumerate())
                if (d.Vid != 0 && seen.Add(d.Key))
                    list.Add(new { key=d.Key, name=d.Product, maker=d.Manufacturer });
            return list;
        }

        object Status()
        {
            var res = new Dictionary<string, object>();
            HidDeviceInfo kbInfo = null, mouseInfo = null;
            foreach (var d in HidApi.Enumerate())
            {
                if (d.Vid == 0x0C45 && d.Pid == 0x8033 && d.UsagePage == 0xFF68) kbInfo = d;
                if (d.Vid == 0xA8A5 && d.Pid == 0x2255 && d.UsagePage == 0xFF01 && d.InLen >= 64 && d.OutLen >= 64) mouseInfo = d;
            }
            res["keyboard"] = kbInfo == null ? null : (object)new Dictionary<string, object> {
                { "key", kbInfo.Key }, { "product", kbInfo.Product }, { "connected", _kb != null } };
            res["mouse"] = mouseInfo == null ? null : (object)new Dictionary<string, object> {
                { "key", mouseInfo.Key }, { "product", mouseInfo.Product }, { "connected", _ms != null } };
            return res;
        }

        // ---- param helpers ---------------------------------------------
        static int ToInt(Dictionary<string, object> p, string k)
        {
            object v; if (p != null && p.TryGetValue(k, out v) && v != null) return Convert.ToInt32(v); return 0;
        }
        static bool ToBool(Dictionary<string, object> p, string k)
        {
            object v; if (p != null && p.TryGetValue(k, out v) && v != null) return Convert.ToBoolean(v); return false;
        }
        static List<Dictionary<string, object>> Rows(Dictionary<string, object> p, string k)
        {
            object v;
            if (p == null || !p.TryGetValue(k, out v) || v == null) return new List<Dictionary<string, object>>();
            var list = new List<Dictionary<string, object>>();
            var arr = v as System.Collections.IEnumerable;
            if (arr != null && !(v is string))
                foreach (var item in arr)
                {
                    var d = item as Dictionary<string, object>;
                    if (d != null) list.Add(d);
                }
            return list;
        }
        static byte[] Bytes(Dictionary<string, object> p, string k)
        {
            object v;
            if (p == null || !p.TryGetValue(k, out v) || v == null) return new byte[0];
            var list = new List<byte>();
            var arr = v as System.Collections.IEnumerable;
            if (arr != null && !(v is string))
                foreach (var item in arr) list.Add(Convert.ToByte(item));
            return list.ToArray();
        }
    }
}


