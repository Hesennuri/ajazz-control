using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Ajazz
{
    // Core Audio endpoints are identified by Windows IDs, never by list position.
    internal static class Audio
    {
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator {}
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Devices {
            void EnumAudioEndpoints(int flow, int mask, out Collection items);
            void Default(int flow, int role, out Device d);
            void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out Device d);
        }
        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Collection { void Count(out int n); void Item(int i, out Device d); }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Device {
            void Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object obj);
            void OpenPropertyStore(int mode, out Store store);
            void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        }
        [StructLayout(LayoutKind.Sequential)] struct Key { public Guid fmt; public int pid; }
        [StructLayout(LayoutKind.Explicit, Size=24)] struct Value {
            [FieldOffset(0)] public ushort type;
            [FieldOffset(8)] public IntPtr text;
        }
        [DllImport("ole32.dll")] static extern int PropVariantClear(ref Value value);
        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Store { void Count(out int n); void At(int i,out Key key); void GetValue(ref Key key,out Value value); }
        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Volume {
            void Register(IntPtr p); void Unregister(IntPtr p); void Channels(out int n);
            void SetDb(float v,IntPtr ctx); void SetLevel(float v,IntPtr ctx);
            void GetDb(out float v); void GetLevel(out float v);
            void SetChannel(int i,float v,IntPtr ctx); void SetScalar(int i,float v,IntPtr ctx);
            void Channel(int i,out float v); void Scalar(int i,out float v);
            void SetMute(int mute,IntPtr ctx); void GetMute(out int mute);
        }
        static Volume Open(Device d) {
            object obj;
            Guid iid=typeof(Volume).GUID;
            d.Activate(ref iid,23,IntPtr.Zero,out obj);
            return (Volume)obj;
        }
        static void Release(object obj) { if(obj!=null) Marshal.ReleaseComObject(obj); }

        public static object List() {
            var rows=new List<object>();
            Devices devices=(Devices)new Enumerator();
            try {
                for(int flow=0;flow<2;flow++) {
                    Collection items;
                    devices.EnumAudioEndpoints(flow,1,out items);
                    try {
                        int n; items.Count(out n);
                        for(int i=0;i<n;i++) {
                            Device d=null; Store store=null; Volume volume=null;
                            try {
                                items.Item(i,out d);
                                string id; d.GetId(out id);
                                d.OpenPropertyStore(0,out store);
                                var key=new Key{fmt=new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"),pid=14};
                                Value value; store.GetValue(ref key,out value);
                                string name;
                                try { name=value.type==31?Marshal.PtrToStringUni(value.text):id; }
                                finally { PropVariantClear(ref value); }
                                volume=Open(d);
                                float level; int mute;
                                volume.GetLevel(out level); volume.GetMute(out mute);
                                rows.Add(new { id, name, flow, level=(int)Math.Round(level*100), mute=mute!=0 });
                            } catch(COMException) { /* endpoint removed or unavailable */ }
                            finally { Release(volume); Release(store); Release(d); }
                        }
                    } finally { Release(items); }
                }
            } finally { Release(devices); }
            return rows;
        }
        public static bool Set(Dictionary<string,object> p) {
            Devices devices=(Devices)new Enumerator();
            Device d=null; Volume volume=null;
            try {
                devices.GetDevice((string)p["id"],out d);
                volume=Open(d);
                if(p.ContainsKey("mute")) volume.SetMute((bool)p["mute"]?1:0,IntPtr.Zero);
                else {
                    int level=Convert.ToInt32(p["level"]);
                    if(level<0 || level>100) throw new ArgumentOutOfRangeException();
                    volume.SetLevel(level/100f,IntPtr.Zero);
                }
                return true;
            } finally { Release(volume); Release(d); Release(devices); }
        }
    }
}
