// Arranged Mods - ponto de entrada
// Modo teste sem janela: AM_ROOT=<pasta que faz papel de %APPDATA%>  AM_CATALOG=<arquivo ou link>
//   AM_CMD="list;install|cobbleverse;switch|<nome>;new|<nome>|<versao>;props"
using System;
using System.Linq;
using System.Windows.Forms;

namespace ArrangedMods
{
    static class Program
    {
        [STAThread]
        static int Main()
        {
            string cmd = Environment.GetEnvironmentVariable("AM_CMD");
            if (!string.IsNullOrEmpty(cmd)) return Cli(cmd);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += (s, e) => MessageBox.Show("Erro inesperado: " + e.Exception.Message, "Arranged Mods", MessageBoxButtons.OK, MessageBoxIcon.Error);
            Application.Run(new MainForm());
            return 0;
        }

        static int Cli(string cmds)
        {
            int rc = 0;
            string warn;
            var catalog = Core.LoadCatalog(out warn);
            if (warn != null) Console.WriteLine("AVISO: " + warn);
            foreach (var c in cmds.Split(';'))
            {
                var a = c.Split('|');
                try
                {
                    var packs = Core.GetPacks(catalog);
                    Func<string, PackInfo> find = n => packs.First(p => p.Id == n || p.Name == n);
                    switch (a[0])
                    {
                        case "list":
                            string act = TLauncherProps.ActiveDir();
                            foreach (var p in packs)
                                Console.WriteLine("{0} {1} | {2} | {3} | {4}", Paths.Norm(p.Dir) == act ? "*" : " ", p.Name, p.Status, p.Version, p.Dir);
                            break;
                        case "install":
                            Core.Install(find(a[1]), t => Console.WriteLine("  " + t), (n, total, name) => { if (n % 40 == 0) Console.WriteLine("  [{0}/{1}] {2}", n, total, name); });
                            break;
                        case "switch": Core.Switch(find(a[1])); Console.WriteLine("trocado para " + a[1]); break;
                        case "new": Core.NewPersonalPack(a[1], a.Length > 2 ? a[2] : "", packs); Console.WriteLine("criado " + a[1]); break;
                        case "props": Console.WriteLine("gamedir={0} | versao={1}", TLauncherProps.Get("minecraft.gamedir"), TLauncherProps.Get("login.version.game")); break;
                    }
                }
                catch (Exception e) { Console.WriteLine("ERRO: " + e.Message); rc = 1; }
            }
            return rc;
        }
    }
}
