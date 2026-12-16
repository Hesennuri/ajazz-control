using System;
using System.Text;

namespace Ajazz
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            try
            {
                if (Console.IsOutputRedirected)
                {
                    var sw = new System.IO.StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false));
                    sw.AutoFlush = true;
                    Console.SetOut(sw);
                }
                else Console.OutputEncoding = Encoding.UTF8;
            }
            catch { }
            if (args.Length > 0 && args[0] == "--cli")
            {
                Environment.Exit(Cli.Run(args));
                return;
            }
            if (args.Length > 0 && args[0] == "--mouse")
            {
                Environment.Exit(Cli.RunMouse(args));
                return;
            }
            Gui.Run(args);
        }
    }
}
