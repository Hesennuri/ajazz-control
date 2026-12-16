using System;
using System.Collections.Generic;
using System.Text;
using System.Web.Script.Serialization;

namespace Ajazz
{
    public static class Cli
    {
        public static string Json(object o)
        {
            var s = new JavaScriptSerializer();
            s.MaxJsonLength = 8 * 1024 * 1024;
            return s.Serialize(o);
        }

        public static HidDeviceInfo FindKeyboard()
        {
            var all = HidApi.Enumerate();
            foreach (var d in all)
            {
                if (d.Vid == 0x0C45 && d.Pid == 0x8033 && d.UsagePage == 0xFF68) return d;
            }
            return null;
        }

        public static HidDeviceInfo FindMouse()
        {
            foreach (var d in HidApi.Enumerate())
            {
                if (d.Vid != 0xA8A5 || d.Pid != 0x2255 || d.UsagePage != 0xFF01) continue;
                if (d.InLen >= 64 && d.OutLen >= 64) return d;
            }
            return null;
        }

        public static int RunMouse(string[] args)
        {
            string what = args.Length > 1 ? args[1] : "info";
            var info = FindMouse();
            if (info == null) { Console.WriteLine("{\"error\":\"mouse not found\"}"); return 1; }

            Console.WriteLine("# device: " + info.Key + " usagePage=0x" + info.UsagePage.ToString("X4") + " out=" + info.OutLen + " in=" + info.InLen);
            using (var link = new MouseLink(info))
            {
                if (args.Length > 2 && args[2] == "-v") link.Debug = true;
                link.Log += s => Console.WriteLine("   " + s);
                var ms = new Aj139(link);

                try
                {
                    if (what == "info" || what == "all")
                    {
                        Console.WriteLine("VERSION   : " + ms.ReadVersion());
                        Console.WriteLine("BATTERY   : " + Json(ms.ReadBattery()));
                        Console.WriteLine("ONLINE    : " + ms.ReadOnline());
                    }
                    if (what == "config" || what == "all")
                        Console.WriteLine("CONFIG    : " + Json(ms.ReadConfig()));
                    if (what == "keys" || what == "all")
                        foreach (var k in ms.ReadKeys()) Console.WriteLine("KEY       : " + Json(k));

                    if (what == "lod")
                    {
                        var c = ms.ReadConfig();
                        c["lod"] = int.Parse(args[2]);
                        ms.WriteConfig(c);
                        Console.WriteLine("CONFIG    : " + Json(ms.ReadConfig()));
                    }
                    if (what == "rate")
                    {
                        var c = ms.ReadConfig();
                        c["reportRateIndex"] = int.Parse(args[2]);
                        ms.WriteConfig(c);
                        Console.WriteLine("CONFIG    : " + Json(ms.ReadConfig()));
                    }
                    if (what == "dpi")
                    {
                        var c = ms.ReadConfig();
                        c["dpi" + args[2]] = int.Parse(args[3]);
                        ms.WriteConfig(c);
                        Console.WriteLine("CONFIG    : " + Json(ms.ReadConfig()));
                    }
                    if (what == "active")
                    {
                        var c = ms.ReadConfig();
                        c["dpiIndex"] = int.Parse(args[2]) - 1;
                        ms.WriteConfig(c);
                        Console.WriteLine("CONFIG    : " + Json(ms.ReadConfig()));
                    }
                    if (what == "keys-default")
                    {
                        var rows = new List<Dictionary<string, object>>();
                        int[,] def = new int[,] {
                            {32,1,0,0},{32,2,0,0},{32,4,0,0},{32,8,0,0},
                            {32,16,0,0},{33,85,0,0},{33,56,1,0},{33,56,255,0} };
                        for (int i = 0; i < 8; i++)
                            rows.Add(new Dictionary<string, object> {
                                { "index", i }, { "type", def[i,0] }, { "code1", def[i,1] },
                                { "code2", def[i,2] }, { "code3", def[i,3] } });
                        ms.WriteKeys(rows);
                        foreach (var k in ms.ReadKeys()) Console.WriteLine("KEY       : " + Json(k));
                    }
                    if (what == "light")
                    {
                        ms.SetLightMode(int.Parse(args[2]));
                        Console.WriteLine("LIGHT     : mode " + args[2] + " göndərildi");
                    }
                    if (what == "lightset")
                    {
                        int mode = args.Length > 2 ? int.Parse(args[2]) : 1;
                        int bright = args.Length > 3 ? int.Parse(args[3]) : 5;
                        int speed = args.Length > 4 ? int.Parse(args[4]) : 5;
                        int r = args.Length > 5 ? int.Parse(args[5]) : 255;
                        int g = args.Length > 6 ? int.Parse(args[6]) : 0;
                        int b = args.Length > 7 ? int.Parse(args[7]) : 0;
                        ms.SetLight(mode, bright, speed, r, g, b);
                        Console.WriteLine("LIGHTSET  : mode=" + mode + " parlaqlıq=" + bright
                            + " sürət=" + speed + " rgb=" + r + "," + g + "," + b);
                    }
                    if (what == "lightraw")
                    {
                        var vals = new List<int>();
                        for (int i = 2; i < args.Length; i++) vals.Add(Convert.ToInt32(args[i], 16));
                        ms.SetLightBytes(vals.ToArray());
                        var hex = new List<string>();
                        foreach (var v in vals) hex.Add(v.ToString("X2"));
                        Console.WriteLine("LIGHTRAW  : t[8..] = " + string.Join(" ", hex.ToArray()));
                    }
                    if (what == "lighttest")
                    {
                        // 0x21 paketində rəngin hansı baytlarda olduğunu tapmaq üçün
                        // növbəli sınaq. Hər addım 2.2 saniyə gözləyir ki, insan
                        // siçanın işığına baxa bilsin.
                        Action<string, int[]> step = (label, bytes) =>
                        {
                            Console.WriteLine("ADDIM     : " + label);
                            ms.SetLightBytes(bytes);
                            System.Threading.Thread.Sleep(2200);
                        };
                        step("1) mode 0 (söndür)", new int[] { 0, 0, 0, 0, 0, 0 });
                        step("2) mode 1, R/G/B t[8..10] = QIRMIZI", new int[] { 255, 0, 0, 1, 5, 5 });
                        step("3) mode 1, R/G/B t[8..10] = YAŞIL", new int[] { 0, 255, 0, 1, 5, 5 });
                        step("4) mode 1, R/G/B t[8..10] = MAVİ", new int[] { 0, 0, 255, 1, 5, 5 });
                        step("5) mode 1, R/G/B t[12..14] = QIRMIZI", new int[] { 0, 0, 0, 1, 255, 0 });
                        step("6) mode 1, R/G/B t[14..16] = QIRMIZI", new int[] { 0, 0, 0, 1, 5, 5, 255, 0, 0 });
                        step("7) mode 2 (nəfəs), R/G/B t[8..10] = QIRMIZI", new int[] { 255, 0, 0, 2, 5, 5 });
                        step("8) bərpa: mode 1, ağ", new int[] { 255, 255, 255, 1, 5, 5 });
                        Console.WriteLine("BITDI     : hansı addımda rəng dəyişdi?");
                    }
                    Console.WriteLine("OK");
                    return 0;
                }
                catch (Exception ex)
                {
                    Console.WriteLine("XƏTA: " + ex.Message);
                    return 2;
                }
            }
        }

        /// <summary>End-to-end test of the UI path: JSON bridge -> animator.</summary>
        static int RunAnimRpc(string[] args)
        {
            string name = args.Length > 2 ? args[2] : "wave";
            int secs = args.Length > 3 ? int.Parse(args[3]) : 5;
            var br = new Bridge();
            try
            {
                Console.WriteLine("CONNECT   : " + br.Handle("{\"id\":1,\"method\":\"connect\",\"params\":{}}"));
                string req = "{\"id\":2,\"method\":\"animStart\",\"params\":{\"name\":\"" + name
                    + "\",\"red\":255,\"green\":45,\"blue\":85,\"speed\":3,\"brightness\":4,"
                    + "\"night\":true,\"floor\":22}}";
                Console.WriteLine("START     : " + br.Handle(req));
                System.Threading.Thread.Sleep(secs * 1000);
                Console.WriteLine("STATUS    : " + br.Handle("{\"id\":3,\"method\":\"animStatus\",\"params\":{}}"));
                Console.WriteLine("STOP      : " + br.Handle("{\"id\":4,\"method\":\"animStop\",\"params\":{}}"));
            }
            catch (Exception ex)
            {
                Console.WriteLine("XƏTA: " + ex.Message);
                return 2;
            }
            finally { br.Shutdown(); }
            return 0;
        }

        public static int Run(string[] args)
        {
            string what = args.Length > 1 ? args[1] : "info";
            if (what == "animrpc") return RunAnimRpc(args);
            var info = FindKeyboard();
            if (info == null) { Console.WriteLine("{\"error\":\"keyboard not found\"}"); return 1; }

            Console.WriteLine("# device: " + info.Key + " usagePage=0x" + info.UsagePage.ToString("X4") + " out=" + info.OutLen + " in=" + info.InLen);
            using (var link = new DeviceLink(info))
            {
                if (args.Length > 2 && args[2] == "-v") link.Debug = true;
                link.Log += s => Console.WriteLine("   " + s);
                var kb = new Ak820(link);

                try
                {
                    var result = new Dictionary<string, object>();
                    result["device"] = new Dictionary<string, object> {
                        { "key", info.Key }, { "product", info.Product }, { "usagePage", info.UsagePage }
                    };
                    var di = kb.ReadInfo();
                    result["info"] = di;
                    Console.WriteLine("INFO      : " + Json(di));

                    if (what == "info" || what == "all")
                    {
                        var gm = kb.ReadGameMode();
                        result["gameMode"] = gm;
                        Console.WriteLine("GAMEMODE  : " + Json(gm));
                    }
                    if (what == "led" || what == "all")
                    {
                        var led = kb.ReadLedEffect();
                        result["led"] = led;
                        Console.WriteLine("LED       : " + Json(led));
                    }
                    if (what == "trigger" || what == "all")
                    {
                        // this firmware (AK820 Max Ultra v1.31) does not answer the
                        // legacy 0x1E command — keep going instead of aborting "all"
                        try
                        {
                            var tr = kb.ReadTriggers();
                            var nz = tr.FindAll(x => (int)x["triggerPoint"] > 0 || (int)x["releasePoint"] > 0 || (bool)x["fastTrigger"] || (int)x["axisType"] > 0);
                            result["triggers"] = tr;
                            Console.WriteLine("TRIGGER   : " + nz.Count + " qeyri-default düymə");
                            foreach (var x in nz) Console.WriteLine("   " + Json(x));
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine("TRIGGER   : dəstəklənmir (" + ex.Message + ")");
                        }
                    }
                    if (what == "rt" || what == "all")
                    {
                        var rt = kb.ReadAxisRT();
                        var nz = rt.FindAll(x => (bool)x["wholeFast"] || (bool)x["rampage"] || (double)x["pressRT"] > 0 || (double)x["releaseRT"] > 0);
                        result["axisRT"] = rt;
                        Console.WriteLine("AXIS RT   : " + rt.Count + " slot, " + nz.Count + " qeyri-default");
                        for (int i = 0; i < 12 && i < rt.Count; i++) Console.WriteLine("   " + Json(rt[i]));
                    }
                    if (what == "rtdump")
                    {
                        // compact dump: only real magnetic switches (axisType == 1)
                        var rt = kb.ReadAxisRT();
                        var groups = new Dictionary<string, List<int>>();
                        int switches = 0;
                        var line = new StringBuilder();
                        for (int i = 0; i < rt.Count; i++)
                        {
                            var r = rt[i];
                            if ((int)r["axisType"] != 1) continue;
                            switches++;
                            string key = r["stroke"] + "/" + r["pressRT"] + "/" + r["releaseRT"]
                                + ((bool)r["wholeFast"] ? "/F" : "") + ((bool)r["rampage"] ? "/R" : "");
                            List<int> idx;
                            if (!groups.TryGetValue(key, out idx)) { idx = new List<int>(); groups[key] = idx; }
                            idx.Add(i);
                        }
                        Console.WriteLine("RTDUMP    : " + switches + " maqnit açar, " + groups.Count + " fərqli qrup");
                        foreach (var g in groups)
                        {
                            line.Length = 0;
                            line.Append("   ").Append(g.Key.PadRight(18)).Append(" -> ");
                            for (int i = 0; i < g.Value.Count; i++)
                            {
                                if (i > 0) line.Append(',');
                                line.Append(g.Value[i]);
                            }
                            Console.WriteLine(line.ToString());
                        }
                    }
                    if (what == "setrt" || what == "setmode")
                    {
                        var rt = kb.ReadAxisRT();
                        double stroke = 1.5, press = 0, rel = 0;
                        bool fast = false;
                        string label = what;
                        if (what == "setmode")
                        {
                            string id = args.Length > 2 ? args[2] : "";
                            label = id;
                            if (id == "standard") { stroke = 1.5; press = 0; rel = 0; fast = false; }
                            else if (id == "game") { stroke = 1.0; press = 0.10; rel = 0.10; fast = true; }
                            else if (id == "typing") { stroke = 2.0; press = 0; rel = 0; fast = false; }
                            else if (id == "office") { stroke = 2.5; press = 0; rel = 0; fast = false; }
                            else if (id == "rapid") { stroke = 1.2; press = 0.05; rel = 0.05; fast = true; }
                            else { Console.WriteLine("REJIM     : standard | game | typing | office | rapid"); return 3; }
                        }
                        else
                        {
                            if (args.Length > 2) stroke = double.Parse(args[2], System.Globalization.CultureInfo.InvariantCulture);
                            if (args.Length > 3) press = double.Parse(args[3], System.Globalization.CultureInfo.InvariantCulture);
                            if (args.Length > 4) rel = double.Parse(args[4], System.Globalization.CultureInfo.InvariantCulture);
                            if (args.Length > 5) fast = args[5] == "1" || args[5] == "true";
                        }
                        int n = 0;
                        foreach (var r in rt)
                        {
                            if ((int)r["axisType"] != 1) continue;
                            r["stroke"] = stroke;
                            r["pressRT"] = press;
                            r["releaseRT"] = rel;
                            r["wholeFast"] = fast;
                            n++;
                        }
                        kb.WriteAxisRT(rt);
                        Console.WriteLine("SETRT     : " + n + " açar -> " + label + " stroke=" + stroke
                            + " pressRT=" + press + " releaseRT=" + rel + " wholeFast=" + fast);
                    }
                    if (what == "ledset")
                    {
                        // --cli ledset <mode> <r> <g> <b> <colorMode> <bright> <speed> <dir> [effectModeType]
                        var v = new Dictionary<string, object>();
                        v["mode"] = args.Length > 2 ? int.Parse(args[2]) : 1;
                        v["red"] = args.Length > 3 ? int.Parse(args[3]) : 255;
                        v["green"] = args.Length > 4 ? int.Parse(args[4]) : 255;
                        v["blue"] = args.Length > 5 ? int.Parse(args[5]) : 255;
                        v["colorMode"] = args.Length > 6 ? int.Parse(args[6]) : 0;
                        v["brightness"] = args.Length > 7 ? int.Parse(args[7]) : 5;
                        v["speed"] = args.Length > 8 ? int.Parse(args[8]) : 3;
                        v["direction"] = args.Length > 9 ? int.Parse(args[9]) : 0;
                        v["effectModeType"] = args.Length > 10 ? int.Parse(args[10]) : 0;
                        v["driverSetting"] = 0;
                        v["secondaryRed"] = 0; v["secondaryGreen"] = 0; v["secondaryBlue"] = 0;
                        kb.WriteLedEffect(v);
                        var back = kb.ReadLedEffect();
                        Console.WriteLine("LEDSET    : " + Json(back));
                    }
                    if (what == "ledfill")
                    {
                        // --cli ledfill <r> <g> <b> [bright] — butun LED-leri tek renge boyayir
                        int rr = args.Length > 2 ? int.Parse(args[2]) : 255;
                        int gg = args.Length > 3 ? int.Parse(args[3]) : 0;
                        int bb = args.Length > 4 ? int.Parse(args[4]) : 0;
                        int br = args.Length > 5 ? int.Parse(args[5]) : 5;
                        var rows = new List<Dictionary<string, object>>();
                        for (int i = 0; i < 128; i++)
                            rows.Add(new Dictionary<string, object> {
                                { "ledId", i }, { "red", rr }, { "green", gg }, { "blue", bb } });
                        kb.WriteCustomLed(rows);
                        var v = new Dictionary<string, object>();
                        v["mode"] = 128; v["red"] = rr; v["green"] = gg; v["blue"] = bb;
                        v["driverSetting"] = 0;
                        v["secondaryRed"] = 0; v["secondaryGreen"] = 0; v["secondaryBlue"] = 0;
                        v["colorMode"] = 0; v["brightness"] = br; v["speed"] = 3;
                        v["direction"] = 0; v["effectModeType"] = 0;
                        kb.WriteLedEffect(v);
                        var back = kb.ReadCustomLed();
                        Console.WriteLine("LEDFILL   : yazildi " + rr + "," + gg + "," + bb
                            + "  oxundu[0]=" + back[0]["red"] + "," + back[0]["green"] + "," + back[0]["blue"]
                            + "  oxundu[40]=" + back[40]["red"] + "," + back[40]["green"] + "," + back[40]["blue"]);
                        Console.WriteLine("LEDSET    : " + Json(kb.ReadLedEffect()));
                    }
                    if (what == "bench")
                    {
                        // --cli bench [frames] — per-key bloka yazma sürətini ölçür
                        int frames = args.Length > 2 ? int.Parse(args[2]) : 20;
                        var rows = new List<Dictionary<string, object>>();
                        for (int i = 0; i < 128; i++)
                            rows.Add(new Dictionary<string, object> {
                                { "ledId", i }, { "red", 255 }, { "green", 40 }, { "blue", 90 } });
                        var sw = System.Diagnostics.Stopwatch.StartNew();
                        for (int f = 0; f < frames; f++) kb.WriteCustomLed(rows);
                        sw.Stop();
                        double per = sw.Elapsed.TotalMilliseconds / frames;
                        Console.WriteLine("BENCH     : " + frames + " frame, " + sw.ElapsedMilliseconds
                            + " ms, " + per.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
                            + " ms/frame (~" + (int)(1000.0 / per) + " fps)");
                    }
                    if (what == "bench2")
                    {
                        // --cli bench2 [frames] — ACK gözləmədən yazma sürəti
                        int frames = args.Length > 2 ? int.Parse(args[2]) : 30;
                        var rows = new List<Dictionary<string, object>>();
                        for (int i = 0; i < 128; i++)
                            rows.Add(new Dictionary<string, object> {
                                { "ledId", i }, { "red", 12 }, { "green", 200 }, { "blue", 77 } });
                        var sw = System.Diagnostics.Stopwatch.StartNew();
                        for (int f = 0; f < frames; f++) kb.WriteCustomLedFast(rows);
                        sw.Stop();
                        double per = sw.Elapsed.TotalMilliseconds / frames;
                        Console.WriteLine("BENCH2    : " + frames + " frame, " + sw.ElapsedMilliseconds
                            + " ms, " + per.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
                            + " ms/frame (~" + (int)(1000.0 / per) + " fps)");
                        System.Threading.Thread.Sleep(400);
                        var back = kb.ReadCustomLed();
                        Console.WriteLine("YOXLAMA   : oxundu[0]=" + back[0]["red"] + "," + back[0]["green"] + ","
                            + back[0]["blue"] + "  oxundu[64]=" + back[64]["red"] + "," + back[64]["green"]
                            + "," + back[64]["blue"]);
                    }
                    if (what == "bench3")
                    {
                        // --cli bench3 — tək 56 baytlıq hissəni yazmaq işləyirmi?
                        var all = new List<Dictionary<string, object>>();
                        for (int i = 0; i < 128; i++)
                            all.Add(new Dictionary<string, object> {
                                { "ledId", i }, { "red", 10 }, { "green", 10 }, { "blue", 120 } });
                        kb.WriteCustomLedFast(all);
                        System.Threading.Thread.Sleep(250);
                        var part = new List<Dictionary<string, object>>();
                        for (int i = 0; i < 128; i++)
                            part.Add(new Dictionary<string, object> {
                                { "ledId", i }, { "red", (i >= 14 && i < 28) ? 250 : 10 },
                                { "green", (i >= 14 && i < 28) ? 200 : 10 },
                                { "blue", (i >= 14 && i < 28) ? 0 : 120 } });
                        var sw = System.Diagnostics.Stopwatch.StartNew();
                        kb.WriteCustomLedChunk(part, 1);
                        sw.Stop();
                        System.Threading.Thread.Sleep(250);
                        var back = kb.ReadCustomLed();
                        Console.WriteLine("BENCH3    : chunk yazma " + sw.ElapsedMilliseconds + " ms");
                        Console.WriteLine("YOXLAMA   : led14=" + back[14]["red"] + "," + back[14]["green"] + ","
                            + back[14]["blue"] + "  led0=" + back[0]["red"] + "," + back[0]["green"] + ","
                            + back[0]["blue"] + "  led64=" + back[64]["red"] + "," + back[64]["green"] + ","
                            + back[64]["blue"]);
                    }
                    if (what == "anim")
                    {
                        // --cli anim [ad] [saniyə] — proqram animasiyasını sınaqdan keçirir
                        string aname = args.Length > 2 ? args[2] : "wave";
                        int secs = args.Length > 3 ? int.Parse(args[3]) : 6;
                        var v = new Dictionary<string, object>();
                        v["mode"] = 20;
                        v["red"] = 255; v["green"] = 45; v["blue"] = 85;
                        v["brightness"] = 6; v["speed"] = 3;
                        v["colorMode"] = 0; v["direction"] = 0; v["effectModeType"] = 0;
                        kb.WriteLedEffect(v);
                        var an = new LedAnimator(kb, new object());
                        an.Start(aname, 255, 45, 85, 3, 4, true, 22);
                        System.Threading.Thread.Sleep(secs * 1000);
                        an.Stop();
                        Console.WriteLine("ANIM      : " + aname + " " + secs + " s, "
                            + an.Frames + " kadr (~" + (an.Frames / secs) + " fps)");
                        System.Threading.Thread.Sleep(300);
                        var back = kb.ReadCustomLed();
                        Console.WriteLine("YOXLAMA   : led0=" + back[0]["red"] + "," + back[0]["green"] + "," + back[0]["blue"]
                            + "  led34=" + back[34]["red"] + "," + back[34]["green"] + "," + back[34]["blue"]
                            + "  led83=" + back[83]["red"] + "," + back[83]["green"] + "," + back[83]["blue"]);
                    }
                    if (what == "allrgb")
                    {
                        // 0x33 GET_ALL_LIGHTS_RGB — real per-LED colours the firmware is
                        // currently driving (512 bayt: ledId,r,g,b x128)
                        var req = new byte[512];
                        for (int i = 0; i < 128; i++) req[i * 4] = (byte)i;
                        var d = kb.Link.Request(Ak820.CMD_GET_ALL_RGB, 512, req, 0, 2000, 2);
                        int shown = 0;
                        for (int i = 0; i < 128; i++)
                        {
                            int t = i * 4;
                            if (d[t + 1] == 0 && d[t + 2] == 0 && d[t + 3] == 0) continue;
                            Console.WriteLine("LED " + d[t] + " = " + d[t + 1] + "," + d[t + 2] + "," + d[t + 3]);
                            shown++;
                        }
                        Console.WriteLine("ALLRGB    : " + shown + " yanan LED");
                    }
                    if (what == "keys")
                    {
                        var keys = kb.ReadKeys();
                        var nz = keys.FindAll(x => (int)x["pageType"] != 0 || (int)x["param1"] != 0 || (int)x["param2"] != 0 || (int)x["param3"] != 0);
                        result["keys"] = keys;
                        Console.WriteLine("KEYS      : " + nz.Count + " remap edilmiş düymə");
                        foreach (var x in nz) Console.WriteLine("   " + Json(x));
                    }
                    if (what == "leds")
                    {
                        var leds = kb.ReadCustomLed();
                        result["customLed"] = leds;
                        Console.WriteLine("CUSTOM LED: ilk 8 -> " + Json(leds.GetRange(0, 8)));
                    }
                    if (what == "macros")
                    {
                        var macros = kb.ReadMacros();
                        int used = 0;
                        foreach (var m in macros)
                        {
                            var acts = m["actions"] as List<Dictionary<string, object>>;
                            if (acts == null || acts.Count == 0) continue;
                            used++;
                            Console.WriteLine("MACRO " + m["macroId"] + " (" + acts.Count + " addım): " + Json(acts));
                        }
                        Console.WriteLine("MACROS    : " + used + " dolu slot");
                    }
                    Console.WriteLine("OK");
                    return 0;
                }
                catch (Exception ex)
                {
                    Console.WriteLine("XƏTA: " + ex.Message);
                    return 2;
                }
            }
        }
    }
}

