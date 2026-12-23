// Arranged Mods - instalacao no computador (pasta do programa, atalhos, desinstalar) e atualizacao do proprio programa.
// O mesmo .exe faz tudo: fora da pasta de instalacao ele e o instalador; dentro dela e o programa.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Arranged Mods")]
[assembly: AssemblyProduct("Arranged Mods")]
[assembly: AssemblyDescription("Arranged Mods")]
[assembly: AssemblyVersion(ArrangedMods.Core.AppVersion)]
[assembly: AssemblyFileVersion(ArrangedMods.Core.AppVersion)]

namespace ArrangedMods
{
    public static class Setup
    {
        public const string RestartArg = "--reiniciado";
        public const string UninstallArg = "--desinstalar";
        const string ReleaseUrl = "https://github.com/SH-Kepler/arranged-mods/releases/download/";

        // no modo teste nada encosta no Windows de verdade: tudo fica dentro do AM_ROOT
        static string Special(Environment.SpecialFolder f, string test) { return Paths.Test ? Path.Combine(Paths.Root, test) : Environment.GetFolderPath(f); }
        public static string Dir { get { return Path.Combine(Special(Environment.SpecialFolder.LocalApplicationData, "_local"), "Programs", "Arranged Mods"); } }
        public static string Exe { get { return Path.Combine(Dir, "ArrangedMods.exe"); } }
        static string OldExe { get { return Path.Combine(Dir, "ArrangedMods.old.exe"); } }
        static string NewExe { get { return Path.Combine(Dir, "ArrangedMods.new.exe"); } }
        static string StartLnk { get { return Path.Combine(Special(Environment.SpecialFolder.Programs, "_iniciar"), "Arranged Mods.lnk"); } }
        static string DesktopLnk { get { return Path.Combine(Special(Environment.SpecialFolder.DesktopDirectory, "_desktop"), "Arranged Mods.lnk"); } }
        static string RegKey { get { return @"Software\Microsoft\Windows\CurrentVersion\Uninstall\ArrangedMods" + (Paths.Test ? "-teste" : ""); } }

        public static bool RunningInstalled { get { return Paths.Norm(Application.ExecutablePath) == Paths.Norm(Exe); } }

        // versao que esta instalada (null = nao instalado ou arquivo estragado)
        public static Version InstalledVersion()
        {
            try
            {
                Version v;
                return File.Exists(Exe) && Version.TryParse(FileVersionInfo.GetVersionInfo(Exe).FileVersion, out v) ? v : null;
            }
            catch { return null; }
        }

        public static void Start(string args)
        {
            Process.Start(new ProcessStartInfo(Exe, args) { UseShellExecute = false, WorkingDirectory = Dir });
        }

        public static void Install(bool desktop)
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllBytes(NewExe, File.ReadAllBytes(Application.ExecutablePath));
            Swap();
            Shortcut(StartLnk);
            if (desktop) Shortcut(DesktopLnk);
            Register();
        }

        // o Windows nao deixa apagar um .exe aberto, mas deixa renomear: o velho sai da frente e e apagado na proxima abertura
        static void Swap()
        {
            bool had = File.Exists(Exe);
            if (File.Exists(OldExe)) File.Delete(OldExe);
            if (had) File.Move(Exe, OldExe);
            try { File.Move(NewExe, Exe); }
            catch { if (had) File.Move(OldExe, Exe); throw; }
            try { File.Delete(OldExe); } catch { }
        }

        // toda vez que o programa instalado abre: limpa restos e corrige o que faltar
        public static void Housekeeping()
        {
            foreach (var f in new[] { OldExe, NewExe, NewExe + ".part" }) try { File.Delete(f); } catch { }
            try { if (!File.Exists(StartLnk)) Shortcut(StartLnk); } catch { }
            try { Register(); } catch { }
        }

        static void Register()
        {
            using (var key = Registry.CurrentUser.CreateSubKey(RegKey))
            {
                key.SetValue("DisplayName", "Arranged Mods");
                key.SetValue("DisplayVersion", Core.AppVersion);
                key.SetValue("Publisher", "Arranged Mods");
                key.SetValue("DisplayIcon", Exe);
                key.SetValue("InstallLocation", Dir);
                key.SetValue("UninstallString", "\"" + Exe + "\" " + UninstallArg);
                key.SetValue("URLInfoAbout", "https://sh-kepler.github.io/arranged-mods/");
                key.SetValue("EstimatedSize", (int)(new FileInfo(Exe).Length / 1024), RegistryValueKind.DWord);
                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
        }

        // tira so o programa; modpacks e mundos ficam
        public static void Uninstall()
        {
            foreach (var f in new[] { StartLnk, DesktopLnk, OldExe, NewExe }) try { File.Delete(f); } catch { }
            Registry.CurrentUser.DeleteSubKeyTree(RegKey, false);
            // o .exe esta aberto agora: um comando espera ele fechar e apaga (rmdir sem /s: so sai se a pasta ficou vazia)
            Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 4 127.0.0.1 >nul & del /f /q \"" + Exe + "\" & rmdir \"" + Dir + "\"")
            { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetTempPath() });
        }

        // ---------- atualizacao por dentro do programa ----------
        public static bool CanUpdate(Dictionary<string, object> catalog)
        {
            var app = Json.ObjAt(catalog, "app");
            string url = Json.Str(app, "exe"), sha = Json.Str(app, "sha512");
            return RunningInstalled && url != null && url.StartsWith(ReleaseUrl) && !url.Contains("..") && sha != null && sha.Length == 128;
        }

        public static void Update(Dictionary<string, object> catalog, Action<long, long> prog)
        {
            var app = Json.ObjAt(catalog, "app");
            Net.Download(Json.Str(app, "exe"), NewExe, "SHA512", Json.Str(app, "sha512"), prog);
            Swap();
        }

        // ---------- atalho (.lnk) ----------
        static void Shortcut(string lnk)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(lnk));
            var o = (IShellLinkW)new ShellLink();
            o.SetPath(Exe);
            o.SetWorkingDirectory(Dir);
            o.SetIconLocation(Exe, 0);
            o.SetDescription("Instala e troca os modpacks do grupo");
            ((IPersistFile)o).Save(lnk, true);
            Marshal.FinalReleaseComObject(o);
        }

        [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
        class ShellLink { }

        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
        interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder f, int n, IntPtr fd, uint flags);
            void GetIDList(out IntPtr p);
            void SetIDList(IntPtr p);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string s);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string s);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string s);
            void GetHotkey(out short k);
            void SetHotkey(short k);
            void GetShowCmd(out int c);
            void SetShowCmd(int c);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n, out int i);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string s, int i);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string s, uint r);
            void Resolve(IntPtr h, uint flags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string s);
        }
    }

    // janela do instalador
    public class SetupForm : Form
    {
        public bool RunHere;      // nao deu para instalar e a pessoa quis abrir assim mesmo
        bool done;

        public SetupForm(Version old)
        {
            float k; using (var g = CreateGraphics()) k = g.DpiX / 96f;
            Func<int, int> S = v => (int)Math.Round(v * k);
            Text = "Instalar o Arranged Mods";
            Font = new Font("Segoe UI", 10f);
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(S(500), S(340));
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(23, 28, 36);
            ForeColor = Color.FromArgb(238, 242, 247);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            var top = new Panel { Dock = DockStyle.Top, Height = S(64), BackColor = Color.FromArgb(15, 19, 25) };
            top.Controls.Add(new Label { Text = "Arranged Mods " + Core.AppVersion, Font = new Font("Segoe UI Semibold", 15f), ForeColor = Color.White, AutoSize = true, Location = new Point(S(16), S(16)) });
            var text = new Label { Bounds = new Rectangle(S(20), S(80), S(460), S(150)) };
            text.Text = (old != null
                ? "Você tem a versão " + old.ToString(3) + " instalada. Clique em Atualizar para passar para a " + Core.AppVersion + ".\n\nSeus modpacks e mundos continuam como estão."
                : "O programa vai ser instalado no seu computador. Depois é só abrir pelo ícone, sem precisar mais deste arquivo.")
                + "\n\nPasta: " + Setup.Dir;
            var desk = new CheckBox { Text = "Criar atalho na área de trabalho", Checked = old == null, Bounds = new Rectangle(S(22), S(236), S(400), S(28)) };
            var ok = new Button { Text = old != null ? "Atualizar" : "Instalar", FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(44, 138, 75), ForeColor = Color.White, Font = new Font("Segoe UI", 11f, FontStyle.Bold), Bounds = new Rectangle(S(300), S(282), S(180), S(42)) };
            ok.FlatAppearance.BorderSize = 0;
            var cancel = new Button { Text = "Cancelar", FlatStyle = FlatStyle.Flat, Bounds = new Rectangle(S(180), S(282), S(110), S(42)), DialogResult = DialogResult.Cancel };
            cancel.FlatAppearance.BorderColor = Color.FromArgb(70, 84, 103);
            Controls.AddRange(new Control[] { top, text, desk, ok, cancel });
            AcceptButton = ok; CancelButton = cancel;
            ActiveControl = ok;

            ok.Click += (s, e) =>
            {
                if (done)
                {
                    try { Setup.Start(Setup.RestartArg); } catch (Exception ex) { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
                    Close();
                    return;
                }
                try { Setup.Install(desk.Checked); }
                catch (Exception ex)
                {
                    RunHere = MessageBox.Show(this, "Não consegui instalar: " + ex.Message + "\n\nQuer abrir o programa mesmo assim, sem instalar?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;
                    if (RunHere) Close();
                    return;
                }
                done = true;
                text.Text = "Pronto, está instalado!\n\nPara abrir, use o ícone do Arranged Mods" + (desk.Checked ? " na área de trabalho ou" : "") + " no menu Iniciar.\n\nO arquivo que você baixou não é mais necessário e pode ser apagado.";
                desk.Visible = false;
                ok.Text = "Abrir agora";
                cancel.Text = "Fechar";
            };
        }
    }
}
