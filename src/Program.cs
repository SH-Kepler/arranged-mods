// Arranged Mods - ponto de entrada
// Modo teste sem janela: AM_ROOT=<pasta que faz papel de %APPDATA%>  AM_CATALOG=<arquivo ou link>
//   AM_CMD="list;install|cobbleverse;switch|<nome>;new|<nome>|<versao>;rename|<nome>|<novo>;props"
using System;
using System.Linq;
using System.Threading;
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

            // uma copia so por vez (duas instalacoes juntas brigariam pelos mesmos arquivos)
            bool first;
            using (var mutex = new Mutex(true, "ArrangedMods-" + Paths.Norm(Paths.Root).GetHashCode(), out first))
            {
                if (!first)
                {
                    MessageBox.Show("O Arranged Mods já está aberto. Procure a janela dele na barra de tarefas.", "Arranged Mods", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return 0;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += (s, e) => MessageBox.Show("Erro inesperado: " + e.Exception.Message, "Arranged Mods", MessageBoxButtons.OK, MessageBoxIcon.Error);
                AppDomain.CurrentDomain.UnhandledException += (s, e) =>
                {
                    try { MessageBox.Show("Erro inesperado: " + ((Exception)e.ExceptionObject).Message, "Arranged Mods", MessageBoxButtons.OK, MessageBoxIcon.Error); } catch { }
                };
                Application.Run(new MainForm());
                GC.KeepAlive(mutex);
            }
            return 0;
        }

        static int Cli(string cmds)
        {
            int rc = 0;
            string warn; bool mustUpdate;
            var catalog = Core.LoadCatalog(out warn, out mustUpdate);
            if (warn != null) Console.WriteLine("AVISO: " + warn);
            if (mustUpdate) Console.WriteLine("AVISO: programa precisa ser atualizado");
            foreach (var c in cmds.Split(';'))
            {
                var a = c.Split('|');
                try
                {
                    var packs = Core.GetPacks(catalog);
                    Func<string, PackInfo> find = n =>
                    {
                        var f = packs.FirstOrDefault(p => p.Id == n || p.Name == n);
                        if (f == null) throw new UserMessageException("modpack não encontrado: " + n);
                        return f;
                    };
                    switch (a[0])
                    {
                        case "list":
                            string act = TLauncherProps.ActiveDir();
                            foreach (var p in packs)
                                Console.WriteLine("{0} {1} | {2} | {3} | {4}", Paths.Norm(p.Dir) == act ? "*" : " ", p.Name, p.Status, p.Version, p.Dir);
                            break;
                        case "install":
                            Core.Install(find(a[1]), t => Console.WriteLine("  " + t), (n, total, name) => { if (n % 40 == 0 && n > 0) Console.WriteLine("  [{0}/{1}] {2}", n, total, name); });
                            break;
                        case "switch": Core.Switch(find(a[1])); Console.WriteLine("trocado para " + a[1]); break;
                        case "new": Core.NewPersonalPack(a[1], a.Length > 2 ? a[2] : "", packs); Console.WriteLine("criado " + a[1]); break;
                        case "rename": { var p = find(a[1]); Core.SavePersonal(p, a[2], p.Version, packs); Console.WriteLine("renomeado " + a[1] + " -> " + a[2]); break; }
                        case "props": Console.WriteLine("gamedir={0} | versao={1}", TLauncherProps.Get("minecraft.gamedir"), TLauncherProps.Get("login.version.game")); break;
                    }
                }
                catch (Exception e) { Console.WriteLine("ERRO: " + e.Message); rc = 1; }
            }
            return rc;
        }
    }
}
