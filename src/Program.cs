// Arranged Mods - ponto de entrada
// Modo teste sem janela: AM_ROOT=<pasta que faz papel de %APPDATA%>  AM_CATALOG=<arquivo ou link>
//   AM_CMD="list;install|cobbleverse;switch|<nome>;new|<nome>|<versao>;rename|<nome>|<novo>;props;nome|<nome>;skin|<arquivo>;usar|<numero>;tela|<pagina>|<png>"
using System;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace ArrangedMods
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            string cmd = Environment.GetEnvironmentVariable("AM_CMD");
            if (!string.IsNullOrEmpty(cmd)) return Cli(cmd);

            bool installed = Setup.RunningInstalled, restarted = args.Contains(Setup.RestartArg);
            Version old = installed ? null : Setup.InstalledVersion();
            if (old != null && Pad(old) >= Pad(new Version(Core.AppVersion)))
            {
                // abriram de novo o arquivo baixado: abre direto o que ja esta instalado
                try { Setup.Start(""); return 0; } catch { old = null; }
            }

            // uma copia so por vez (duas instalacoes juntas brigariam pelos mesmos arquivos)
            bool first;
            using (var mutex = new Mutex(true, "ArrangedMods-" + Paths.Norm(Paths.Root).GetHashCode(), out first))
            {
                // logo depois de instalar/atualizar, a janela anterior ainda pode estar fechando
                if (!first && restarted) try { first = mutex.WaitOne(15000); } catch (AbandonedMutexException) { first = true; }
                if (!first)
                {
                    MessageBox.Show("O Arranged Mods já está aberto. Procure a janela dele na barra de tarefas." + (installed ? "" : "\n\nPara instalar, feche essa janela e abra este arquivo de novo."), "Arranged Mods", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return 0;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += (s, e) => MessageBox.Show("Erro inesperado: " + e.Exception.Message, "Arranged Mods", MessageBoxButtons.OK, MessageBoxIcon.Error);
                AppDomain.CurrentDomain.UnhandledException += (s, e) =>
                {
                    try { MessageBox.Show("Erro inesperado: " + ((Exception)e.ExceptionObject).Message, "Arranged Mods", MessageBoxButtons.OK, MessageBoxIcon.Error); } catch { }
                };
                if (installed && args.Contains(Setup.UninstallArg)) return AskUninstall();
                if (installed) Setup.Housekeeping();
                else
                {
                    var setup = new SetupForm(old);
                    Application.Run(setup);
                    if (!setup.RunHere) return 0;
                }
                OpenMain(null);
                GC.KeepAlive(mutex);
            }
            return 0;
        }

        // o Windows guarda a versao com 3 ou 4 numeros; iguala para comparar
        static Version Pad(Version v) { return new Version(v.Major, v.Minor, Math.Max(v.Build, 0), Math.Max(v.Revision, 0)); }

        static void OpenMain(Action<MainUI> ready)
        {
            var app = new System.Windows.Application();
            app.DispatcherUnhandledException += (s, e) =>
            {
                e.Handled = true;
                MessageBox.Show("Erro inesperado: " + e.Exception.Message, "Arranged Mods", MessageBoxButtons.OK, MessageBoxIcon.Error);
            };
            var ui = new MainUI();
            if (ready != null) ready(ui);
            app.Run(ui.W);
        }

        // so para teste: "tela|jogar ou personagem|arquivo.png|largura|altura"
        static void Shot(string[] a)
        {
            OpenMain(ui =>
            {
                if (a.Length > 4) { ui.W.Width = int.Parse(a[3]); ui.W.Height = int.Parse(a[4]); }
                ui.ShowPage(a[1] == "personagem");
                var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
                t.Tick += (s, e) => { t.Stop(); ui.Shot(a[2]); ui.W.Close(); };
                t.Start();
            });
        }

        static int AskUninstall()
        {
            if (MessageBox.Show("Remover o Arranged Mods deste computador?\n\nSeus modpacks e mundos não são apagados.", "Arranged Mods", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return 1;
            Setup.Uninstall();
            MessageBox.Show("O Arranged Mods foi removido.", "Arranged Mods", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return 0;
        }

        static int Cli(string cmds)
        {
            int rc = 0;
            string warn; bool mustUpdate;
            Perfil.Load();
            var catalog = Core.LoadCatalog(out warn, out mustUpdate);
            Perfil.SetServer(catalog);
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
                        case "nome": Console.WriteLine(Perfil.SetName(a[1]) ? "nome no TLauncher" : "nome pendente"); break;
                        case "skin": { var k = Perfil.Add(a[1]); Console.WriteLine("skin " + k.Name + (k.Slim ? " (fino)" : " (largo)") + " em " + Perfil.Apply(packs) + " modpacks"); break; }
                        case "enviar": Console.WriteLine("envio: " + Perfil.Send()); break;
                        case "usar": Perfil.Use(a[1] == "" ? null : Perfil.Skins[int.Parse(a[1])]); Console.WriteLine("aplicada em " + Perfil.Apply(packs)); break;
                        case "tela": Shot(a); break;
                        case "props": Console.WriteLine("gamedir={0} | versao={1}", TLauncherProps.Get("minecraft.gamedir"), TLauncherProps.Get("login.version.game")); break;
                    }
                }
                catch (Exception e) { Console.WriteLine("ERRO: " + e.Message); rc = 1; }
            }
            return rc;
        }
    }
}
