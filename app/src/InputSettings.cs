using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Ajazz {
    internal static class InputSettings {
        [DllImport("user32.dll", EntryPoint="SystemParametersInfoW", SetLastError=true)]
        static extern bool Read(uint action, uint param, out int value, uint flags);
        [DllImport("user32.dll", EntryPoint="SystemParametersInfoW", SetLastError=true)]
        static extern bool Write(uint action, uint param, IntPtr value, uint flags);

        static int Get(uint action) {
            int value;
            if(!Read(action,0,out value,0)) throw new Win32Exception();
            return value;
        }

        public static object Current() {
            return new { pointer=Get(0x70), repeat=Get(0x0A), delay=Get(0x16) };
        }

        public static object Change(Dictionary<string,object> p) {
            int v=Convert.ToInt32(p["value"]);
            bool ok;
            // Only the field explicitly changed by the user is written.
            switch((string)p["field"]) {
                case "pointer": ok=v>=1 && v<=20 && Write(0x71,0,new IntPtr(v),3); break;
                case "repeat": ok=v>=0 && v<=31 && Write(0x0B,(uint)v,IntPtr.Zero,3); break;
                case "delay": ok=v>=0 && v<=3 && Write(0x17,(uint)v,IntPtr.Zero,3); break;
                default: throw new ArgumentException();
            }
            if(!ok) throw new InvalidOperationException("Windows ayarı dəyişmədi");
            return Current();
        }
    }
}
