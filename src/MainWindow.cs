// Arranged Mods - janela principal (o desenho esta em janela.xaml)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;

namespace ArrangedMods
{
    public class MainUI
    {
        public const string SkinSite = "https://www.minecraftskins.com/";
        public readonly Window W;

        Dictionary<string, object> catalog;
        List<PackInfo> packs = new List<PackInfo>();
        string selDir;
        bool busy, loading, mustUpdate, playing;

        readonly Button nJogar, nPerso, nTL, chip, bUpdate, bMain, bMore, bReload, bName, bAdd, bSite, bLog;
        readonly TextBlock lUpdate, chipName, chipSkin, hName, hTag, hDesc, hStatus, hVer, iMain, tMain, lName, lCount, lEmpty, lStatus, viewHint, lSent;
        readonly TextBox tName, log;
        readonly Image chipFace;
        readonly Border hero, viewDrag;
        readonly UniformGrid cards;
        readonly WrapPanel skins;
        readonly ScrollViewer pJogar, pPerso;
        readonly ProgressBar bar;
        readonly Viewport3D view;
        readonly Rectangle dropLine;
        readonly AxisAngleRotation3D turn = new AxisAngleRotation3D(new Vector3D(0, 1, 0), -28);
        readonly ModelVisual3D body = new ModelVisual3D();

        static readonly Brush Muted = Hex("#A9B5C3"), Good = Hex("#7FD69A"), Warn = Hex("#FFC861"), Bad = Hex("#FF9D9D"), Line = Hex("#2E3947");
        static Brush Hex(string c) { var b = (Brush)new BrushConverter().ConvertFromString(c); b.Freeze(); return b; }
        T Get<T>(string n) where T : class { return (T)W.FindName(n); }

        public MainUI()
        {
            using (var s = Res("janela.xaml")) W = (Window)XamlReader.Load(s);
            W.Title = "Arranged Mods " + Core.AppVersion;
            nJogar = Get<Button>("nJogar"); nPerso = Get<Button>("nPerso"); nTL = Get<Button>("nTL"); chip = Get<Button>("chip"); bUpdate = Get<Button>("bUpdate");
            bMain = Get<Button>("bMain"); bMore = Get<Button>("bMore"); bReload = Get<Button>("bReload"); bName = Get<Button>("bName"); bAdd = Get<Button>("bAdd"); bSite = Get<Button>("bSite"); bLog = Get<Button>("bLog");
            lUpdate = Get<TextBlock>("lUpdate"); chipName = Get<TextBlock>("chipName"); chipSkin = Get<TextBlock>("chipSkin"); hName = Get<TextBlock>("hName"); hTag = Get<TextBlock>("hTag"); hDesc = Get<TextBlock>("hDesc");
            hStatus = Get<TextBlock>("hStatus"); hVer = Get<TextBlock>("hVer"); iMain = Get<TextBlock>("iMain"); tMain = Get<TextBlock>("tMain"); lName = Get<TextBlock>("lName"); lCount = Get<TextBlock>("lCount");
            lEmpty = Get<TextBlock>("lEmpty"); lStatus = Get<TextBlock>("lStatus"); viewHint = Get<TextBlock>("viewHint"); lSent = Get<TextBlock>("lSent");
            tName = Get<TextBox>("tName"); log = Get<TextBox>("log"); chipFace = Get<Image>("chipFace"); hero = Get<Border>("hero"); viewDrag = Get<Border>("viewDrag");
            cards = Get<UniformGrid>("cards"); skins = Get<WrapPanel>("skins"); pJogar = Get<ScrollViewer>("pJogar"); pPerso = Get<ScrollViewer>("pPerso");
            bar = Get<ProgressBar>("bar"); view = Get<Viewport3D>("view"); dropLine = Get<Rectangle>("dropLine");

            Get<Image>("logo").Source = ResImage("logo.png");
            try
            {
                using (var ic = System.Drawing.Icon.ExtractAssociatedIcon(System.Windows.Forms.Application.ExecutablePath))
                    W.Icon = Imaging.CreateBitmapSourceFromHIcon(ic.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            }
            catch { }
            // tela pequena (notebook): nao abre maior que o espaco livre
            W.Width = Math.Min(W.Width, SystemParameters.WorkArea.Width); W.Height = Math.Min(W.Height, SystemParameters.WorkArea.Height);
            W.SourceInitialized += (s, e) => DarkTitle(W);
            Setup3D();

            nJogar.Click += (s, e) => ShowPage(false);
            nPerso.Click += (s, e) => ShowPage(true);
            chip.Click += (s, e) => ShowPage(true);
            nTL.Click += (s, e) => OpenTL();
            bUpdate.Click += (s, e) => UpdateApp();
            bMain.Click += (s, e) => MainAction();
            bMore.Click += (s, e) => MoreMenu();
            bReload.Click += (s, e) => Reload();
            bLog.Click += (s, e) => { bool show = log.Visibility != Visibility.Visible; log.Visibility = show ? Visibility.Visible : Visibility.Collapsed; bLog.Content = show ? "Esconder detalhes" : "Ver detalhes"; };
            pJogar.SizeChanged += (s, e) => cards.Columns = Math.Max(2, Math.Min(5, (int)(pJogar.ActualWidth / 240)));

            bName.Click += (s, e) => SaveName();
            tName.KeyDown += (s, e) => { if (e.Key == Key.Enter) SaveName(); };
            bAdd.Click += (s, e) => PickSkin();
            bSite.Click += (s, e) => OpenSkinSite();
            W.PreviewDragOver += (s, e) =>
            {
                bool ok = e.Data.GetDataPresent(DataFormats.FileDrop);
                e.Effects = ok ? DragDropEffects.Copy : DragDropEffects.None;
                e.Handled = true;
                if (ok) { if (pPerso.Visibility != Visibility.Visible) ShowPage(true); dropLine.Stroke = Good; }
            };
            W.PreviewDragLeave += (s, e) => dropLine.Stroke = Hex("#5B6B80");
            W.PreviewDrop += (s, e) =>
            {
                e.Handled = true;
                dropLine.Stroke = Hex("#5B6B80");
                var files = e.Data.GetData(DataFormats.FileDrop) as string[];
                // responde ja ao Windows Explorer; a janela de aviso prenderia ele
                if (files != null) W.Dispatcher.BeginInvoke(new Action(() => AddSkins(files)));
            };

            W.Loaded += (s, e) => Reload();
            W.Closing += (s, e) =>
            {
                if (busy && !Ask("A instalação ainda está rodando", "Se fechar agora, é só abrir de novo depois que ela continua de onde parou.", "Fechar mesmo assim", "Continuar instalando")) e.Cancel = true;
            };
            Perfil.Load();
            ShowPage(false);
            ShowProfile();
            ShowSelected();
        }

        // ---------- apoio ----------
        static Stream Res(string n) { return Assembly.GetExecutingAssembly().GetManifestResourceStream(n); }
        static readonly Dictionary<string, BitmapSource> images = new Dictionary<string, BitmapSource>();
        static BitmapSource ResImage(string n)
        {
            BitmapSource b;
            if (images.TryGetValue(n, out b)) return b;
            using (var s = Res(n)) { if (s != null) { b = new PngBitmapDecoder(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0]; b.Freeze(); } }
            images[n] = b;
            return b;
        }
        static Brush Art(PackInfo p)
        {
            var img = (p.Id != null ? ResImage("art." + p.Id + ".png") : null) ?? ResImage("art.padrao.png");
            var b = new ImageBrush(img) { Stretch = Stretch.UniformToFill, AlignmentX = AlignmentX.Right, AlignmentY = AlignmentY.Bottom };
            RenderOptions.SetBitmapScalingMode(b, BitmapScalingMode.NearestNeighbor);
            return b;
        }
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);
        static void DarkTitle(Window w)
        {
            try { int on = 1; var h = new WindowInteropHelper(w).Handle; if (DwmSetWindowAttribute(h, 20, ref on, 4) != 0) DwmSetWindowAttribute(h, 19, ref on, 4); } catch { }
        }
        // chamadas vindas de outras threads
        void UI(Action a) { try { W.Dispatcher.BeginInvoke(a); } catch { } }
        void Background(Action work, Action<Exception> done)
        {
            var t = new Thread(() =>
            {
                Exception err = null;
                try { work(); } catch (Exception ex) { err = ex; }
                UI(() => done(err));
            });
            t.IsBackground = true;
            t.Start();
        }
        void Log(string t)
        {
            if (!W.Dispatcher.CheckAccess()) { UI(() => Log(t)); return; }
            log.AppendText(DateTime.Now.ToString("HH:mm:ss") + "  " + t + Environment.NewLine);
            log.ScrollToEnd();
            lStatus.Text = t;
        }
        static void Start(string what, string args) { Process.Start(new ProcessStartInfo(what, args) { UseShellExecute = true }); }

        // nome do catalogo "Homestead (vida no campo)" -> titulo + legenda
        static void Split(PackInfo p, out string title, out string tag)
        {
            var m = p.IsCatalog ? Regex.Match(p.Name, @"^(.+?) \((.+)\)$") : Match.Empty;
            title = m.Success ? m.Groups[1].Value : p.Name;
            tag = m.Success ? char.ToUpper(m.Groups[2].Value[0]) + m.Groups[2].Value.Substring(1) : p.IsCatalog || p.Offline ? "Modpack do grupo" : p.Main ? "Pasta normal do Minecraft" : "Modpack pessoal";
        }

        // ---------- janelinha de aviso ----------
        Window Card(string title, UIElement content, string yes, string no, Func<bool> accept)
        {
            var d = new Window { Title = title, WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, ResizeMode = ResizeMode.NoResize, SizeToContent = SizeToContent.WidthAndHeight, ShowInTaskbar = !W.IsVisible, FontFamily = W.FontFamily, FontSize = 14, Foreground = W.Foreground, Resources = W.Resources, UseLayoutRounding = true };
            if (W.IsVisible) { d.Owner = W; d.WindowStartupLocation = WindowStartupLocation.CenterOwner; } else d.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            var sp = new StackPanel { Width = 430, Margin = new Thickness(26, 22, 26, 22) };
            sp.Children.Add(new TextBlock { Text = title, FontSize = 19, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) });
            sp.Children.Add(content);
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 22, 0, 0) };
            if (no != null) { var bn = new Button { Content = no, IsCancel = true, Margin = new Thickness(0, 0, 10, 0) }; row.Children.Add(bn); }
            var by = new Button { Content = yes, IsDefault = true, IsCancel = no == null, Style = (Style)W.Resources["Principal"], MinWidth = 96 };
            by.Click += (s, e) => { if (accept == null || accept()) d.DialogResult = true; };
            row.Children.Add(by);
            sp.Children.Add(row);
            d.Content = new Border { Background = Hex("#1E2530"), BorderBrush = Hex("#46535F"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Child = sp };
            d.MouseLeftButtonDown += (s, e) => { try { d.DragMove(); } catch { } };
            return d;
        }
        bool Ask(string title, string msg, string yes, string no)
        {
            return Card(title, new TextBlock { Text = msg, TextWrapping = TextWrapping.Wrap, Foreground = Hex("#CFD8E2"), LineHeight = 21 }, yes, no, null).ShowDialog() == true;
        }
        void Tell(string title, string msg) { Ask(title, msg, "Entendi", null); }
        void Fail(Exception ex)
        {
            if (!(ex is UserMessageException)) Log(ex.ToString());
            Tell(ex is UserMessageException ? "Atenção" : "Algo deu errado", ex.Message);
        }

        // ---------- paginas ----------
        public void ShowPage(bool perso)
        {
            pJogar.Visibility = perso ? Visibility.Collapsed : Visibility.Visible;
            pPerso.Visibility = perso ? Visibility.Visible : Visibility.Collapsed;
            Mark(nJogar, !perso); Mark(nPerso, perso);
        }
        static void Mark(Button b, bool on) { b.Background = on ? Hex("#22392C") : Brushes.Transparent; b.Foreground = on ? Hex("#A6EBBD") : Hex("#EEF2F7"); AutomationProperties.SetItemStatus(b, on ? "aberto" : ""); }

        // ---------- lista de modpacks ----------
        void Reload()
        {
            if (busy || loading || playing) return;
            loading = true;
            lStatus.Text = "Carregando a lista de modpacks...";
            ShowSelected();
            string warn = null; bool must = false;
            Dictionary<string, object> c = null;
            var list = new List<PackInfo>();
            Background(() =>
            {
                try { c = Core.LoadCatalog(out warn, out must); } catch (Exception ex) { warn = ex.Message; }
                list = Core.GetPacks(c);
                Perfil.SetServer(c);
                try { Perfil.FlushName(); } catch { }
                Perfil.Apply(list);
            }, err =>
            {
                loading = false;
                catalog = c; packs = list; mustUpdate = must;
                if (warn != null) Log(warn);
                if (err != null) Log("Erro ao ler os modpacks: " + err.Message);
                Version latest;
                if (mustUpdate) ShowAppUpdate("Atualize o programa: clique aqui");
                else if (Version.TryParse(Json.Str(Json.ObjAt(catalog, "app"), "version") ?? "", out latest) && latest > new Version(Core.AppVersion))
                    ShowAppUpdate("Versão nova do programa (" + latest + "). Clique para atualizar");
                ShowProfile();
                Fill(false);
                if (warn != null) lStatus.Text = warn;
                SendSkin();
            });
        }

        void Fill(bool read)
        {
            if (read) try { packs = Core.GetPacks(catalog); } catch (Exception ex) { packs = new List<PackInfo>(); Log("Erro ao ler os modpacks: " + ex.Message); }
            string act = null;
            try { act = TLauncherProps.ActiveDir(); } catch { }
            var active = packs.FirstOrDefault(p => Paths.Norm(p.Dir) == act);
            if (Sel() == null) { var first = active ?? packs.FirstOrDefault(); selDir = first == null ? null : first.Dir; }
            cards.Children.Clear();
            foreach (var p in packs) cards.Children.Add(PackCard(p, p == active));
            cards.Children.Add(NewCard());
            if (!busy) lStatus.Text = !TLauncherProps.Exists ? "O TLauncher ainda não foi aberto neste computador. Abra ele uma vez antes de instalar." : active != null ? "Escolhido no TLauncher agora: " + active.Name : "O TLauncher está usando uma pasta que não é nenhum destes modpacks.";
            ShowSelected();
        }

        PackInfo Sel() { return packs.FirstOrDefault(p => p.Dir == selDir); }

        Button PackCard(PackInfo p, bool active)
        {
            string title, tag; Split(p, out title, out tag);
            var g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(86) }); g.RowDefinitions.Add(new RowDefinition());
            g.Children.Add(new Border { Background = Art(p), CornerRadius = new CornerRadius(5, 5, 0, 0) });
            if (active && p.Installed) g.Children.Add(new Border { Background = Hex("#1F6B3A"), CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(8), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Child = new TextBlock { Text = "Em uso", FontSize = 12, Foreground = Brushes.White } });
            var t = new StackPanel { Margin = new Thickness(12, 10, 12, 12) };
            t.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, FontSize = 15, TextTrimming = TextTrimming.CharacterEllipsis });
            t.Children.Add(new TextBlock { Text = p.Status, FontSize = 12.5, Foreground = StatusColor(p), Margin = new Thickness(0, 2, 0, 0) });
            Grid.SetRow(t, 1); g.Children.Add(t);
            var b = new Button { Style = (Style)W.Resources["Cartao"], Content = g, Margin = new Thickness(6), Tag = p, ToolTip = title.Length > 22 ? p.Name : null };
            AutomationProperties.SetName(b, title + ", " + p.Status);
            b.Click += (s, e) => { if (busy || loading || playing) return; selDir = p.Dir; ShowSelected(); pJogar.ScrollToTop(); };
            b.MouseDoubleClick += (s, e) => { if (bMain.IsEnabled && selDir == p.Dir) MainAction(); };
            return b;
        }
        Button NewCard()
        {
            var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 34, 12, 34) };
            t.Children.Add(new TextBlock { Style = (Style)W.Resources["Icone"], Text = "\uE710", FontSize = 22, HorizontalAlignment = HorizontalAlignment.Center, Foreground = Muted });
            t.Children.Add(new TextBlock { Text = "Criar modpack pessoal", Foreground = Muted, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 0) });
            var b = new Button { Style = (Style)W.Resources["Cartao"], Content = t, Margin = new Thickness(6), Background = Brushes.Transparent };
            AutomationProperties.SetName(b, "Criar modpack pessoal");
            b.Click += (s, e) => NewPack();
            return b;
        }
        static Brush StatusColor(PackInfo p) { return p.IsCatalog && (p.Incomplete || p.NeedsUpdate) ? Warn : p.IsCatalog && p.Installed ? Good : Muted; }

        void ShowSelected()
        {
            var p = Sel();
            bool idle = !busy && !loading && !playing;
            foreach (var c in cards.Children.OfType<Button>()) if (c.Tag != null) c.BorderBrush = ((PackInfo)c.Tag).Dir == selDir ? Hex("#5FC27E") : Line;
            bReload.IsEnabled = nTL.IsEnabled = idle;
            bMore.IsEnabled = idle && p != null;
            bMain.IsEnabled = idle && p != null;
            if (p == null) { hName.Text = loading ? "Carregando..." : "Nenhum modpack"; hTag.Text = hDesc.Text = hStatus.Text = hVer.Text = ""; hero.Background = new SolidColorBrush(Color.FromRgb(30, 37, 48)); return; }
            string title, tag; Split(p, out title, out tag);
            hero.Background = Art(p);
            hName.Text = title; hTag.Text = tag; hDesc.Text = Short(p.Description);
            hStatus.Text = p.Status; hStatus.Foreground = StatusColor(p);
            hVer.Text = string.IsNullOrEmpty(p.Version) ? "Versão: escolher no TLauncher" : "Versão: " + p.Version;
            bool get = p.IsCatalog && (!p.Installed || p.NeedsUpdate || p.Incomplete);
            tMain.Text = playing ? "Abrindo..." : busy ? "Instalando..." : p.Incomplete ? "Continuar instalação" : p.IsCatalog && !p.Installed ? "Instalar" : p.NeedsUpdate ? "Atualizar" : "Jogar";
            iMain.Text = get ? "\uE896" : "\uE768";
        }

        // a parte tecnica ("Versão do grupo: ...") fica no menu "Sobre este modpack"
        static string Short(string d) { int i = (d ?? "").IndexOf(" Versão do grupo:"); return i > 0 ? d.Substring(0, i) : d; }

        void MoreMenu()
        {
            var p = Sel(); if (p == null) return;
            var m = new ContextMenu { PlacementTarget = bMore, Placement = PlacementMode.Top, Resources = W.Resources };
            Action<string, Action> add = (t, a) => { var i = new MenuItem { Header = t }; i.Click += (s, e) => a(); m.Items.Add(i); };
            add("Sobre este modpack", () => Tell(p.Name, p.Description + "\n\nPasta: " + p.Dir));
            if (Directory.Exists(p.Dir)) add("Abrir a pasta do modpack", () => Start("explorer.exe", "\"" + p.Dir + "\""));
            if (p.IsCatalog && p.Installed && !p.Incomplete) add("Reparar arquivos", () =>
            {
                if (Ask("Reparar " + p.Name + "?", "O programa confere todos os arquivos e baixa de novo só o que estiver faltando ou estragado. Seus mundos não são apagados.", "Reparar", "Cancelar")) RunInstall(p);
            });
            if (!p.IsCatalog && !p.Offline) { add("Mudar a versão", ChangeVersion); add("Renomear", RenamePack); }
            m.IsOpen = true;
        }

        // ---------- jogar / instalar ----------
        void MainAction()
        {
            var p = Sel();
            if (p == null || busy || loading || playing) return;
            if (p.IsCatalog && (!p.Installed || p.NeedsUpdate || p.Incomplete)) { RunInstall(p); return; }
            playing = true; ShowSelected();
            lStatus.Text = "Preparando " + p.Name + "...";
            Background(() =>
            {
                Core.Switch(p);
                try { Perfil.FlushName(); } catch (Exception ex) { Log("O nome não entrou no TLauncher: " + ex.Message); }
                Perfil.Apply(packs);
                Core.OpenTLauncher();
            }, err =>
            {
                playing = false;
                ShowProfile(); Fill(true);
                if (err != null) { Fail(err); return; }
                lStatus.Text = "TLauncher aberto com " + p.Name + ". Agora é só clicar em ENTRAR.";
                if (string.IsNullOrEmpty(p.Version)) Tell("Falta escolher a versão", "O TLauncher está abrindo. Este modpack não tem versão definida: escolha a versão certa na lista do TLauncher antes de clicar em ENTRAR.\n\nPara não precisar fazer isso toda vez, use a engrenagem aqui no programa e clique em \"Mudar a versão\".");
                else W.WindowState = WindowState.Minimized;
            });
        }
        void OpenTL()
        {
            if (busy || playing) return;
            try { Perfil.FlushName(); Perfil.Apply(packs); } catch { }
            try { Core.OpenTLauncher(); ShowProfile(); } catch (Exception ex) { Fail(ex); }
        }

        void RunInstall(PackInfo p)
        {
            if (Core.GameOpen()) { Tell("Feche o TLauncher primeiro", "O TLauncher ou o Minecraft está aberto. Feche os dois (inclusive o ícone perto do relógio) e clique de novo."); return; }
            busy = true; ShowSelected();
            log.Clear();
            bar.Value = 0; bar.Visibility = Visibility.Visible;
            Background(() =>
            {
                Core.Install(p, Log, (n, total, name) => UI(() =>
                {
                    bar.Maximum = Math.Max(1, total); bar.Value = Math.Max(0, Math.Min(n, bar.Maximum));
                    lStatus.Text = string.Format("{2}: {0} de {1}", n, total, name);
                }));
                try { Perfil.FlushName(); Perfil.Apply(new[] { p }); } catch (Exception ex) { Log("A skin não entrou: " + ex.Message); }
            }, err =>
            {
                busy = false;
                bar.Visibility = Visibility.Collapsed;
                ShowProfile(); Fill(true);
                if (err == null)
                {
                    if (Ask("Tudo pronto!", p.Name + " está instalado.\n\nNo TLauncher a versão \"" + p.Version + "\" já vem escolhida: é só clicar em ENTRAR. A primeira vez demora mais, é normal.", "Jogar agora", "Depois")) MainAction();
                }
                else if (err is PrereqException) ShowPrereq(p, err.Message);
                else
                {
                    Log("ERRO: " + err.Message);
                    if (!(err is UserMessageException)) Log(err.ToString());
                    Tell("A instalação parou", err.Message + "\n\nO que já foi baixado não se perde: é só clicar de novo.\nSe continuar dando erro, clique em \"Ver detalhes\", tire um print e mande para quem te passou o programa.");
                }
            });
        }

        void ShowPrereq(PackInfo p, string msg)
        {
            string bv = Json.Str(p.Catalog, "baseVersion");
            if (Ask("Falta um passo (só na primeira vez)", msg + "\n\nCada modpack precisa de uma versão do Minecraft instalada pelo TLauncher. Para este é a " + bv + ".\n\n" +
                "1. Abra o TLauncher\n" +
                "2. Confira se a versão escolhida, embaixo, é a " + bv + " (já deixei escolhida)\n" +
                "3. Clique em ENTRAR e espere o Minecraft abrir até o menu. Ele abre sem mods, é normal\n" +
                "4. Feche o Minecraft e o TLauncher\n" +
                "5. Volte aqui e clique em Instalar de novo", "Abrir TLauncher", "Depois")) OpenTL();
        }

        // ---------- atualizacao do programa ----------
        void ShowAppUpdate(string t) { lUpdate.Text = t; bUpdate.Visibility = Visibility.Visible; }
        // instalado: baixa, troca e reabre sozinho. Sem instalar: manda para o site
        void UpdateApp()
        {
            if (busy || loading || playing) return;
            if (!Setup.CanUpdate(catalog))
            {
                string url = Json.Str(Json.ObjAt(catalog, "app"), "download");
                if (string.IsNullOrEmpty(url) || !url.StartsWith("https://")) url = "https://sh-kepler.github.io/arranged-mods/";
                Start(url, "");
                return;
            }
            busy = true;
            lUpdate.Text = "Atualizando o programa...";
            ShowSelected();
            Log("Baixando a versão nova do programa...");
            Background(() => Setup.Update(catalog, null), err =>
            {
                busy = false;
                if (err == null) try { Setup.Start(Setup.RestartArg); W.Close(); return; } catch (Exception ex) { err = ex; }
                ShowAppUpdate("Não deu para atualizar. Clique para tentar de novo");
                ShowSelected();
                Log("Não deu para atualizar o programa: " + err.Message);
            });
        }

        // ---------- modpacks pessoais ----------
        void PackForm(string title, string yes, string name, string version, bool askName, bool askVer, Action<string, string> save)
        {
            var sp = new StackPanel();
            TextBox tb = null; ListBox lb = null;
            if (askName)
            {
                sp.Children.Add(new TextBlock { Text = "Nome do modpack", Foreground = Muted, Margin = new Thickness(0, 0, 0, 6) });
                tb = new TextBox { Text = name, MaxLength = 60 }; AutomationProperties.SetName(tb, "Nome do modpack");
                sp.Children.Add(tb);
            }
            if (askVer)
            {
                sp.Children.Add(new TextBlock { Text = "Versão que abre no TLauncher", Foreground = Muted, Margin = new Thickness(0, askName ? 14 : 0, 0, 6) });
                lb = new ListBox { MaxHeight = 190, Background = Hex("#0F1319"), Foreground = W.Foreground, BorderBrush = Hex("#465467"), Padding = new Thickness(4) };
                var st = new Style(typeof(ListBoxItem)); st.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(8, 5, 8, 5)));
                st.Resources[SystemColors.HighlightBrushKey] = Hex("#24402F");
                var tpl = new ControlTemplate(typeof(ListBoxItem)); var bd = new FrameworkElementFactory(typeof(Border), "b");
                bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(6)); bd.SetValue(Border.BackgroundProperty, Brushes.Transparent); bd.SetValue(Border.PaddingProperty, new Thickness(8, 5, 8, 5));
                bd.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter))); tpl.VisualTree = bd;
                var tr = new Trigger { Property = ListBoxItem.IsSelectedProperty, Value = true }; tr.Setters.Add(new Setter(Border.BackgroundProperty, Hex("#24402F"), "b")); tpl.Triggers.Add(tr);
                st.Setters.Add(new Setter(Control.TemplateProperty, tpl));
                lb.ItemContainerStyle = st;
                lb.Items.Add("(escolher depois no TLauncher)");
                foreach (var v in Core.GetVersions()) lb.Items.Add(v);
                lb.SelectedIndex = Math.Max(0, lb.Items.IndexOf(version ?? ""));
                AutomationProperties.SetName(lb, "Versão");
                sp.Children.Add(lb);
            }
            var err = new TextBlock { Foreground = Bad, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0) };
            sp.Children.Add(err);
            var d = Card(title, sp, yes, "Cancelar", () =>
            {
                try { save(tb == null ? name : tb.Text, lb == null ? version : lb.SelectedIndex <= 0 ? "" : (string)lb.SelectedItem); return true; }
                catch (Exception ex) { err.Text = ex.Message; return false; }
            });
            if (tb != null) d.Loaded += (s, e) => { tb.Focus(); tb.SelectAll(); };
            d.ShowDialog();
        }

        void NewPack()
        {
            if (busy || loading || playing) return;
            string dir = null;
            PackForm("Novo modpack pessoal", "Criar", "", "", true, true, (n, v) => dir = Core.NewPersonalPack(n, v, packs));
            if (dir == null) return;
            selDir = dir;
            Fill(true);
            Tell("Modpack criado", "Coloque os mods dele na pasta que vai abrir agora. Depois é só clicar em Jogar.");
            Start("explorer.exe", "\"" + System.IO.Path.Combine(dir, "mods") + "\"");
        }
        void ChangeVersion()
        {
            var p = Sel(); if (p == null || p.IsCatalog || p.Offline) return;
            bool open = false;
            PackForm("Versão de " + p.Name, "Salvar", p.Name, p.Version, false, true, (n, v) =>
            {
                Core.SavePersonal(p, p.Name, v, packs);
                if (Paths.Norm(p.Dir) != TLauncherProps.ActiveDir() || v == "") return;
                if (Core.Busy()) open = true;
                else TLauncherProps.Set(new Dictionary<string, string> { { "login.version.game", v } });
            });
            Fill(true);
            if (open) Tell("Versão guardada", "O TLauncher está aberto. Feche ele e clique em Jogar para a versão nova valer.");
        }
        void RenamePack()
        {
            var p = Sel(); if (p == null || p.IsCatalog || p.Offline) return;
            PackForm("Renomear " + p.Name, "Salvar", p.Name, p.Version, true, false, (n, v) => Core.SavePersonal(p, n, v, packs));
            Fill(true);
        }

        // ---------- personagem ----------
        void Setup3D()
        {
            view.Camera = new PerspectiveCamera(new Point3D(0, 23, 58), new Vector3D(0, -7, -58), new Vector3D(0, 1, 0), 32);
            var lights = new Model3DGroup();
            lights.Children.Add(new AmbientLight(Color.FromRgb(150, 150, 150)));
            lights.Children.Add(new DirectionalLight(Color.FromRgb(120, 120, 120), new Vector3D(-0.4, -0.7, -1)));
            view.Children.Add(new ModelVisual3D { Content = lights });
            body.Transform = new RotateTransform3D(turn);
            view.Children.Add(body);
            double x0 = 0, a0 = 0;
            viewDrag.MouseLeftButtonDown += (s, e) => { x0 = e.GetPosition(viewDrag).X; a0 = turn.Angle; viewDrag.CaptureMouse(); };
            viewDrag.MouseMove += (s, e) => { if (viewDrag.IsMouseCaptured) turn.Angle = a0 + (e.GetPosition(viewDrag).X - x0) * 0.9; };
            viewDrag.MouseLeftButtonUp += (s, e) => viewDrag.ReleaseMouseCapture();
        }

        static uint[] Pixels(Skin s) { try { return s == null ? null : SkinArt.Load(s.File); } catch { return null; } }

        void ShowProfile()
        {
            Conta kind;
            string tl = null;
            try { tl = Perfil.TLauncherName(out kind); } catch { kind = Conta.Nenhuma; }
            string name = kind == Conta.Outra ? tl : Perfil.PendingName ?? tl;
            if (!tName.IsKeyboardFocused) tName.Text = name ?? "";
            tName.IsEnabled = bName.IsEnabled = kind != Conta.Outra;
            lName.Foreground = Muted;
            if (kind == Conta.Outra) lName.Text = "Você usa uma conta com login no TLauncher, então o nome vem dela.";
            else if (Perfil.PendingName != null && kind == Conta.Nenhuma) { lName.Foreground = Warn; lName.Text = "Guardado. Falta só uma vez: abra o TLauncher e digite esse mesmo nome lá."; }
            else if (Perfil.PendingName != null) { lName.Foreground = Warn; lName.Text = "Guardado. Feche o TLauncher e clique em Jogar para o nome novo valer."; }
            else if (name == null) lName.Text = "Escolha como os amigos vão te ver no jogo.";
            else lName.Text = "É o mesmo nome que aparece no TLauncher.";

            var act = Perfil.Active;
            var px = Pixels(act) ?? SkinArt.Blank();
            chipFace.Source = SkinArt.Face(px);
            chipName.Text = name ?? "Escolha seu nome";
            chipSkin.Text = act != null ? act.Name : "Sem skin";
            body.Content = SkinArt.Model(px, act != null && act.Slim);
            viewHint.Text = act != null ? act.Name + " (arraste para girar)" : "Sem skin ainda";
            lCount.Text = Perfil.Skins.Count + " de " + Perfil.MaxSkins;
            lEmpty.Visibility = Perfil.Skins.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            skins.Children.Clear();
            foreach (var s in Perfil.Skins) skins.Children.Add(SkinCard(s, s == act));
        }

        UIElement SkinCard(Skin s, bool active)
        {
            var sp = new StackPanel { Width = 104, Margin = new Thickness(6, 12, 6, 10) };
            var img = new Image { Width = 56, Height = 112, Source = SkinArt.Front(Pixels(s) ?? SkinArt.Blank(), s.Slim) };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
            sp.Children.Add(img);
            sp.Children.Add(new TextBlock { Text = s.Name, FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 10, 0, 0) });
            sp.Children.Add(new TextBlock { Text = active ? "Em uso" : "Usar", FontSize = 12, Foreground = active ? Good : Muted, TextAlignment = TextAlignment.Center });
            var b = new Button { Style = (Style)W.Resources["Cartao"], Content = sp, Margin = new Thickness(5), BorderBrush = active ? Hex("#5FC27E") : Line, ToolTip = s.Name };
            AutomationProperties.SetName(b, "Skin " + s.Name + (active ? ", em uso" : ""));
            b.Click += (o, e) => ChangeSkin(() => Perfil.Use(s));
            var more = new Button { Style = (Style)W.Resources["Menu"], Padding = new Thickness(8, 5, 8, 5), Margin = new Thickness(0, 9, 9, 0), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Content = new TextBlock { Style = (Style)W.Resources["Icone"], FontSize = 14, Text = "\uE712" }, ToolTip = "Opções da skin" };
            AutomationProperties.SetName(more, "Opções da skin " + s.Name);
            more.Click += (o, e) =>
            {
                var m = new ContextMenu { PlacementTarget = more, Placement = PlacementMode.Bottom, Resources = W.Resources };
                Action<string, Action> add = (t, a) => { var i = new MenuItem { Header = t }; i.Click += (x, y) => a(); m.Items.Add(i); };
                add(s.Slim ? "Usar braço largo" : "Usar braço fino", () => ChangeSkin(() => Perfil.SetSlim(s, !s.Slim)));
                if (active) add("Parar de usar", () => ChangeSkin(() => Perfil.Use(null)));
                add("Apagar", () => { if (Ask("Apagar a skin " + s.Name + "?", "Ela sai do programa. Para usar de novo, só colocando o arquivo outra vez.", "Apagar", "Cancelar")) ChangeSkin(() => Perfil.Remove(s)); });
                m.IsOpen = true;
            };
            var g = new Grid(); g.Children.Add(b); g.Children.Add(more);
            return g;
        }

        void ChangeSkin(Action a)
        {
            if (busy || loading || playing) { lStatus.Text = "Espere terminar para mexer na skin."; return; }
            try { a(); } catch (Exception ex) { Fail(ex); return; }
            int n = Perfil.Apply(packs);
            ShowProfile();
            var s = Perfil.Active;
            if (s == null) lStatus.Text = "Você está sem skin.";
            else if (Perfil.CurrentName == null) lStatus.Text = "Skin guardada. Falta escolher seu nome para ela aparecer no jogo.";
            else lStatus.Text = n == 0 ? "Skin guardada. Ela entra sozinha quando você instalar um modpack." : "Skin \"" + s.Name + "\" pronta em " + n + (n == 1 ? " modpack." : " modpacks.") + " Se o jogo estiver aberto, abra de novo para ver.";
            SendSkin();
        }

        // manda a skin para os amigos verem, sem travar a janela
        Envio sent = Envio.Nada; int sendId;
        void SendSkin() { SendSkin(0); }
        static readonly int[] RetryAfter = { 5, 20, 60, 180 };   // segundos: soluco de internet se resolve sem a pessoa fazer nada
        void SendSkin(int attempt)
        {
            int id = ++sendId; var r = Envio.Nada;
            Background(() => r = Perfil.Send(), err =>
            {
                if (id != sendId) return;
                sent = r; ShowSent();
                if (r != Envio.Falhou) return;
                log.AppendText(DateTime.Now.ToString("HH:mm:ss") + "  A skin não foi enviada: " + Perfil.SendError + Environment.NewLine);
                if (attempt >= RetryAfter.Length) return;
                var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(RetryAfter[attempt]) };
                t.Tick += (s, e) => { t.Stop(); if (id == sendId) SendSkin(attempt + 1); };
                t.Start();
            });
        }
        void ShowSent()
        {
            lSent.Visibility = Perfil.Server == null || Perfil.Active == null || Perfil.CurrentName == null || sent == Envio.Nada ? Visibility.Collapsed : Visibility.Visible;
            lSent.Foreground = sent == Envio.Enviada ? Good : Warn;
            lSent.Text = sent == Envio.Enviada ? "Seus amigos já podem ver esta skin."
                : sent == Envio.Ocupado ? "Outra pessoa do grupo já usa o nome " + Perfil.CurrentName + ". Só você vê a sua skin até escolher outro nome."
                : "Não consegui enviar a skin para os amigos agora. O programa vai tentar de novo sozinho.";
        }

        void PickSkin()
        {
            var d = new Microsoft.Win32.OpenFileDialog { Title = "Escolha o arquivo da skin", Filter = "Skin do Minecraft (*.png)|*.png", Multiselect = true };
            string down = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            if (Directory.Exists(down)) d.InitialDirectory = down;
            if (d.ShowDialog(W) == true) AddSkins(d.FileNames);
        }
        void AddSkins(string[] files) { ChangeSkin(() => { foreach (var f in files) Perfil.Add(f); }); ShowProfile(); }
        void OpenSkinSite()
        {
            try { Start(SkinSite, ""); lStatus.Text = "Ache a skin, clique em Download e arraste o arquivo para cá."; } catch (Exception ex) { Fail(ex); }
        }

        void SaveName()
        {
            string n = tName.Text.Trim();
            try
            {
                if (!Perfil.ValidName(n)) { lName.Foreground = Bad; lName.Text = "Use de 3 a 16 letras, números ou _ (sem espaço e sem acento)."; return; }
                string old = Perfil.CurrentName;
                if (n == old && Perfil.PendingName == null) { lStatus.Text = "Esse já é o seu nome."; return; }
                if (old != null && old != n && !Ask("Trocar o nome para " + n + "?", "Nos servidores e nos mundos dos amigos, o Minecraft reconhece você pelo nome. Com um nome novo você entra lá como jogador novo, sem os itens de antes.\n\nSe voltar para o nome " + old + ", tudo volta.", "Trocar nome", "Cancelar")) return;
                Perfil.SetName(n);
                Perfil.Apply(packs);
                Keyboard.ClearFocus();
                ShowProfile();
                SendSkin();
                lStatus.Text = Perfil.PendingName == null ? "Pronto! Seu nome agora é " + n + "." : "Nome guardado.";
            }
            catch (Exception ex) { Fail(ex); }
        }

        // so para teste: foto da janela
        public void Shot(string file)
        {
            var root = (FrameworkElement)W.Content;
            var v = new DrawingVisual();
            using (var dc = v.RenderOpen()) { dc.DrawRectangle(W.Background, null, new Rect(root.RenderSize)); dc.DrawRectangle(new VisualBrush(root), null, new Rect(root.RenderSize)); }
            var r = new RenderTargetBitmap((int)root.ActualWidth, (int)root.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            r.Render(v);
            var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(r));
            using (var f = File.Create(file)) e.Save(f);
        }
    }
}
