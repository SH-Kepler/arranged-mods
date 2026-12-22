// Arranged Mods - janela principal
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace ArrangedMods
{
    public class MainForm : Form
    {
        static readonly Color Green = Color.FromArgb(46, 125, 50);
        static readonly Color Dark = Color.FromArgb(38, 50, 56);
        readonly Font fNormal = new Font("Segoe UI", 10f);
        readonly Font fBold = new Font("Segoe UI", 10f, FontStyle.Bold);
        readonly Font fTitle = new Font("Segoe UI Semibold", 15f);

        Dictionary<string, object> catalog;
        List<PackInfo> packs = new List<PackInfo>();
        bool busy, loading;

        Panel top;
        ListView lv;
        Label lName, lDesc, lInfo, lStatus, lUpdate;
        Button bMain, bTL, bFolder, bRepair, bNew, bVer, bRen, bReload;
        ProgressBar bar;
        TextBox log;

        float k = 1f;
        int S(int v) { return (int)Math.Round(v * k); }

        public MainForm()
        {
            Text = "Arranged Mods " + Core.AppVersion;
            Font = fNormal;
            AutoScaleMode = AutoScaleMode.None;
            using (var g = CreateGraphics()) k = g.DpiX / 96f;
            ClientSize = new Size(S(900), S(640));
            MinimumSize = new Size(S(820), S(600));
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.White;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            top = new Panel { Dock = DockStyle.Top, Height = S(64), BackColor = Dark };
            var title = new Label { Text = "Arranged Mods", Font = fTitle, ForeColor = Color.White, AutoSize = true, Location = new Point(S(16), S(6)) };
            var sub = new Label { Text = "Os modpacks do grupo, sempre iguais para todo mundo.", ForeColor = Color.FromArgb(176, 190, 197), AutoSize = true, Location = new Point(S(18), S(38)) };
            lUpdate = new Label { ForeColor = Color.FromArgb(255, 213, 79), Font = fBold, AutoSize = true, Cursor = Cursors.Hand, Visible = false };
            lUpdate.Click += (s, e) => UpdateApp();
            top.Controls.AddRange(new Control[] { title, sub, lUpdate });

            lv = new ListView { View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false, HeaderStyle = ColumnHeaderStyle.Nonclickable };
            lv.Columns.Add("Modpack", 190); lv.Columns.Add("Situação", 150);
            lv.SelectedIndexChanged += (s, e) => ShowSelected();
            lv.DoubleClick += (s, e) => { if (bMain.Enabled) bMain.PerformClick(); };

            lName = new Label { Font = fTitle, AutoSize = false };
            lDesc = new Label { AutoSize = false, ForeColor = Color.FromArgb(55, 71, 79) };
            lInfo = new Label { AutoSize = false, ForeColor = Color.Gray, AutoEllipsis = true };
            bMain = Btn("Jogar", true);
            bTL = Btn("Abrir TLauncher", false);
            bFolder = Btn("Abrir pasta", false);
            bRepair = Btn("Reparar", false);
            bNew = Btn("Novo modpack pessoal", false);
            bVer = Btn("Mudar versão", false);
            bRen = Btn("Renomear", false);
            bReload = Btn("Atualizar lista", false);

            bar = new ProgressBar();
            lStatus = new Label { AutoSize = false, AutoEllipsis = true };
            log = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BackColor = Color.FromArgb(250, 250, 250), Font = new Font("Consolas", 9f) };

            Controls.AddRange(new Control[] { top, lv, lName, lDesc, lInfo, bMain, bTL, bFolder, bRepair, bNew, bVer, bRen, bReload, bar, lStatus, log });
            Resize += (s, e) => DoLayout();
            DoLayout();

            bMain.Click += (s, e) => MainAction();
            bRepair.Click += (s, e) =>
            {
                var p = Sel();
                if (p == null || !p.IsCatalog || busy) return;
                if (MessageBox.Show(this, "Reparar confere todos os arquivos do " + p.Name + " e baixa de novo só o que estiver faltando ou estragado. Seus mundos não são apagados.\n\nReparar agora?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                    RunInstall(p);
            };
            bTL.Click += (s, e) => { if (busy) return; try { Core.OpenTLauncher(); } catch (Exception ex) { Warn(ex); } };
            bFolder.Click += (s, e) => { var p = Sel(); if (p != null && Directory.Exists(p.Dir)) Process.Start("explorer.exe", "\"" + p.Dir + "\""); };
            bNew.Click += (s, e) => NewPack();
            bVer.Click += (s, e) => ChangeVersion();
            bRen.Click += (s, e) => RenamePack();
            bReload.Click += (s, e) => Reload(true);
            Shown += (s, e) => Reload(true);
            FormClosing += (s, e) =>
            {
                if (busy && MessageBox.Show(this, "A instalação ainda está rodando. Se fechar agora, é só abrir de novo depois que ela continua de onde parou.\n\nFechar mesmo assim?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                    e.Cancel = true;
            };
        }

        Button Btn(string text, bool primary)
        {
            var b = new Button { Text = text, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand };
            b.FlatAppearance.BorderColor = Color.FromArgb(200, 200, 200);
            if (primary) { b.BackColor = Green; b.ForeColor = Color.White; b.Font = new Font("Segoe UI", 12f, FontStyle.Bold); b.FlatAppearance.BorderColor = Green; }
            // botao "Flat" nao fica cinza sozinho quando desativado
            b.EnabledChanged += (s, e) =>
            {
                if (primary) { b.BackColor = b.Enabled ? Green : Color.FromArgb(165, 196, 167); b.FlatAppearance.BorderColor = b.BackColor; }
                else b.ForeColor = b.Enabled ? Color.Black : Color.FromArgb(160, 160, 160);
            };
            return b;
        }

        void DoLayout()
        {
            int W = ClientSize.Width, H = ClientSize.Height, m = S(16), gap = S(10);
            top.Height = S(64);
            int y0 = top.Height + m;
            int listW = S(370), logH = S(90);
            int bottom = H - m - logH - S(50);
            lv.SetBounds(m, y0, listW, bottom - y0);
            lv.Columns[0].Width = S(190); lv.Columns[1].Width = listW - S(190) - S(24);
            int x = m + listW + S(20), rw = W - x - m, half = (rw - gap) / 2, third = (rw - 2 * gap) / 3, bh = S(38);
            int y = y0;
            lName.SetBounds(x, y, rw, S(34)); y += S(38);
            lDesc.SetBounds(x, y, rw, S(84)); y += S(88);
            lInfo.SetBounds(x, y, rw, S(46)); y += S(52);
            bMain.SetBounds(x, y, rw, S(50)); y += S(50) + gap;
            bTL.SetBounds(x, y, third, bh); bFolder.SetBounds(x + third + gap, y, third, bh); bRepair.SetBounds(x + 2 * (third + gap), y, rw - 2 * (third + gap), bh);
            int yb = bottom - bh;
            bNew.SetBounds(x, yb, half, bh); bReload.SetBounds(x + half + gap, yb, rw - half - gap, bh);
            yb -= bh + gap;
            bVer.SetBounds(x, yb, half, bh); bRen.SetBounds(x + half + gap, yb, rw - half - gap, bh);
            bar.SetBounds(m, bottom + S(12), W - 2 * m, S(16));
            lStatus.SetBounds(m, bottom + S(30), W - 2 * m, S(22));
            log.SetBounds(m, H - m - logH, W - 2 * m, logH);
            DoLayoutTop();
        }
        void DoLayoutTop() { if (lUpdate != null) lUpdate.Location = new Point(ClientSize.Width - lUpdate.Width - S(16), S(22)); }

        PackInfo Sel() { return lv.SelectedItems.Count == 0 ? null : (PackInfo)lv.SelectedItems[0].Tag; }
        void Warn(Exception ex) { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }

        // chamadas vindas de outras threads: ignoradas se a janela ja fechou
        void UI(Action a)
        {
            try { if (!IsDisposed && IsHandleCreated) BeginInvoke(a); } catch (InvalidOperationException) { }
        }
        void Log(string t)
        {
            if (InvokeRequired) { UI(() => Log(t)); return; }
            log.AppendText(DateTime.Now.ToString("HH:mm:ss") + "  " + t + Environment.NewLine);
            lStatus.Text = t;
        }
        void OpenSite()
        {
            string url = Json.Str(Json.ObjAt(catalog, "app"), "download");
            if (string.IsNullOrEmpty(url) || !url.StartsWith("https://")) url = "https://sh-kepler.github.io/arranged-mods/";
            Process.Start(url);
        }
        // instalado: baixa, troca e reabre sozinho. Sem instalar: manda para o site
        void UpdateApp()
        {
            if (busy || loading) return;
            if (!Setup.CanUpdate(catalog)) { OpenSite(); return; }
            busy = true;
            lUpdate.Text = "Atualizando o programa...";
            DoLayoutTop();
            ShowSelected();
            Log("Baixando a versão nova do programa...");
            var t = new Thread(() =>
            {
                Exception err = null;
                try { Setup.Update(catalog, null); } catch (Exception ex) { err = ex; }
                UI(() =>
                {
                    busy = false;
                    if (err == null)
                    {
                        try { Setup.Start(Setup.RestartArg); Close(); return; } catch (Exception ex) { err = ex; }
                    }
                    ShowAppUpdate("Não deu para atualizar: clique aqui para tentar de novo");
                    ShowSelected();
                    Log("Não deu para atualizar o programa: " + err.Message);
                });
            });
            t.IsBackground = true;
            t.Start();
        }
        void ShowAppUpdate(string text)
        {
            lUpdate.Text = text;
            lUpdate.Visible = true;
            DoLayoutTop();
        }

        void Reload(bool fetch)
        {
            if (busy || loading) return;
            if (!fetch) { Fill(); return; }
            loading = true;
            lStatus.Text = "Carregando a lista de modpacks...";
            ShowSelected();
            var t = new Thread(() =>
            {
                string warn = null; bool mustUpdate = false;
                Dictionary<string, object> c = null;
                try { c = Core.LoadCatalog(out warn, out mustUpdate); }
                catch (Exception ex) { warn = ex.Message; }
                UI(() =>
                {
                    loading = false;
                    catalog = c;
                    if (warn != null) Log(warn);
                    if (mustUpdate) ShowAppUpdate("Atualize o programa: clique aqui");
                    else
                    {
                        Version latest;
                        if (Version.TryParse(Json.Str(Json.ObjAt(catalog, "app"), "version") ?? "", out latest) && latest > new Version(Core.AppVersion))
                            ShowAppUpdate("Nova versão " + latest + " do programa: clique aqui para atualizar");
                    }
                    Fill();
                    if (warn != null) lStatus.Text = warn;
                });
            });
            t.IsBackground = true;
            t.Start();
        }

        void Fill()
        {
            string sel = Sel() != null ? Sel().Dir : null;
            try { packs = Core.GetPacks(catalog); }
            catch (Exception ex) { packs = new List<PackInfo>(); Log("Erro ao ler os modpacks: " + ex.Message); }
            string act = TLauncherProps.ActiveDir();
            lv.BeginUpdate();
            lv.Items.Clear();
            foreach (var p in packs)
            {
                bool isAct = Paths.Norm(p.Dir) == act;
                var it = new ListViewItem((isAct ? "▶ " : "    ") + p.Name);
                it.SubItems.Add(p.Status);
                it.Tag = p;
                if (isAct) it.Font = fBold;
                if (p.IsCatalog && (p.NeedsUpdate || !p.Installed || p.Incomplete)) it.ForeColor = Color.FromArgb(230, 81, 0);
                lv.Items.Add(it);
                if (p.Dir == sel) it.Selected = true;
            }
            if (lv.SelectedItems.Count == 0 && lv.Items.Count > 0) lv.Items[0].Selected = true;
            lv.EndUpdate();
            var a = packs.FirstOrDefault(p => Paths.Norm(p.Dir) == act);
            if (!busy) lStatus.Text = a != null ? "Ativo no TLauncher agora: " + a.Name : "O TLauncher está usando uma pasta que não é nenhum destes modpacks.";
            ShowSelected();
        }

        void ShowSelected()
        {
            var p = Sel();
            bool idle = !busy && !loading;
            lv.Enabled = idle;
            bNew.Enabled = bReload.Enabled = bTL.Enabled = idle;
            bFolder.Enabled = idle && p != null;
            lName.Text = p != null ? p.Name : "";
            lDesc.Text = p != null ? p.Description : "";
            if (p == null) { lInfo.Text = ""; bMain.Enabled = bRepair.Enabled = bVer.Enabled = bRen.Enabled = false; return; }
            lInfo.Text = "Versão no TLauncher: " + (string.IsNullOrEmpty(p.Version) ? "(escolher no TLauncher)" : p.Version) + "\nPasta: " + p.Dir;
            if (p.Incomplete) bMain.Text = "Continuar instalação";
            else if (p.IsCatalog && !p.Installed) bMain.Text = "Instalar";
            else if (p.NeedsUpdate) bMain.Text = "Atualizar";
            else bMain.Text = "Jogar";
            bMain.Enabled = idle;
            bRepair.Enabled = idle && p.IsCatalog && p.Installed && !p.Incomplete;
            bVer.Enabled = bRen.Enabled = idle && !p.IsCatalog && !p.Offline;
        }

        void MainAction()
        {
            var p = Sel();
            if (p == null || busy || loading) return;
            if (p.IsCatalog && (!p.Installed || p.NeedsUpdate || p.Incomplete)) { RunInstall(p); return; }
            try
            {
                Core.Switch(p);
                Fill();
                string extra = string.IsNullOrEmpty(p.Version) ? "\n\nEste modpack não tem versão definida: no TLauncher, escolha a versão certa na lista antes de clicar em Entrar (ou use \"Mudar versão\" aqui)." : "";
                AskOpenTL("Pronto! O TLauncher vai abrir o modpack " + p.Name + "." + extra);
            }
            catch (Exception ex) { Warn(ex); }
        }

        void AskOpenTL(string msg)
        {
            if (MessageBox.Show(this, msg + "\n\nAbrir o TLauncher agora?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
            {
                try { Core.OpenTLauncher(); Close(); } catch (Exception ex) { Warn(ex); }
            }
        }

        void RunInstall(PackInfo p)
        {
            if (Core.GameOpen()) { MessageBox.Show(this, "O TLauncher ou o Minecraft está aberto. Feche os dois (inclusive o ícone perto do relógio) e clique de novo.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            busy = true; ShowSelected();
            log.Clear();
            bar.Value = 0;
            var t = new Thread(() =>
            {
                Exception err = null;
                try
                {
                    Core.Install(p, Log, (n, total, name) => UI(() =>
                    {
                        bar.Maximum = Math.Max(1, total); bar.Value = Math.Max(0, Math.Min(n, bar.Maximum));
                        lStatus.Text = string.Format("{2}: {0}/{1}", n, total, name);
                    }));
                }
                catch (Exception ex) { err = ex; }
                UI(() =>
                {
                    busy = false;
                    Fill();
                    if (err == null)
                    {
                        bar.Value = bar.Maximum;
                        AskOpenTL("PRONTO! " + p.Name + " instalado.\n\nNo TLauncher a versão \"" + p.Version + "\" já vem escolhida. É só clicar em ENTRAR (a primeira vez demora, é normal).");
                    }
                    else if (err is PrereqException) ShowPrereq(p, err.Message);
                    else
                    {
                        Log("ERRO: " + err.Message);
                        if (!(err is UserMessageException)) Log(err.ToString());
                        MessageBox.Show(this, err.Message + "\n\nO que já foi baixado não se perde: é só clicar de novo.\nSe continuar dando erro, tire um print desta janela e mande para quem te passou o programa.", Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                });
            });
            t.IsBackground = true;
            t.Start();
        }

        void ShowPrereq(PackInfo p, string msg)
        {
            string bv = Json.Str(p.Catalog, "baseVersion");
            MessageBox.Show(this, msg + "\n\nCada modpack precisa de uma versão do Minecraft instalada pelo TLauncher. Para o " + p.Name + " é a " + bv + ". Falta um passo (só na primeira vez):\n\n" +
                "1) Abra o TLauncher\n" +
                "2) Confira se a versão escolhida (embaixo) é a  " + bv + "  (já deixei escolhida)\n" +
                "3) Clique em ENTRAR e espere o Minecraft abrir até o menu. Ele abre sem mods, é normal\n" +
                "4) Feche o Minecraft e o TLauncher\n" +
                "5) Volte aqui e clique em Instalar de novo", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        // ---------- modpacks pessoais ----------
        Form Dialog(string title, out TextBox tb, out ComboBox cb, string name, string version, bool askName, bool askVer)
        {
            var d = new Form { Text = title, Font = fNormal, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, StartPosition = FormStartPosition.CenterParent, AutoScaleMode = AutoScaleMode.None, ShowInTaskbar = false };
            int y = S(15); tb = null; cb = null;
            if (askName)
            {
                d.Controls.Add(new Label { Text = "Nome do modpack:", Bounds = new Rectangle(S(15), y, S(400), S(22)) }); y += S(24);
                tb = new TextBox { Text = name, Bounds = new Rectangle(S(15), y, S(400), S(26)), MaxLength = 60 }; d.Controls.Add(tb); y += S(38);
            }
            if (askVer)
            {
                d.Controls.Add(new Label { Text = "Versão que abre no TLauncher:", Bounds = new Rectangle(S(15), y, S(400), S(22)) }); y += S(24);
                cb = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Bounds = new Rectangle(S(15), y, S(400), S(26)) };
                cb.Items.Add("(escolher depois no TLauncher)");
                foreach (var v in Core.GetVersions()) cb.Items.Add(v);
                cb.SelectedIndex = Math.Max(0, cb.Items.IndexOf(version ?? "")); d.Controls.Add(cb); y += S(38);
            }
            var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Bounds = new Rectangle(S(230), y + S(4), S(88), S(32)) };
            var cn = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, Bounds = new Rectangle(S(327), y + S(4), S(88), S(32)) };
            d.Controls.Add(ok); d.Controls.Add(cn); d.AcceptButton = ok; d.CancelButton = cn;
            d.ClientSize = new Size(S(430), y + S(50));
            return d;
        }
        static string VerOf(ComboBox cb) { return cb == null || cb.SelectedIndex <= 0 ? "" : (string)cb.SelectedItem; }

        void NewPack()
        {
            TextBox tb; ComboBox cb;
            using (var d = Dialog("Novo modpack pessoal", out tb, out cb, "", "", true, true))
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    string dir = Core.NewPersonalPack(tb.Text, VerOf(cb), packs);
                    Fill();
                    foreach (ListViewItem it in lv.Items) if (((PackInfo)it.Tag).Dir == dir) it.Selected = true;
                    MessageBox.Show(this, "Modpack criado. Coloque os mods dele na pasta mods que vai abrir agora.\n\nDepois é só clicar em Jogar.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    Process.Start("explorer.exe", "\"" + Path.Combine(dir, "mods") + "\"");
                }
                catch (Exception ex) { Warn(ex); }
            }
        }

        void ChangeVersion()
        {
            var p = Sel(); if (p == null || p.IsCatalog || p.Offline) return;
            TextBox tb; ComboBox cb;
            using (var d = Dialog("Versão de " + p.Name, out tb, out cb, p.Name, p.Version, false, true))
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    Core.SavePersonal(p, p.Name, VerOf(cb), packs);
                    p.Version = VerOf(cb);
                    if (Paths.Norm(p.Dir) == TLauncherProps.ActiveDir() && p.Version != "")
                    {
                        if (Core.GameOpen()) throw new UserMessageException("Salvei a versão, mas o TLauncher está aberto. Feche e clique em Jogar de novo.");
                        TLauncherProps.Set(new Dictionary<string, string> { { "login.version.game", p.Version } });
                    }
                    Fill();
                }
                catch (Exception ex) { Warn(ex); }
            }
        }

        void RenamePack()
        {
            var p = Sel(); if (p == null || p.IsCatalog || p.Offline) return;
            TextBox tb; ComboBox cb;
            using (var d = Dialog("Renomear " + p.Name, out tb, out cb, p.Name, p.Version, true, false))
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try { Core.SavePersonal(p, tb.Text, p.Version, packs); Fill(); }
                catch (Exception ex) { Warn(ex); }
            }
        }
    }
}
