// Arranged Mods - logica (sem janela). C# 5 / .NET Framework 4.8 (ja vem no Windows 10/11).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Management;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace ArrangedMods
{
    public class UserMessageException : Exception
    {
        public UserMessageException(string msg) : base(msg) { }
    }

    public class PrereqException : UserMessageException
    {
        public PrereqException(string msg) : base(msg) { }
    }

    public static class Json
    {
        static JavaScriptSerializer S()
        {
            var s = new JavaScriptSerializer();
            s.MaxJsonLength = int.MaxValue;
            s.RecursionLimit = 1000;
            return s;
        }
        public static object Parse(string text) { return S().DeserializeObject(text); }
        public static Dictionary<string, object> Obj(object o) { return o as Dictionary<string, object>; }
        public static object Get(Dictionary<string, object> d, string k)
        {
            object v;
            return d != null && d.TryGetValue(k, out v) ? v : null;
        }
        public static Dictionary<string, object> ObjAt(Dictionary<string, object> d, string k) { return Obj(Get(d, k)); }
        public static object[] Arr(object o)
        {
            if (o == null) return new object[0];
            var a = o as object[];
            if (a != null) return a;
            var l = o as ArrayList;
            if (l != null) return l.ToArray();
            return new object[0];
        }
        public static object[] ArrAt(Dictionary<string, object> d, string k) { return Arr(Get(d, k)); }
        public static string Str(Dictionary<string, object> d, string k)
        {
            object v = Get(d, k);
            if (v == null) return null;
            return Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture);
        }
        public static int Int(Dictionary<string, object> d, string k, int def)
        {
            object v = Get(d, k);
            if (v == null) return def;
            try { return Convert.ToInt32(v); } catch { return def; }
        }
        public static string Write(object o) { return S().Serialize(o); }
        public static string Pretty(object o)
        {
            // indentacao simples para arquivos que pessoas podem abrir
            string json = Write(o);
            var sb = new StringBuilder();
            int ind = 0; bool q = false, esc = false;
            foreach (char c in json)
            {
                if (q)
                {
                    sb.Append(c);
                    if (esc) esc = false;
                    else if (c == '\\') esc = true;
                    else if (c == '"') q = false;
                    continue;
                }
                if (c == '"') { q = true; sb.Append(c); }
                else if (c == '{' || c == '[') { sb.Append(c).Append('\n').Append(' ', ++ind * 2); }
                else if (c == '}' || c == ']') { sb.Append('\n').Append(' ', --ind * 2).Append(c); }
                else if (c == ',') { sb.Append(c).Append('\n').Append(' ', ind * 2); }
                else if (c == ':') { sb.Append(": "); }
                else sb.Append(c);
            }
            return sb.ToString();
        }
    }

    public static class Paths
    {
        public static readonly bool Test = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("AM_ROOT"));
        public static string Root { get { return Test ? Environment.GetEnvironmentVariable("AM_ROOT") : Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData); } }
        public static string MC { get { return Path.Combine(Root, ".minecraft"); } }
        public static string Packs { get { return Path.Combine(Root, ".minecraft-modpacks"); } }
        public static string Props { get { return Path.Combine(Root, ".tlauncher", "tlauncher-2.0.properties"); } }
        public static string MainMeta { get { return Path.Combine(Packs, "_principal.json"); } }
        public static string AppDir { get { return Path.Combine(Root, ".arranged-mods"); } }
        public static string Temp { get { return Test ? Path.Combine(Root, "_tmp") : Path.Combine(Path.GetTempPath(), "arranged-mods"); } }
        public static readonly string[] Shared = { "assets", "libraries", "versions", "runtime" };

        public static string Norm(string p)
        {
            if (string.IsNullOrEmpty(p)) return "";
            try { return Path.GetFullPath(p).TrimEnd('\\').ToLowerInvariant(); } catch { return p.ToLowerInvariant(); }
        }
    }

    // ---------- configuracoes do TLauncher (arquivo .properties do Java) ----------
    public static class TLauncherProps
    {
        static readonly Encoding Latin1 = Encoding.GetEncoding(28591);

        public static string Unescape(string v)
        {
            v = Regex.Replace(v, @"\\u([0-9a-fA-F]{4})", m => ((char)Convert.ToInt32(m.Groups[1].Value, 16)).ToString());
            return Regex.Replace(v, @"\\(.)", "$1");
        }
        public static string Escape(string v)
        {
            var sb = new StringBuilder();
            foreach (char c in v)
            {
                if (c == '\\') sb.Append("\\\\");
                else if (c == ':' || c == '=') sb.Append('\\').Append(c);
                else if (c > 126) sb.AppendFormat("\\u{0:x4}", (int)c);
                else sb.Append(c);
            }
            return sb.ToString();
        }
        public static bool Exists { get { return File.Exists(Paths.Props); } }
        public static string Get(string key)
        {
            if (!Exists) return null;
            foreach (var l in File.ReadAllLines(Paths.Props, Latin1))
            {
                int i = l.IndexOf('=');
                if (i > 0 && l.Substring(0, i).Trim() == key) return Unescape(l.Substring(i + 1));
            }
            return null;
        }
        public static void Set(IDictionary<string, string> pairs)
        {
            var lines = new List<string>(File.ReadAllLines(Paths.Props, Latin1));
            var done = new HashSet<string>();
            for (int i = 0; i < lines.Count; i++)
            {
                int j = lines[i].IndexOf('=');
                if (j <= 0) continue;
                string k = lines[i].Substring(0, j).Trim();
                if (pairs.ContainsKey(k)) { lines[i] = k + "=" + Escape(pairs[k]); done.Add(k); }
            }
            foreach (var kv in pairs) if (!done.Contains(kv.Key)) lines.Add(kv.Key + "=" + Escape(kv.Value));
            File.SetAttributes(Paths.Props, FileAttributes.Normal);
            File.WriteAllLines(Paths.Props, lines, Latin1);
        }
        public static string ActiveDir()
        {
            string g = null;
            try { g = Get("minecraft.gamedir"); } catch { }
            return Paths.Norm(string.IsNullOrEmpty(g) ? Paths.MC : g);
        }
    }

    public class PackInfo
    {
        public string Id;            // id do catalogo (null = modpack pessoal)
        public string Name;
        public string Description;
        public string Dir;
        public string Version;       // versao que abre no TLauncher
        public bool Main;            // pasta .minecraft
        public Dictionary<string, object> Catalog;
        public int InstalledRevision = -1;   // -1 = nao instalado
        public bool LegacyInstall;           // instalado pelo .bat antigo
        public bool Incomplete;              // instalacao comecou e nao terminou
        public bool Offline;                 // pack do grupo instalado, mas sem a lista do site agora
        public string InstalledAjustes = ""; // ajustes do grupo que estavam ligados na ultima instalacao

        public bool IsCatalog { get { return Catalog != null; } }
        public bool Installed { get { return !IsCatalog || InstalledRevision >= 0 || LegacyInstall; } }
        public bool NeedsUpdate
        {
            get
            {
                return IsCatalog && Installed && (LegacyInstall || InstalledRevision < Json.Int(Catalog, "revision", 0)
                    || InstalledAjustes != Core.AjustesAssinatura(Catalog));
            }
        }
        public string Status
        {
            get
            {
                if (Offline) return "Instalado (sem a lista)";
                if (!IsCatalog) return "Pessoal";
                if (Incomplete) return "Instalação incompleta";
                if (!Installed) return "Não instalado";
                if (NeedsUpdate) return "Atualização disponível";
                return "Pronto para jogar";
            }
        }
    }

    public static class Core
    {
        public const string AppVersion = "1.2.0";
        public const int CatalogFormat = 2;
        public const string DefaultCatalog = "https://sh-kepler.github.io/arranged-mods/catalogo.json";
        public const string UA = "ArrangedMods/" + AppVersion + " (+https://sh-kepler.github.io/arranged-mods/)";
        // unico lugar de onde o programa aceita bibliotecas do loader (elas rodam dentro do jogo)
        static readonly string[] AllowedLoaderRepos = { "https://maven.fabricmc.net/" };
        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        // ---------- catalogo ----------
        static Dictionary<string, object> ParseCatalog(string text, out bool newerFormat)
        {
            newerFormat = false;
            var parsed = Json.Obj(Json.Parse(text));
            if (parsed == null) throw new FormatException("lista com formato inválido");
            int f = Json.Int(parsed, "format", 0);
            if (f > CatalogFormat) { newerFormat = true; return null; }
            if (f != CatalogFormat) throw new FormatException("lista com formato desconhecido");
            if (!(Json.Get(parsed, "packs") is object[] || Json.Get(parsed, "packs") is ArrayList) || Json.ArrAt(parsed, "packs").Length == 0)
                throw new FormatException("lista sem modpacks");
            return parsed;
        }

        public static Dictionary<string, object> LoadCatalog(out string warning, out bool mustUpdateApp)
        {
            warning = null; mustUpdateApp = false;
            string src = Environment.GetEnvironmentVariable("AM_CATALOG");
            if (string.IsNullOrEmpty(src)) src = DefaultCatalog;
            string cache = Path.Combine(Paths.AppDir, "catalogo.json");
            string problem;
            try
            {
                string text = File.Exists(src) ? File.ReadAllText(src, Encoding.UTF8)
                    : Net.GetString(src + (src.Contains("?") ? "&" : "?") + "t=" + DateTime.UtcNow.Ticks, 8000);
                bool newer;
                var parsed = ParseCatalog(text, out newer);
                if (newer)
                {
                    // ainda da para jogar com a ultima lista salva; so instalar coisa nova precisa do programa novo
                    mustUpdateApp = true;
                    warning = "Esta versão do programa ficou velha para a lista de modpacks. Baixe a versão nova no site.";
                    try
                    {
                        bool n2;
                        if (File.Exists(cache)) return ParseCatalog(File.ReadAllText(cache, Encoding.UTF8), out n2);
                    }
                    catch { }
                    return null;
                }
                try { Directory.CreateDirectory(Paths.AppDir); File.WriteAllText(cache, text, Utf8); } catch { }
                return parsed;
            }
            catch (WebException e) { problem = "Sem internet ou o site não respondeu (" + e.Message + ")."; }
            catch (FormatException e) { problem = "A lista de modpacks do site está com problema (" + e.Message + "). Avise quem cuida do grupo."; }
            catch (ArgumentException e) { problem = "A lista de modpacks do site está com problema (" + e.Message + "). Avise quem cuida do grupo."; }
            catch (Exception e) { problem = "Não consegui carregar a lista de modpacks (" + e.Message + ")."; }
            try
            {
                if (File.Exists(cache))
                {
                    bool newer;
                    var c = ParseCatalog(File.ReadAllText(cache, Encoding.UTF8), out newer);
                    if (c != null) { warning = problem + " Usando a última lista salva."; return c; }
                }
            }
            catch { }
            warning = problem;
            return null;
        }

        static bool SafeName(string n)
        {
            return !string.IsNullOrWhiteSpace(n) && n.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && n.Trim('.', ' ') != "" && !IsReserved(n);
        }

        public static string CatalogPackDir(Dictionary<string, object> p)
        {
            if (Json.Str(p, "folder") == "main") return Paths.MC;
            string id = Json.Str(p, "id");
            if (!SafeName(id)) return null;
            return Path.Combine(Paths.Packs, id);
        }

        static Dictionary<string, object> ReadJsonFile(string path)
        {
            try { return File.Exists(path) ? Json.Obj(Json.Parse(File.ReadAllText(path, Encoding.UTF8))) : null; }
            catch { return null; }
        }
        static void WriteJsonFile(string path, object o)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            ClearAttr(path);
            File.WriteAllText(path, Json.Pretty(o), Utf8);
        }
        static void WriteText(string path, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            ClearAttr(path);
            File.WriteAllText(path, text, Utf8);
        }

        public static List<PackInfo> GetPacks(Dictionary<string, object> catalog)
        {
            var list = new List<PackInfo>();
            var used = new HashSet<string>();
            foreach (var o in Json.ArrAt(catalog, "packs"))
            {
                var p = Json.Obj(o);
                string id = Json.Str(p, "id");
                if (p == null || !SafeName(id)) continue;
                var pi = new PackInfo();
                pi.Id = id;
                pi.Name = Json.Str(p, "name") ?? id;
                pi.Description = Json.Str(p, "description") ?? "";
                pi.Catalog = p;
                pi.Dir = CatalogPackDir(p);
                if (pi.Dir == null) continue;
                // a pasta ja e de um modpack pessoal com esse nome: o do grupo vai para outra pasta
                if (Paths.Norm(pi.Dir) != Paths.Norm(Paths.MC) && File.Exists(Path.Combine(pi.Dir, "modpack.json")) && !File.Exists(Path.Combine(pi.Dir, "arranged-mods.json")))
                    pi.Dir = pi.Dir + "-grupo";
                if (used.Contains(Paths.Norm(pi.Dir))) continue;
                pi.Main = Paths.Norm(pi.Dir) == Paths.Norm(Paths.MC);
                pi.Version = Json.Str(p, "versionName");
                var st = ReadJsonFile(Path.Combine(pi.Dir, "arranged-mods.json"));
                string marker = Json.Str(p, "marker");
                bool legacy = marker != null && SafeName(marker) && File.Exists(Path.Combine(pi.Dir, marker));
                if (st != null && Json.Str(st, "id") == pi.Id)
                {
                    pi.InstalledRevision = Json.Int(st, "revision", 0);
                    pi.InstalledAjustes = Json.Str(st, "ajustes") ?? "";
                    if (pi.InstalledRevision < 0)
                    {
                        // comecou e nao terminou: guarda a revisao anterior, se tinha
                        pi.Incomplete = true;
                        int prev = Json.Int(st, "previousRevision", -1);
                        pi.InstalledRevision = prev;
                        if (prev < 0 && legacy) pi.LegacyInstall = true;
                    }
                }
                else if (legacy) pi.LegacyInstall = true;
                if (pi.InstalledRevision >= 0 || pi.LegacyInstall) HealMods(pi.Dir);
                list.Add(pi);
                used.Add(Paths.Norm(pi.Dir));
            }
            if (!used.Contains(Paths.Norm(Paths.MC)))
            {
                var pi = OfflineGroupPack(Paths.MC);
                if (pi == null)
                {
                    var m = ReadJsonFile(Paths.MainMeta);
                    pi = new PackInfo { Dir = Paths.MC };
                    pi.Name = (m != null ? Json.Str(m, "name") : null) ?? "Principal";
                    pi.Version = m != null ? Json.Str(m, "version") : null;
                    pi.Description = "A pasta normal do Minecraft (.minecraft).";
                }
                pi.Main = true;
                list.Add(pi);
                used.Add(Paths.Norm(Paths.MC));
            }
            if (Directory.Exists(Paths.Packs))
            {
                foreach (var d in Directory.GetDirectories(Paths.Packs).OrderBy(x => x))
                {
                    if (used.Contains(Paths.Norm(d))) continue;
                    var og = OfflineGroupPack(d);
                    if (og != null) { list.Add(og); continue; }
                    var j = ReadJsonFile(Path.Combine(d, "modpack.json"));
                    if (j == null) continue;
                    var pi = new PackInfo { Dir = d, Name = Json.Str(j, "name") ?? Path.GetFileName(d), Version = Json.Str(j, "version") };
                    pi.Description = "Modpack pessoal. Coloque os mods na pasta mods dele (botão Abrir pasta).";
                    list.Add(pi);
                }
            }
            return list;
        }

        // modpack do grupo ja instalado, quando a lista do site nao esta disponivel: da para jogar, nao para instalar
        static PackInfo OfflineGroupPack(string dir)
        {
            var st = ReadJsonFile(Path.Combine(dir, "arranged-mods.json"));
            if (st == null || Json.Int(st, "revision", -1) < 0) return null;
            var pi = new PackInfo { Dir = dir };
            pi.Name = Json.Str(st, "name") ?? Json.Str(st, "id") ?? Path.GetFileName(dir);
            pi.Version = Json.Str(st, "versionName");
            pi.Offline = true;
            pi.Description = "Modpack do grupo já instalado. A lista do site não está disponível agora: dá para jogar, mas para atualizar ou reparar é preciso internet (ou a versão nova do programa).";
            return pi;
        }

        public static string[] GetVersions()
        {
            string v = Path.Combine(Paths.MC, "versions");
            if (!Directory.Exists(v)) return new string[0];
            return Directory.GetDirectories(v).Select(Path.GetFileName)
                .Where(n => File.Exists(Path.Combine(v, n, n + ".json"))).OrderBy(n => n).ToArray();
        }

        // ---------- processos ----------
        public static bool GameOpen()
        {
            if (Process.GetProcesses().Any(p => p.ProcessName.StartsWith("TLauncher", StringComparison.OrdinalIgnoreCase))) return true;
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT CommandLine FROM Win32_Process WHERE Name='java.exe' OR Name='javaw.exe'"))
                    foreach (ManagementObject o in s.Get())
                    {
                        string cl = Convert.ToString(o["CommandLine"]) ?? "";
                        if (Regex.IsMatch(cl, "tlauncher|KnotClient|net\\.minecraft\\.client", RegexOptions.IgnoreCase)) return true;
                    }
            }
            catch { }
            return false;
        }
        // modo teste: a pasta de teste nao e usada pelo TLauncher de verdade
        public static bool Busy() { return !(Paths.Test && Environment.GetEnvironmentVariable("AM_CMD") != null) && GameOpen(); }
        static void RequireClosed()
        {
            if (Busy()) throw new UserMessageException("O TLauncher ou o Minecraft está aberto. Feche os dois (inclusive o ícone perto do relógio) e tente de novo.");
        }

        // ---------- modpacks pessoais / troca ----------
        static readonly string[] Reserved = { "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9" };
        static bool IsReserved(string n)
        {
            string b = n.Trim().Split('.')[0].Trim().ToUpperInvariant();
            return Reserved.Contains(b);
        }

        public static string CleanName(string n)
        {
            n = (n ?? "").Trim();
            foreach (char c in Path.GetInvalidFileNameChars()) n = n.Replace(c.ToString(), "");
            n = n.Replace("%", "").Replace("!", "").Replace("^", "");   // o cmd expande %VAR% e !VAR!
            n = n.Trim('.', ' ');
            if (IsReserved(n)) n = n + "-pack";
            return n;
        }

        public static void EnsureLinks(string dir)
        {
            Directory.CreateDirectory(dir);
            foreach (var s in Paths.Shared)
            {
                string target = Path.Combine(Paths.MC, s);
                Directory.CreateDirectory(target);
                string link = Path.Combine(dir, s);
                if (Directory.Exists(link) || File.Exists(link)) continue;
                var psi = new ProcessStartInfo("cmd.exe", "/d /c mklink /J \"" + link + "\" \"" + target + "\"");
                psi.CreateNoWindow = true; psi.UseShellExecute = false;
                var pr = Process.Start(psi); pr.WaitForExit();
                if (!Directory.Exists(link)) throw new UserMessageException("Não consegui criar o atalho da pasta " + s + ".");
            }
        }

        static void CheckUniqueName(string name, List<PackInfo> existing, PackInfo self)
        {
            if (existing.Any(p => p != self && string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)))
                throw new UserMessageException("Já existe um modpack chamado '" + name + "'.");
        }

        public static string NewPersonalPack(string name, string version, List<PackInfo> existing)
        {
            name = (name ?? "").Trim();
            string folder = CleanName(name);
            if (folder == "") throw new UserMessageException("Escolha um nome para o modpack.");
            CheckUniqueName(name, existing, null);
            string dir = Path.Combine(Paths.Packs, folder);
            if (existing.Any(p => Paths.Norm(p.Dir) == Paths.Norm(dir) || (p.Id != null && string.Equals(p.Id, folder, StringComparison.OrdinalIgnoreCase))))
                throw new UserMessageException("Esse nome é reservado para um modpack do grupo. Escolha outro nome.");
            if (Directory.Exists(dir)) throw new UserMessageException("A pasta '" + folder + "' já existe em .minecraft-modpacks.");
            try
            {
                EnsureLinks(dir);
                Directory.CreateDirectory(Path.Combine(dir, "mods"));
                string opt = Path.Combine(Paths.MC, "options.txt");
                if (File.Exists(opt)) File.Copy(opt, Path.Combine(dir, "options.txt"));
                WriteJsonFile(Path.Combine(dir, "modpack.json"), new Dictionary<string, object> { { "name", name }, { "version", version ?? "" } });
            }
            catch
            {
                RemovePackFolder(dir);
                throw;
            }
            return dir;
        }

        // apaga uma pasta de modpack sem entrar nos atalhos (junctions) das pastas compartilhadas
        static void RemovePackFolder(string dir)
        {
            try
            {
                if (!Directory.Exists(dir)) return;
                foreach (var s in Paths.Shared)
                {
                    var l = new DirectoryInfo(Path.Combine(dir, s));
                    if (l.Exists && (l.Attributes & FileAttributes.ReparsePoint) != 0) l.Delete(false);
                }
                Directory.Delete(dir, true);
            }
            catch { }
        }

        public static void SavePersonal(PackInfo p, string name, string version, List<PackInfo> existing)
        {
            name = (name ?? "").Trim();
            if (name == "") throw new UserMessageException("Escolha um nome.");
            CheckUniqueName(name, existing, p);
            var o = new Dictionary<string, object> { { "name", name }, { "version", version ?? "" } };
            if (p.Main) WriteJsonFile(Paths.MainMeta, o);
            else WriteJsonFile(Path.Combine(p.Dir, "modpack.json"), o);
        }

        public static void Switch(PackInfo p)
        {
            if (!TLauncherProps.Exists) throw new UserMessageException("Não achei as configurações do TLauncher. Abra o TLauncher uma vez, feche, e tente de novo.");
            RequireClosed();
            if (!p.Main) EnsureLinks(p.Dir);
            if (p.Catalog != null) HealMods(p.Dir);
            FixLang(p.Dir);
            var pairs = new Dictionary<string, string> { { "minecraft.gamedir", p.Dir }, { "minecraft.language", "false" } };
            if (!string.IsNullOrEmpty(p.Version)) pairs["login.version.game"] = p.Version;
            TLauncherProps.Set(pairs);
        }

        // O TLauncher vem com "usar o idioma do launcher no jogo" ligado: a cada abertura ele troca o jogo para
        // portugues de Portugal (pt_pt) e as traducoes brasileiras somem. O app desliga essa opcao
        // (minecraft.language=false) e, na primeira vez, poe pt_br de volta. Depois vale o que a pessoa escolher no jogo.
        static void FixLang(string dir)
        {
            try
            {
                if (TLauncherProps.Get("minecraft.language") == "false") return;
                string opt = Path.Combine(dir, "options.txt");
                if (ReadOptions(opt).Any(kv => kv.Key == "lang" && kv.Value == "pt_pt"))
                    SetLines(opt, ':', new Dictionary<string, string> { { "lang", "pt_br" } });
            }
            catch { }
        }

        // Se alguem escolher no TLauncher uma versao "de fabrica" (ex.: Fabric 1.20.1) enquanto a pasta do jogo
        // e a de um modpack do grupo, o TLauncher poe o mod de skin dele (de outra versao) na pasta mods
        // e o modpack para de abrir. Aqui tira esse arquivo (vai para mods-removidos, nada e apagado).
        static void HealMods(string dir)
        {
            try
            {
                string mods = Path.Combine(dir, "mods");
                if (!Directory.Exists(mods)) return;
                var bad = Directory.GetFiles(mods, "tl_skin_cape*.jar");
                if (bad.Length == 0 || GameOpen()) return;
                foreach (var f in bad)
                    MoveTo(f, Path.Combine(dir, "mods-removidos"));
            }
            catch { }
        }

        public static void OpenTLauncher()
        {
            string exe = Path.Combine(Paths.MC, "TLauncher.exe");
            if (!File.Exists(exe)) throw new UserMessageException("Não achei o TLauncher.exe. Abra o TLauncher pelo atalho de sempre.");
            Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = Paths.MC, UseShellExecute = true });
        }

        // ---------- utilidades de arquivo ----------
        static void ClearAttr(string p) { if (File.Exists(p)) File.SetAttributes(p, FileAttributes.Normal); }

        static List<KeyValuePair<string, string>> ReadOptions(string path)
        {
            var r = new List<KeyValuePair<string, string>>();
            if (!File.Exists(path)) return r;
            foreach (var l in File.ReadAllLines(path, Encoding.UTF8))
            {
                int i = l.IndexOf(':');
                if (i > 0) r.Add(new KeyValuePair<string, string>(l.Substring(0, i), l.Substring(i + 1)));
            }
            return r;
        }

        static void SetLines(string path, char sep, IDictionary<string, string> pairs)
        {
            var lines = File.Exists(path) ? new List<string>(File.ReadAllLines(path, Encoding.UTF8)) : new List<string>();
            var done = new HashSet<string>();
            for (int i = 0; i < lines.Count; i++)
            {
                string k = lines[i].Split(sep)[0];
                if (pairs.ContainsKey(k)) { lines[i] = k + sep + pairs[k]; done.Add(k); }
            }
            foreach (var kv in pairs) if (!done.Contains(kv.Key)) lines.Add(kv.Key + sep + kv.Value);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            ClearAttr(path);
            File.WriteAllLines(path, lines, Utf8);
        }

        // Primeira instalacao: as configuracoes padrao do pack (resource packs, interface...) entram
        // no options.txt que ja existe; so o idioma da pessoa e mantido.
        static void MergePackOptions(string opt, List<KeyValuePair<string, string>> packOpts)
        {
            var pairs = new Dictionary<string, string>();
            foreach (var kv in packOpts) if (kv.Key != "lang") pairs[kv.Key] = kv.Value;
            if (pairs.Count > 0) SetLines(opt, ':', pairs);
        }

        static bool SafeRel(string rel)
        {
            if (string.IsNullOrEmpty(rel) || rel.Contains("..") || rel.StartsWith("/") || rel.StartsWith("\\") || rel.Contains(":")) return false;
            return rel.Split('/', '\\').All(s => s.Length > 0 && s.IndexOfAny(Path.GetInvalidFileNameChars()) < 0);
        }
        static string Combine(string dir, string rel) { return Path.Combine(dir, rel.Replace('/', '\\')); }

        static bool Glob(string name, string pattern)
        {
            return Regex.IsMatch(name, "^" + Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".") + "$", RegexOptions.IgnoreCase);
        }

        static string Need(Dictionary<string, object> d, string k, string what)
        {
            string v = Json.Str(d, k);
            if (string.IsNullOrEmpty(v)) throw new UserMessageException("A lista de modpacks está incompleta (falta " + what + "). Avise quem cuida do grupo.");
            return v;
        }

        // ---------- instalacao de um modpack do catalogo ----------
        public static void Install(PackInfo pack, Action<string> log, Action<int, int, string> progress)
        {
            var p = pack.Catalog;
            string dir = pack.Dir;
            string MC = Paths.MC;

            // a lista vem da internet: confere tudo que vira caminho ou endereco antes de comecar
            string baseV = Need(p, "baseVersion", "baseVersion");
            string vname = Need(p, "versionName", "versionName");
            if (!SafeName(baseV) || !SafeName(vname)) throw new UserMessageException("Nome de versão inválido na lista de modpacks.");
            var mr = Json.ObjAt(p, "mrpack");
            string mrUrl = Need(mr, "url", "o link do modpack"), mrSha1 = Need(mr, "sha1", "o hash do modpack");
            if (!IsModrinth(mrUrl)) throw new UserMessageException("Link inesperado na lista: " + mrUrl);
            var loader = Json.ObjAt(p, "loader");
            string repo = Need(loader, "repo", "o repositório do loader");
            if (!AllowedLoaderRepos.Contains(repo)) throw new UserMessageException("Repositório de bibliotecas não permitido na lista: " + repo);
            string marker = Json.Str(p, "marker");
            if (marker != null && !SafeName(marker)) throw new UserMessageException("Nome de arquivo inválido na lista: " + marker);

            if (!TLauncherProps.Exists && !Paths.Test)
                throw new PrereqException("Não achei o TLauncher neste computador.");
            string srcJson = Path.Combine(MC, "versions", baseV, baseV + ".json");
            string srcJar = Path.Combine(MC, "versions", baseV, baseV + ".jar");
            RequireClosed();
            if (!File.Exists(srcJson) || !File.Exists(srcJar))
            {
                PrepareBaseVersion(baseV);
                throw new PrereqException("Falta a versão " + baseV + " no TLauncher.");
            }
            var drive = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(MC)));
            if (drive.AvailableFreeSpace < 3L * 1024 * 1024 * 1024) throw new UserMessageException("Pouco espaço no disco. Libere pelo menos 3 GB e tente de novo.");

            string tmp = Paths.Temp; Directory.CreateDirectory(tmp);
            if (!pack.Main) EnsureLinks(dir);
            Directory.CreateDirectory(dir);

            // 1. backup de mods antigos + marca de instalacao em andamento
            log("Preparando a pasta do modpack...");
            string mods = Path.Combine(dir, "mods");
            string state = Path.Combine(dir, "arranged-mods.json");
            string markerPath = marker != null ? Path.Combine(dir, marker) : null;
            bool again = File.Exists(state) || (markerPath != null && File.Exists(markerPath));
            if (again) log("Achei uma instalação anterior: vou conferir tudo e baixar só o que falta.");
            else if (Directory.Exists(mods) && Directory.GetFiles(mods).Length > 0)
            {
                string bk = Path.Combine(dir, "mods-antigos-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
                Directory.Move(mods, bk);
                log("Seus mods antigos foram guardados em: " + bk);
            }
            Directory.CreateDirectory(mods);
            var prevState = ReadJsonFile(state);
            int prevRev = prevState != null ? Json.Int(prevState, "revision", -1) : -1;
            if (prevRev < 0 && prevState != null) prevRev = Json.Int(prevState, "previousRevision", -1);
            bool firstInstall = !again;
            if (prevState != null && Json.Get(prevState, "firstInstall") != null) firstInstall = Convert.ToBoolean(Json.Get(prevState, "firstInstall"));
            var ajustesAntes = new HashSet<string>(prevState != null ? Json.ArrAt(prevState, "ajustesAplicados").Select(x => Convert.ToString(x)) : new string[0]);
            WriteJsonFile(state, new Dictionary<string, object> { { "id", pack.Id }, { "revision", -1 }, { "previousRevision", prevRev }, { "firstInstall", firstInstall }, { "ajustesAplicados", ajustesAntes.ToArray() }, { "status", "instalando" } });
            if (markerPath != null && !File.Exists(markerPath)) WriteText(markerPath, "instalacao em andamento (Arranged Mods)\r\n");

            // 2. modpack (.mrpack): fica guardado para as proximas atualizacoes
            string mrFile = Path.Combine(tmp, CleanName(pack.Id) + "-" + mrSha1.ToLowerInvariant() + ".mrpack");
            foreach (var old in Directory.GetFiles(tmp, CleanName(pack.Id) + "-*.mrpack"))
                if (!string.Equals(old, mrFile, StringComparison.OrdinalIgnoreCase)) try { File.Delete(old); } catch { }
            int sizeMB = Json.Int(mr, "sizeMB", 0);
            bool cached = File.Exists(mrFile) && Net.Hash(mrFile, "SHA1") == mrSha1.ToLowerInvariant();
            log(cached ? "Conferindo o modpack (já estava baixado)..." : "Baixando o modpack (" + sizeMB + " MB)...");
            long lastTick = 0;
            Net.Download(mrUrl, mrFile, "SHA1", mrSha1, (got, len) =>
            {
                long now = Environment.TickCount;
                if (now - lastTick < 250 && got != len) return;
                lastTick = now;
                int tot = len > 0 ? (int)(len / 1048576) : sizeMB;
                progress((int)(got / 1048576), Math.Max(1, tot), "Baixando o modpack (MB)");
            });

            object[] files;
            using (var zip = ZipFile.OpenRead(mrFile))
            {
                var e = zip.GetEntry("modrinth.index.json");
                if (e == null) throw new UserMessageException("Arquivo do modpack corrompido.");
                using (var r = new StreamReader(e.Open(), Encoding.UTF8))
                    files = Json.ArrAt(Json.Obj(Json.Parse(r.ReadToEnd())), "files");

                // 3. mods e arquivos do pack
                var extras = Json.ArrAt(p, "extraMods");
                var libs = Json.ArrAt(loader, "libraries");
                int total = files.Length + extras.Length + libs.Length, n = 0;
                log("Baixando " + files.Length + " mods e pacotes do modpack...");
                foreach (var fo in files)
                {
                    var f = Json.Obj(fo); n++;
                    var env = Json.ObjAt(f, "env");
                    if (env != null && Json.Str(env, "client") == "unsupported") continue;
                    string rel = Json.Str(f, "path");
                    if (!SafeRel(rel)) continue;
                    string url = Convert.ToString(Json.ArrAt(f, "downloads").FirstOrDefault());
                    if (!IsModrinth(url)) throw new UserMessageException("Link inesperado no modpack: " + url);
                    progress(n, total, Path.GetFileName(rel));
                    Net.Download(url, Combine(dir, rel), "SHA512", Json.Str(Json.ObjAt(f, "hashes"), "sha512"), null);
                }

                // 4. configuracoes do pack
                log("Copiando configurações, texturas e shaders do pack...");
                int skippedLong = 0;
                foreach (var pre in new[] { "overrides/", "client-overrides/" })
                    foreach (var en in zip.Entries)
                    {
                        if (!en.FullName.StartsWith(pre) || en.FullName.EndsWith("/")) continue;
                        string rel = en.FullName.Substring(pre.Length);
                        if (!SafeRel(rel)) continue;
                        string dest = Combine(dir, rel);
                        if (rel == "options.txt" && File.Exists(dest))
                        {
                            // nunca apaga as configuracoes da pessoa; na primeira vez, aplica as do pack por cima
                            if (firstInstall)
                                using (var rr = new StreamReader(en.Open(), Encoding.UTF8))
                                {
                                    string tmpOpt = Path.Combine(tmp, "pack-options.txt");
                                    File.WriteAllText(tmpOpt, rr.ReadToEnd(), Utf8);
                                    MergePackOptions(dest, ReadOptions(tmpOpt));
                                    File.Delete(tmpOpt);
                                }
                            continue;
                        }
                        if (dest.Length >= 259)
                        {
                            // o Windows nao aceita caminho tao comprido (acontece com usuario de nome longo)
                            skippedLong++;
                            continue;
                        }
                        Directory.CreateDirectory(Path.GetDirectoryName(dest));
                        ClearAttr(dest);
                        en.ExtractToFile(dest, true);
                    }
                if (skippedLong > 0) log("Aviso: " + skippedLong + " arquivo(s) do pack não foram copiados porque o caminho ficaria comprido demais para o Windows (normalmente são arquivos internos de shaders).");

                // 5. mods extras do grupo
                log("Baixando os mods extras do grupo...");
                foreach (var xo in extras)
                {
                    var x = Json.Obj(xo); n++;
                    string url = Json.Str(x, "url");
                    if (!IsModrinth(url) && !IsCurseForgeCdn(url)) throw new UserMessageException("Link inesperado na lista: " + url);
                    string fn = Path.GetFileName(Json.Str(x, "file") ?? "");
                    if (!SafeName(fn)) continue;
                    progress(n, total, fn);
                    long tick = 0;
                    Net.Download(url, Path.Combine(ExtraFolder(dir, mods, x), fn), "SHA512", Json.Str(x, "sha512"), (got, len) =>
                    {
                        // arquivos grandes (as musicas tem ~300 MB): mostra o andamento em MB
                        if (len < 20 * 1048576) return;
                        long now = Environment.TickCount;
                        if (now - tick < 250 && got != len) return;
                        tick = now;
                        progress((int)(got / 1048576), (int)(len / 1048576), fn + " (MB)");
                    });
                }

                // 6. tira da pasta mods o que nao faz parte desta versao
                if (again)
                {
                    var expected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var fo in files) { string rel = Json.Str(Json.Obj(fo), "path"); if (rel != null && rel.StartsWith("mods/")) expected.Add(Path.GetFileName(rel)); }
                    foreach (var xo in extras) if (Json.Str(Json.Obj(xo), "folder") != "resourcepacks") expected.Add(Path.GetFileName(Json.Str(Json.Obj(xo), "file") ?? ""));
                    foreach (var en in zip.Entries) if (en.FullName.StartsWith("overrides/mods/") && en.Name.EndsWith(".jar")) expected.Add(en.Name);
                    string rem = Path.Combine(dir, "mods-removidos");
                    foreach (var f in Directory.GetFiles(mods))
                    {
                        if (expected.Contains(Path.GetFileName(f))) continue;
                        // mods nossos (ajustes): sao refeitos logo abaixo se estiverem ligados
                        if (Path.GetFileName(f).StartsWith("arranged-")) { ClearAttr(f); File.Delete(f); continue; }
                        MoveTo(f, rem);
                        log("Removido da pasta mods (não faz mais parte do modpack): " + Path.GetFileName(f));
                    }
                }

                // 7. correcoes
                log("Aplicando correções (Java, skin do TLauncher, teclas, configurações)...");
                ApplyFixes(p, dir, mods, firstInstall);
                // modpack em pasta propria: na primeira vez, usa o idioma que a pessoa ja usa no Minecraft
                if (firstInstall && !pack.Main)
                {
                    var lang = ReadOptions(Path.Combine(MC, "options.txt")).FirstOrDefault(kv => kv.Key == "lang");
                    if (!string.IsNullOrEmpty(lang.Value)) SetLines(Path.Combine(dir, "options.txt"), ':', new Dictionary<string, string> { { "lang", lang.Value } });
                }
                // ajustes do grupo (traducao etc.): ligados/desligados pela lista do site
                ApplyAjustes(p, dir, ajustesAntes, log);
                FixLang(dir);

                // 8. versao no TLauncher
                log("Criando a versão \"" + vname + "\" no TLauncher...");
                CreateVersion(p, repo, MC, baseV, vname, srcJson, srcJar, (name) => { n++; progress(n, total, name); });
            }

            // 9. TLauncher: pasta, versao e memoria
            log("Ajustando o TLauncher (pasta do jogo, versão e memória)...");
            if (TLauncherProps.Exists)
            {
                long ramGB = (long)Math.Round(new Microsoft.VisualBasic.Devices.ComputerInfo().TotalPhysicalMemory / 1073741824.0);
                int ram = ramGB >= 14 ? 6144 : ramGB >= 11 ? 5120 : 4096;
                TLauncherProps.Set(new Dictionary<string, string> {
                    { "minecraft.gamedir", dir }, { "login.version.game", vname },
                    { "minecraft.language", "false" }, { "minecraft.memory.ram3", ram.ToString() }, { "minecraft.versions.modified", "true" } });
                log("Memória do jogo: " + (ram / 1024) + " GB (seu PC tem " + ramGB + " GB)");
                if (ramGB < 8) log("Aviso: seu PC tem menos de 8 GB de RAM. O jogo pode ficar pesado.");
            }
            WriteJsonFile(state, new Dictionary<string, object> {
                { "id", pack.Id }, { "name", pack.Name }, { "versionName", vname }, { "revision", Json.Int(p, "revision", 0) },
                { "ajustes", AjustesAssinatura(p) }, { "ajustesAplicados", AjustesLigados(p).Select(a => Json.Str(a, "id")).ToArray() },
                { "installed", DateTime.Now.ToString("yyyy-MM-dd HH:mm") }, { "app", AppVersion } });
            pack.InstalledAjustes = AjustesAssinatura(p);
            if (markerPath != null) WriteText(markerPath, pack.Name + " instalado pelo Arranged Mods em " + DateTime.Now + "\r\n");
            pack.InstalledRevision = Json.Int(p, "revision", 0);
            pack.LegacyInstall = false;
            pack.Incomplete = false;
            log("PRONTO!");
        }

        // a versao base precisa ser aberta uma vez no TLauncher. Se a pasta do jogo ainda for a de outro
        // modpack, o TLauncher abre a versao base com os mods errados (e ainda deixa o mod de skin dele la).
        // Por isso aponta o TLauncher para uma pasta vazia, so para esse passo, e ja deixa a versao escolhida.
        static void PrepareBaseVersion(string baseV)
        {
            if (!TLauncherProps.Exists) return;
            string d = Path.Combine(Paths.Packs, "versao-base");
            Directory.CreateDirectory(d);
            TLauncherProps.Set(new Dictionary<string, string> { { "minecraft.gamedir", d }, { "login.version.game", baseV } });
        }

        // mods que o autor so publica no CurseForge: baixados do servidor oficial de arquivos deles
        static bool IsCurseForgeCdn(string url)
        {
            Uri u;
            return Uri.TryCreate(url, UriKind.Absolute, out u) && u.Scheme == "https" && (u.Host == "mediafilez.forgecdn.net" || u.Host == "edge.forgecdn.net");
        }

        // extras vao para mods/ (padrao) ou resourcepacks/ (pacotes de textura)
        static string ExtraFolder(string dir, string mods, Dictionary<string, object> x)
        {
            string f = Json.Str(x, "folder");
            if (f == "resourcepacks") return Path.Combine(dir, "resourcepacks");
            if (f == null || f == "mods") return mods;
            throw new UserMessageException("Pasta inesperada na lista: " + f);
        }

        static bool IsModrinth(string url)
        {
            Uri u;
            return Uri.TryCreate(url, UriKind.Absolute, out u) && u.Scheme == "https" && u.Host == "cdn.modrinth.com";
        }

        static void MoveTo(string file, string folder)
        {
            Directory.CreateDirectory(folder);
            string dest = Path.Combine(folder, Path.GetFileName(file));
            if (File.Exists(dest)) { ClearAttr(dest); File.Delete(dest); }
            ClearAttr(file);
            File.Move(file, dest);
        }

        static void ApplyFixes(Dictionary<string, object> p, string dir, string mods, bool firstInstall)
        {
            string rem = Path.Combine(dir, "mods-removidos");
            foreach (var g in Json.ArrAt(p, "removeMods"))
                foreach (var f in Directory.GetFiles(mods))
                    if (Glob(Path.GetFileName(f), Convert.ToString(g))) MoveTo(f, rem);

            foreach (var pa in Json.ArrAt(p, "patches"))
                if (Convert.ToString(pa) == "c2me-java21") PatchC2me(mods);

            foreach (var fo in Json.ArrAt(p, "files"))
            {
                var f = Json.Obj(fo);
                string rel = Json.Str(f, "path");
                if (!SafeRel(rel) || rel.EndsWith(".jar", StringComparison.OrdinalIgnoreCase)) continue;
                WriteText(Combine(dir, rel), Json.Str(f, "content") ?? "");
            }

            string opt = Path.Combine(dir, "options.txt");
            string defOpt = Json.Str(p, "defaultOptions");
            string defPath = defOpt != null && SafeRel(defOpt) ? Combine(dir, defOpt) : null;
            if (defPath != null && File.Exists(defPath))
            {
                if (!File.Exists(opt)) File.Copy(defPath, opt);
                // quem abriu a versao base antes ja tem options.txt: na primeira instalacao, aplica as do pack
                else if (firstInstall) MergePackOptions(opt, ReadOptions(defPath));
            }

            var keys = Json.ObjAt(p, "keys");
            if (keys != null && keys.Count > 0)
            {
                var pairs = keys.ToDictionary(kv => kv.Key, kv => Convert.ToString(kv.Value));
                string kf = Json.Str(p, "keysFile");
                if (kf != null && SafeRel(kf)) SetLines(Combine(dir, kf), ':', pairs);
                // as teclas vao direto no options.txt (o Default Options nunca mexe em tecla que ja esta la)
                SetLines(opt, ':', pairs);
            }
        }

        // ---------- ajustes do grupo ----------
        // Cada modpack pode ter "ajustes": mudancas nossas (traducao, guia...) que ligam e desligam pela
        // lista do site ("ativo"). Cada um vira um pacote de recursos proprio em resourcepacks/Arranged-...,
        // sem mexer nos arquivos do pack; desligado, o pacote e apagado e sai da lista do jogo.
        static List<Dictionary<string, object>> AjustesLigados(Dictionary<string, object> p)
        {
            var r = new List<Dictionary<string, object>>();
            foreach (var ao in Json.ArrAt(p, "ajustes"))
            {
                var a = Json.Obj(ao);
                object on = a != null ? Json.Get(a, "ativo") : null;
                if (on is bool && (bool)on && !string.IsNullOrEmpty(Json.Str(a, "id"))) r.Add(a);
            }
            return r;
        }
        // muda quando um ajuste e ligado, desligado ou ganha versao nova: o programa mostra "Atualizar"
        // ("m" = ajuste que e um mod; o app 1.0.6 nao sabia instalar esses, entao o "m" faz ele oferecer de novo)
        public static string AjustesAssinatura(Dictionary<string, object> p)
        {
            return string.Join(",", AjustesLigados(p).Select(a => Json.Str(a, "id") + ":" + Json.Int(a, "versao", 1) + (Json.Str(a, "pacote") == null ? "m" : "")));
        }

        static List<string> ReadPackList(List<KeyValuePair<string, string>> opts, string key)
        {
            var kv = opts.LastOrDefault(x => x.Key == key);
            if (kv.Value == null) return null;
            try { return Json.Arr(Json.Parse(kv.Value)).Select(x => Convert.ToString(x)).ToList(); }
            catch { return null; }
        }

        static void ApplyAjustes(Dictionary<string, object> p, string dir, HashSet<string> antes, Action<string> log)
        {
            var todos = Json.ArrAt(p, "ajustes");
            if (todos.Length == 0) return;
            string opt = Path.Combine(dir, "options.txt");
            string rp = Path.Combine(dir, "resourcepacks");
            var opts = ReadOptions(opt);
            var packs = ReadPackList(opts, "resourcePacks");
            var incompat = ReadPackList(opts, "incompatibleResourcePacks");
            var packs0 = packs != null ? string.Join("|", packs) : null;
            if (packs == null) packs = new List<string> { "vanilla", "fabric" };
            string lang = null;
            foreach (var ao in todos)
            {
                var a = Json.Obj(ao);
                if (a == null) continue;
                string id = Json.Str(a, "id");
                object on0 = Json.Get(a, "ativo");
                bool on = on0 is bool && (bool)on0;
                string pasta = Json.Str(a, "pacote");
                if (pasta != null && (!SafeName(pasta) || !pasta.StartsWith("Arranged-"))) pasta = null;
                // traducoes que ficam fora do pacote (missoes do FTB Quests, livros do modpack): apaga antes, para
                // nao sobrar nada quando o ajuste e desligado (so arquivos/pastas pt_br)
                foreach (var lo in Json.ArrAt(a, "limpar"))
                {
                    string rel = lo as string;
                    if (rel == null || !SafeRel(rel) || !Regex.IsMatch(rel, @"^(config/ftbquests/quests/lang/pt_br\.snbt|patchouli_books/[A-Za-z0-9_\-]+/pt_br)$")) continue;
                    string alvo = Combine(dir, rel);
                    if (File.Exists(alvo)) { ClearAttr(alvo); File.Delete(alvo); }
                    else if (Directory.Exists(alvo)) Directory.Delete(alvo, true);
                }
                // ajuste que e um mod (ex.: o guia): so um .zip com mods/arranged-*.jar, sem pacote de recursos
                if (Json.Str(a, "pacote") == null && on && Json.ObjAt(a, "zip") != null)
                {
                    log("Ajuste do grupo: " + (Json.Str(a, "nome") ?? id));
                    ExtrairAjuste(Json.ObjAt(a, "zip"), dir, null, log);
                }
                if (pasta != null)
                {
                    // sempre refaz do zero: o que estiver no pacote e exatamente o que a lista manda
                    string key = "file/" + pasta, pd = Path.Combine(rp, pasta);
                    packs.Remove(key);
                    if (incompat != null) incompat.Remove(key);
                    if (Directory.Exists(pd)) Directory.Delete(pd, true);
                    if (on)
                    {
                        log("Ajuste do grupo: " + (Json.Str(a, "nome") ?? id));
                        var meta = new Dictionary<string, object> { { "pack", new Dictionary<string, object> {
                            { "pack_format", Json.Int(a, "packFormat", 15) }, { "description", "Arranged Mods: " + (Json.Str(a, "nome") ?? id) } } } };
                        WriteText(Path.Combine(pd, "pack.mcmeta"), Json.Pretty(meta));
                        var junta = Json.ObjAt(a, "juntarTraducoes");
                        if (junta != null) JuntarTraducoes(rp, pd, junta, log);
                        var zo = Json.ObjAt(a, "zip");
                        if (zo != null) ExtrairAjuste(zo, dir, pd, log);
                        foreach (var fo in Json.ArrAt(a, "arquivos"))
                        {
                            var f = Json.Obj(fo);
                            string rel = f != null ? Json.Str(f, "path") : null;
                            if (SafeRel(rel)) WriteText(Combine(pd, rel), Json.Str(f, "content") ?? "");
                        }
                        packs.Add(key); // fim da lista = mais prioridade
                    }
                }
                string l = Json.Str(a, "idioma");
                // o idioma so e trocado quando o ajuste e ligado; depois a pessoa pode mudar no jogo
                if (on && !string.IsNullOrEmpty(l) && !antes.Contains(id)) lang = l;
            }
            var pairs = new Dictionary<string, string>();
            bool temNosso = packs.Any(k => k.StartsWith("file/Arranged-"));
            if (string.Join("|", packs) != packs0 && (packs0 != null || temNosso)) pairs["resourcePacks"] = Json.Write(packs.ToArray());
            if (incompat != null) pairs["incompatibleResourcePacks"] = Json.Write(incompat.ToArray());
            if (lang != null) pairs["lang"] = lang;
            if (pairs.Count > 0) SetLines(opt, ':', pairs);
        }

        // conteudo grande de um ajuste (traducoes, missoes) fica num .zip no site do grupo:
        // "pacote/..." vai para o pacote de recursos do ajuste e "config/..." para a pasta config do jogo
        // (o que estiver em config/ volta ao original do pack quando o ajuste e desligado, porque toda
        // instalacao copia de novo as configuracoes do pack antes dos ajustes)
        const string SiteAjustes = "https://sh-kepler.github.io/arranged-mods/ajustes/";
        static void ExtrairAjuste(Dictionary<string, object> zo, string dir, string pd, Action<string> log)
        {
            string url = Json.Str(zo, "url"), sha = Json.Str(zo, "sha512");
            if (url == null || !url.StartsWith(SiteAjustes) || url.Contains("..") || sha == null || sha.Length != 128)
                throw new UserMessageException("Link inesperado na lista: " + url);
            string tmp = Paths.Temp; Directory.CreateDirectory(tmp);
            string zf = Path.Combine(tmp, "ajuste-" + sha.Substring(0, 16).ToLowerInvariant() + ".zip");
            log("Baixando o ajuste (" + Path.GetFileName(new Uri(url).AbsolutePath) + ")...");
            Net.Download(url, zf, "SHA512", sha, null);
            int n = 0;
            using (var zip = ZipFile.OpenRead(zf))
                foreach (var en in zip.Entries)
                {
                    if (en.FullName.EndsWith("/")) continue;
                    string dest = null;
                    if (pd != null && en.FullName.StartsWith("pacote/") && SafeRel(en.FullName.Substring(7))) dest = Combine(pd, en.FullName.Substring(7));
                    else if (en.FullName.StartsWith("config/") && SafeRel(en.FullName)) dest = Combine(dir, en.FullName);
                    else if (Regex.IsMatch(en.FullName, @"^mods/arranged-[a-z0-9\-]+\.jar$")) dest = Combine(dir, en.FullName);
                    // livros que o proprio modpack traz (Patchouli): so a capa e as paginas em portugues
                    else if (Regex.IsMatch(en.FullName, @"^patchouli_books/[A-Za-z0-9_\-]+/(book\.json|pt_br/.+\.json)$") && SafeRel(en.FullName)) dest = Combine(dir, en.FullName);
                    if (dest == null) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    ClearAttr(dest);
                    en.ExtractToFile(dest, true);
                    n++;
                }
            log("Ajuste: " + n + " arquivos.");
        }

        // junta as traducoes que vieram em varios pacotes (com nome de arquivo errado ou formato velho) num so
        static void JuntarTraducoes(string rp, string pd, Dictionary<string, object> junta, Action<string> log)
        {
            string glob = Json.Str(junta, "pacotes") ?? "";
            var de = new HashSet<string>(Json.ArrAt(junta, "de").Select(x => Convert.ToString(x)), StringComparer.OrdinalIgnoreCase);
            string para = Json.Str(junta, "para");
            if (glob == "" || de.Count == 0 || !SafeName(para ?? "") || !Directory.Exists(rp)) return;
            var porNs = new SortedDictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            int lidos = 0;
            foreach (var zf in Directory.GetFiles(rp, "*.zip").Where(f => Glob(Path.GetFileName(f), glob)).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                try
                {
                    using (var zip = ZipFile.OpenRead(zf))
                        foreach (var en in zip.Entries)
                        {
                            var m = Regex.Match(en.FullName, @"^assets/([a-z0-9_.\-]+)/lang/([^/]+)$");
                            if (!m.Success || !de.Contains(m.Groups[2].Value)) continue;
                            string txt;
                            using (var r = new StreamReader(en.Open(), Encoding.UTF8)) txt = r.ReadToEnd();
                            var d = Json.Obj(Json.Parse(txt));
                            if (d == null) continue;
                            Dictionary<string, object> acc;
                            if (!porNs.TryGetValue(m.Groups[1].Value, out acc)) porNs[m.Groups[1].Value] = acc = new Dictionary<string, object>();
                            foreach (var kv in d) acc[kv.Key] = kv.Value;
                        }
                    lidos++;
                }
                catch (Exception e) { log("Aviso: não consegui ler a tradução " + Path.GetFileName(zf) + " (" + e.Message + ")"); }
            }
            foreach (var kv in porNs) WriteText(Path.Combine(pd, "assets", kv.Key, "lang", para), Json.Pretty(kv.Value));
            log("Tradução: " + lidos + " pacotes juntados (" + porNs.Values.Sum(x => x.Count) + " frases).");
        }

        // c2me: tira o submodulo que exige Java 25 (o Cobblemon exige Java 21)
        static void PatchC2me(string mods)
        {
            var c2 = Directory.GetFiles(mods, "c2me-fabric-*.jar").FirstOrDefault();
            if (c2 == null) return;
            ClearAttr(c2);
            using (var z = ZipFile.Open(c2, ZipArchiveMode.Update))
            {
                var nm = z.Entries.Where(e => e.FullName.StartsWith("META-INF/jars/") && e.FullName.Contains("natives-math")).ToList();
                if (nm.Count == 0) return;
                foreach (var e in nm) e.Delete();
                var fm = z.GetEntry("fabric.mod.json");
                string txt;
                using (var r = new StreamReader(fm.Open(), Encoding.UTF8)) txt = r.ReadToEnd();
                var j = Json.Obj(Json.Parse(txt));
                if (j.ContainsKey("jars"))
                    j["jars"] = Json.Arr(j["jars"]).Where(x => !(Json.Str(Json.Obj(x), "file") ?? "").Contains("natives-math")).ToArray();
                fm.Delete();
                using (var w = new StreamWriter(z.CreateEntry("fabric.mod.json").Open(), Utf8)) w.Write(Json.Write(j));
            }
        }

        static void CreateVersion(Dictionary<string, object> p, string repo, string MC, string baseV, string vname, string srcJson, string srcJar, Action<string> tick)
        {
            var libs = Json.ArrAt(Json.ObjAt(p, "loader"), "libraries");
            string vdir = Path.Combine(MC, "versions", vname);
            Directory.CreateDirectory(vdir);
            var vj = Json.Obj(Json.Parse(File.ReadAllText(srcJson, Encoding.UTF8)));
            if (vj == null) throw new PrereqException("A versão " + baseV + " do TLauncher está estragada.");
            var keep = Json.ArrAt(vj, "libraries").Where(l => Json.Str(Json.Obj(l), "url") != repo).ToList();
            foreach (var lo in libs)
            {
                string name = Json.Str(Json.Obj(lo), "name");
                if (name != null) keep.Add(new Dictionary<string, object> { { "name", name }, { "url", repo } });
            }
            vj["libraries"] = keep.ToArray();
            vj["id"] = vname;
            WriteText(Path.Combine(vdir, vname + ".json"), Json.Write(vj));
            string jar = Path.Combine(vdir, vname + ".jar");
            ClearAttr(jar);
            File.Copy(srcJar, jar, true);
            string add = Path.Combine(MC, "versions", baseV, "TLauncherAdditional.json");
            if (File.Exists(add)) { string d = Path.Combine(vdir, "TLauncherAdditional.json"); ClearAttr(d); File.Copy(add, d, true); }
            foreach (var lo in libs)
            {
                var l = Json.Obj(lo);
                string rel = Json.Str(l, "path");
                if (!SafeRel(rel) || !rel.EndsWith(".jar")) continue;
                tick(Path.GetFileName(rel));
                Net.Download(repo + rel, Combine(Path.Combine(MC, "libraries"), rel), "SHA1", Json.Str(l, "sha1"), null);
            }
        }
    }

    // ---------- downloads com conferencia ----------
    public class HashMismatchException : Exception
    {
        public HashMismatchException() : base("o arquivo baixado é diferente do esperado") { }
    }

    public static class Net
    {
        static Net() { ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12; ServicePointManager.DefaultConnectionLimit = 8; }

        static HttpWebRequest Req(string url, int timeout)
        {
            var r = (HttpWebRequest)WebRequest.Create(url);
            r.UserAgent = Core.UA;
            r.Timeout = timeout; r.ReadWriteTimeout = Math.Max(timeout, 30000);
            r.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            return r;
        }

        public static string GetString(string url, int timeout)
        {
            using (var resp = Req(url, timeout).GetResponse())
            using (var r = new StreamReader(resp.GetResponseStream(), Encoding.UTF8)) return r.ReadToEnd();
        }

        // envia para o servidor de skins; devolve o codigo da resposta (200 = ok). Sem internet: WebException
        public static int Send(string method, string url, string key, byte[] body)
        {
            var r = Req(url, 12000);
            r.Method = method;
            r.AllowAutoRedirect = false;
            r.Headers["X-Chave"] = key;
            if (body != null)
            {
                r.ContentType = "image/png"; r.ContentLength = body.Length;
                using (var s = r.GetRequestStream()) s.Write(body, 0, body.Length);
            }
            try { using (var resp = (HttpWebResponse)r.GetResponse()) return (int)resp.StatusCode; }
            catch (WebException e)
            {
                var resp = e.Response as HttpWebResponse;
                if (resp == null) throw;
                using (resp) return (int)resp.StatusCode;
            }
        }

        public static string Hash(string path, string algo)
        {
            using (var h = HashAlgorithm.Create(algo))
            using (var s = File.OpenRead(path))
                return BitConverter.ToString(h.ComputeHash(s)).Replace("-", "").ToLowerInvariant();
        }

        public static void Download(string url, string dest, string algo, string hash, Action<long, long> prog)
        {
            hash = (hash ?? "").ToLowerInvariant();
            if (hash == "") throw new UserMessageException("A lista de modpacks não tem o código de conferência de " + Path.GetFileName(dest) + ". Avise quem cuida do grupo.");
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            if (File.Exists(dest) && Hash(dest, algo) == hash) return;
            string part = dest + ".part";
            Exception last = null;
            int mismatches = 0;
            for (int i = 1; i <= 3; i++)
            {
                try
                {
                    if (File.Exists(part)) { File.SetAttributes(part, FileAttributes.Normal); File.Delete(part); }
                    using (var resp = Req(url, 30000).GetResponse())
                    using (var s = resp.GetResponseStream())
                    using (var o = File.Create(part))
                    {
                        long len = resp.ContentLength, got = 0;
                        var buf = new byte[81920]; int k;
                        while ((k = s.Read(buf, 0, buf.Length)) > 0) { o.Write(buf, 0, k); got += k; if (prog != null) prog(got, len); }
                    }
                    if (Hash(part, algo) == hash)
                    {
                        if (File.Exists(dest)) { File.SetAttributes(dest, FileAttributes.Normal); File.Delete(dest); }
                        File.Move(part, dest);
                        return;
                    }
                    mismatches++;
                    last = new HashMismatchException();
                }
                catch (Exception e) { last = e; }
                try { File.Delete(part); } catch { }
                System.Threading.Thread.Sleep(2000 * i);
            }
            if (mismatches == 3)
                throw new UserMessageException("O arquivo " + Path.GetFileName(dest) + " veio diferente do que a lista de modpacks espera. Provavelmente a lista precisa ser corrigida: avise quem cuida do grupo.");
            throw new UserMessageException("Não consegui baixar " + Path.GetFileName(dest) + " (" + (last != null ? last.Message : "") + "). Verifique a internet e tente de novo: o que já baixou não se perde.");
        }
    }
}
