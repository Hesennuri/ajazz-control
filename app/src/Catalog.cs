using System;
using System.IO;
using System.Diagnostics;
using System.Web.Script.Serialization;
using System.Collections.Generic;

namespace Ajazz {
    static class Catalog {
        static readonly Dictionary<string,object>[] Rows = new JavaScriptSerializer()
            .Deserialize<Dictionary<string,object>[]>(File.ReadAllText(
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ui","drivers.json")));

        public static bool Open(int index) {
            var row=Rows[index];
            var uri=new Uri((string)row["url"]);
            if(uri.Scheme!="https" || !String.IsNullOrEmpty(uri.UserInfo))
                throw new InvalidDataException("Etibarsız ünvan");
            if((string)row["kind"]=="file") {
                if(uri.Host!="download.s21i.co99.net") throw new InvalidDataException();
                Process.Start(new ProcessStartInfo(uri.AbsoluteUri){UseShellExecute=true});
            } else {
                foreach(var folder in new[]{Environment.SpecialFolder.ProgramFilesX86,Environment.SpecialFolder.ProgramFiles}) {
                    var edge=Path.Combine(Environment.GetFolderPath(folder),"Microsoft","Edge","Application","msedge.exe");
                    if(!File.Exists(edge)) continue;
                    Process.Start(new ProcessStartInfo(edge,"--app=\""+uri.AbsoluteUri+"\""){UseShellExecute=false});
                    return true;
                }
                Process.Start(new ProcessStartInfo(uri.AbsoluteUri){UseShellExecute=true});
            }
            return true;
        }
    }
}
