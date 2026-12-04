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
        public static object[] Arr(object o)
        {
            if (o == null) return new object[0];
            var a = o as object[];
            if (a != null) return a;
            var l = o as ArrayList;
            if (l != null) return l.ToArray();
            return new object[0];
        }
        public static string Str(Dictionary<string, object> d, string k)
        {
            object v;
            if (d == null || !d.TryGetValue(k, out v) || v == null) return null;
            return Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture);
        }
        public static int Int(Dictionary<string, object> d, string k, int def)
        {
            object v;
            if (d == null || !d.TryGetValue(k, out v) || v == null) return def;
            try { return Convert.ToInt32(v); } catch { return def; }
        }
        public static string Write(object o) { return S().Serialize(o); }
        public static string Pretty(object o)
        {
            // indentacao simples para arquivos que pessoas podem abrir
            string json = Write(o);
            var sb = new StringBuilder();
            int ind = 0; bool q = false;
            for (int i = 0; i < json.Length; i++)
            {
                char c = json[i];
                if (c == '"' && (i == 0 || json[i - 1] != '\\' || (i > 1 && json[i - 2] == '\\'))) q = !q;
                if (q) { sb.Append(c); continue; }
                if (c == '{' || c == '[') { sb.Append(c).Append('\n').Append(' ', ++ind * 2); }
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
            string g = Get("minecraft.gamedir");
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

        public bool IsCatalog { get { return Catalog != null; } }
        public bool Installed { get { return !IsCatalog || InstalledRevision >= 0 || LegacyInstall; } }
        public bool NeedsUpdate
        {
            get { return IsCatalog && Installed && (LegacyInstall || InstalledRevision < Json.Int(Catalog, "revision", 0)); }
        }
        public string Status
        {
            get
            {
                if (!IsCatalog) return "Pessoal";
                if (!Installed) return "Não instalado";
                if (NeedsUpdate) return "Atualização disponível";
                return "Pronto para jogar";
            }
        }
    }

    public static class Core
    {
        public const string AppVersion = "1.0.0";
        public const string DefaultCatalog = "https://sh-kepler.github.io/arranged-mods/catalogo.json";
        public const string UA = "ArrangedMods/" + AppVersion + " (+https://sh-kepler.github.io/arranged-mods/)";
        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        // ---------- catalogo ----------
        public static Dictionary<string, object> LoadCatalog(out string warning)
        {
            warning = null;
            string src = Environment.GetEnvironmentVariable("AM_CATALOG");
            if (string.IsNullOrEmpty(src)) src = DefaultCatalog;
            string cache = Path.Combine(Paths.AppDir, "catalogo.json");
            string text = null;
            try
            {
                if (File.Exists(src)) text = File.ReadAllText(src, Encoding.UTF8);
                else text = Net.GetString(src + (src.Contains("?") ? "&" : "?") + "t=" + DateTime.UtcNow.Ticks);
                var parsed = Json.Obj(Json.Parse(text));
                if (parsed == null || Json.Int(parsed, "format", 0) != 1) throw new Exception("lista em formato desconhecido");
                Directory.CreateDirectory(Paths.AppDir);
                File.WriteAllText(cache, text, Utf8);
                return parsed;
            }
            catch (Exception e)
            {
                if (File.Exists(cache))
                {
                    warning = "Sem internet ou site fora do ar: usando a última lista de modpacks salva.";
                    return Json.Obj(Json.Parse(File.ReadAllText(cache, Encoding.UTF8)));
                }
                warning = "Não consegui baixar a lista de modpacks (" + e.Message + "). Verifique a internet.";
                return null;
            }
        }

        public static string CatalogPackDir(Dictionary<string, object> p)
        {
            string folder = Json.Str(p, "folder");
            if (folder == "main") return Paths.MC;
            return Path.Combine(Paths.Packs, CleanName(Json.Str(p, "id")));
        }

        static Dictionary<string, object> ReadJsonFile(string path)
        {
            try { return File.Exists(path) ? Json.Obj(Json.Parse(File.ReadAllText(path, Encoding.UTF8))) : null; }
            catch { return null; }
        }
        static void WriteJsonFile(string path, object o)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, Json.Pretty(o), Utf8);
        }

        public static List<PackInfo> GetPacks(Dictionary<string, object> catalog)
        {
            var list = new List<PackInfo>();
            var used = new HashSet<string>();
            if (catalog != null)
            {
                foreach (var o in Json.Arr(catalog.ContainsKey("packs") ? catalog["packs"] : null))
                {
                    var p = Json.Obj(o);
                    if (p == null || Json.Str(p, "id") == null) continue;
                    var pi = new PackInfo();
                    pi.Id = Json.Str(p, "id");
                    pi.Name = Json.Str(p, "name") ?? pi.Id;
                    pi.Description = Json.Str(p, "description") ?? "";
                    pi.Catalog = p;
                    pi.Dir = CatalogPackDir(p);
                    pi.Main = Paths.Norm(pi.Dir) == Paths.Norm(Paths.MC);
                    pi.Version = Json.Str(p, "versionName");
                    var st = ReadJsonFile(Path.Combine(pi.Dir, "arranged-mods.json"));
                    if (st != null && Json.Str(st, "id") == pi.Id) pi.InstalledRevision = Json.Int(st, "revision", 0);
                    else
                    {
                        string marker = Json.Str(p, "marker");
                        if (marker != null && File.Exists(Path.Combine(pi.Dir, marker))) pi.LegacyInstall = true;
                    }
                    list.Add(pi);
                    used.Add(Paths.Norm(pi.Dir));
                }
            }
            if (!used.Contains(Paths.Norm(Paths.MC)))
            {
                var m = ReadJsonFile(Paths.MainMeta);
                var pi = new PackInfo { Dir = Paths.MC, Main = true };
                pi.Name = m != null ? Json.Str(m, "name") : "Principal";
                pi.Version = m != null ? Json.Str(m, "version") : null;
                pi.Description = "A pasta normal do Minecraft (.minecraft).";
                list.Add(pi);
            }
            if (Directory.Exists(Paths.Packs))
            {
                foreach (var d in Directory.GetDirectories(Paths.Packs).OrderBy(x => x))
                {
                    if (used.Contains(Paths.Norm(d))) continue;
                    var j = ReadJsonFile(Path.Combine(d, "modpack.json"));
                    if (j == null) continue;
                    var pi = new PackInfo { Dir = d, Name = Json.Str(j, "name") ?? Path.GetFileName(d), Version = Json.Str(j, "version") };
                    pi.Description = "Modpack pessoal. Coloque os mods na pasta mods dele (botão Abrir pasta).";
                    list.Add(pi);
                }
            }
            return list;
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
                        if (Regex.IsMatch(cl, "tlauncher|minecraft|KnotClient", RegexOptions.IgnoreCase)) return true;
                    }
            }
            catch { }
            return false;
        }
        static void RequireClosed()
        {
            if (GameOpen()) throw new UserMessageException("O TLauncher ou o Minecraft está aberto. Feche os dois (inclusive o ícone perto do relógio) e tente de novo.");
        }

        // ---------- modpacks pessoais / troca ----------
        public static string CleanName(string n)
        {
            n = (n ?? "").Trim();
            foreach (char c in Path.GetInvalidFileNameChars()) n = n.Replace(c.ToString(), "");
            return n.Trim('.', ' ');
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
                var psi = new ProcessStartInfo("cmd.exe", "/c mklink /J \"" + link + "\" \"" + target + "\"");
                psi.CreateNoWindow = true; psi.UseShellExecute = false;
                var pr = Process.Start(psi); pr.WaitForExit();
                if (!Directory.Exists(link)) throw new UserMessageException("Não consegui criar o atalho da pasta " + s + ".");
            }
        }

        public static string NewPersonalPack(string name, string version, List<PackInfo> existing)
        {
            string folder = CleanName(name);
            if (folder == "") throw new UserMessageException("Escolha um nome para o modpack.");
            if (existing.Any(p => string.Equals(p.Name, name.Trim(), StringComparison.OrdinalIgnoreCase)))
                throw new UserMessageException("Já existe um modpack chamado '" + name.Trim() + "'.");
            string dir = Path.Combine(Paths.Packs, folder);
            if (Directory.Exists(dir)) throw new UserMessageException("A pasta '" + folder + "' já existe em .minecraft-modpacks.");
            EnsureLinks(dir);
            Directory.CreateDirectory(Path.Combine(dir, "mods"));
            string opt = Path.Combine(Paths.MC, "options.txt");
            if (File.Exists(opt)) File.Copy(opt, Path.Combine(dir, "options.txt"));
            WriteJsonFile(Path.Combine(dir, "modpack.json"), new Dictionary<string, object> { { "name", name.Trim() }, { "version", version ?? "" } });
            return dir;
        }

        public static void SavePersonal(PackInfo p, string name, string version)
        {
            var o = new Dictionary<string, object> { { "name", name }, { "version", version ?? "" } };
            if (p.Main) WriteJsonFile(Paths.MainMeta, o);
            else WriteJsonFile(Path.Combine(p.Dir, "modpack.json"), o);
        }

        public static void Switch(PackInfo p)
        {
            if (!TLauncherProps.Exists) throw new UserMessageException("Não achei as configurações do TLauncher. Abra o TLauncher uma vez, feche, e tente de novo.");
            RequireClosed();
            if (!p.Main) EnsureLinks(p.Dir);
            var pairs = new Dictionary<string, string> { { "minecraft.gamedir", p.Dir } };
            if (!string.IsNullOrEmpty(p.Version)) pairs["login.version.game"] = p.Version;
            TLauncherProps.Set(pairs);
        }

        public static void OpenTLauncher()
        {
            string exe = Path.Combine(Paths.MC, "TLauncher.exe");
            if (!File.Exists(exe)) throw new UserMessageException("Não achei o TLauncher.exe. Abra o TLauncher pelo atalho de sempre.");
            Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = Paths.MC, UseShellExecute = true });
        }

        // ---------- utilidades de arquivo ----------
        static void ClearAttr(string p) { if (File.Exists(p)) File.SetAttributes(p, FileAttributes.Normal); }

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

        static bool SafeRel(string rel)
        {
            return !string.IsNullOrEmpty(rel) && !rel.Contains("..") && !rel.StartsWith("/") && !rel.StartsWith("\\") && !rel.Contains(":");
        }
        static string Combine(string dir, string rel) { return Path.Combine(dir, rel.Replace('/', '\\')); }

        static bool Glob(string name, string pattern)
        {
            return Regex.IsMatch(name, "^" + Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".") + "$", RegexOptions.IgnoreCase);
        }

        // ---------- instalacao de um modpack do catalogo ----------
        public static void Install(PackInfo pack, Action<string> log, Action<int, int, string> progress)
        {
            var p = pack.Catalog;
            string dir = pack.Dir;
            string MC = Paths.MC;
            if (!TLauncherProps.Exists && !Paths.Test)
                throw new PrereqException("Não achei o TLauncher neste computador.");
            string baseV = Json.Str(p, "baseVersion");
            string srcJson = Path.Combine(MC, "versions", baseV, baseV + ".json");
            if (!File.Exists(srcJson)) throw new PrereqException("Falta a versão " + baseV + " no TLauncher.");
            RequireClosed();
            var drive = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(MC)));
            if (drive.AvailableFreeSpace < 3L * 1024 * 1024 * 1024) throw new UserMessageException("Pouco espaço no disco. Libere pelo menos 3 GB e tente de novo.");

            string tmp = Paths.Temp; Directory.CreateDirectory(tmp);
            if (!pack.Main) EnsureLinks(dir);
            Directory.CreateDirectory(dir);

            // 1. backup de mods antigos + marca de instalacao em andamento
            log("Preparando a pasta do modpack...");
            string mods = Path.Combine(dir, "mods");
            string state = Path.Combine(dir, "arranged-mods.json");
            string marker = Json.Str(p, "marker");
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
            WriteJsonFile(state, new Dictionary<string, object> { { "id", pack.Id }, { "revision", -1 }, { "status", "instalando" } });
            if (markerPath != null && !File.Exists(markerPath)) File.WriteAllText(markerPath, "instalacao em andamento (Arranged Mods)\r\n");

            // 2. modpack (.mrpack)
            var mr = Json.Obj(p["mrpack"]);
            string mrFile = Path.Combine(tmp, CleanName(pack.Id) + ".mrpack");
            log("Baixando o modpack (" + Json.Int(mr, "sizeMB", 0) + " MB)...");
            progress(0, 1, "Baixando o modpack");
            Net.Download(Json.Str(mr, "url"), mrFile, "SHA1", Json.Str(mr, "sha1"), null);

            object[] files;
            using (var zip = ZipFile.OpenRead(mrFile))
            {
                var e = zip.GetEntry("modrinth.index.json");
                if (e == null) throw new UserMessageException("Arquivo do modpack corrompido.");
                using (var r = new StreamReader(e.Open(), Encoding.UTF8))
                    files = Json.Arr(Json.Obj(Json.Parse(r.ReadToEnd()))["files"]);

                // 3. mods e arquivos do pack
                var extras = Json.Arr(p.ContainsKey("extraMods") ? p["extraMods"] : null);
                var libs = Json.Arr(Json.Obj(p["loader"])["libraries"]);
                int total = files.Length + extras.Length + libs.Length, n = 0;
                log("Baixando " + files.Length + " mods e pacotes do modpack...");
                foreach (var fo in files)
                {
                    var f = Json.Obj(fo); n++;
                    var env = Json.Obj(f.ContainsKey("env") ? f["env"] : null);
                    if (env != null && Json.Str(env, "client") == "unsupported") continue;
                    string rel = Json.Str(f, "path");
                    if (!SafeRel(rel)) continue;
                    string url = Convert.ToString(Json.Arr(f["downloads"]).FirstOrDefault());
                    if (new Uri(url).Host != "cdn.modrinth.com") throw new UserMessageException("Link inesperado no modpack: " + url);
                    progress(n, total, Path.GetFileName(rel));
                    Net.Download(url, Combine(dir, rel), "SHA512", Json.Str(Json.Obj(f["hashes"]), "sha512"), null);
                }

                // 4. configuracoes do pack
                log("Copiando configurações, texturas e shaders do pack...");
                foreach (var pre in new[] { "overrides/", "client-overrides/" })
                    foreach (var en in zip.Entries)
                    {
                        if (!en.FullName.StartsWith(pre) || en.FullName.EndsWith("/")) continue;
                        string rel = en.FullName.Substring(pre.Length);
                        if (!SafeRel(rel)) continue;
                        string dest = Combine(dir, rel);
                        Directory.CreateDirectory(Path.GetDirectoryName(dest));
                        ClearAttr(dest);
                        en.ExtractToFile(dest, true);
                    }

                // 5. mods extras do grupo
                log("Baixando os mods extras do grupo...");
                foreach (var xo in extras)
                {
                    var x = Json.Obj(xo); n++;
                    string url = Json.Str(x, "url");
                    if (new Uri(url).Host != "cdn.modrinth.com") throw new UserMessageException("Link inesperado na lista: " + url);
                    string fn = Path.GetFileName(Json.Str(x, "file"));
                    progress(n, total, fn);
                    Net.Download(url, Path.Combine(mods, fn), "SHA512", Json.Str(x, "sha512"), null);
                }

                // 6. tira da pasta mods o que nao faz parte desta versao
                if (again)
                {
                    var expected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var fo in files) { string rel = Json.Str(Json.Obj(fo), "path"); if (rel != null && rel.StartsWith("mods/")) expected.Add(Path.GetFileName(rel)); }
                    foreach (var xo in extras) expected.Add(Path.GetFileName(Json.Str(Json.Obj(xo), "file")));
                    foreach (var en in zip.Entries) if (en.FullName.StartsWith("overrides/mods/") && en.Name.EndsWith(".jar")) expected.Add(en.Name);
                    string rem = Path.Combine(dir, "mods-removidos");
                    foreach (var f in Directory.GetFiles(mods))
                    {
                        if (expected.Contains(Path.GetFileName(f))) continue;
                        Directory.CreateDirectory(rem);
                        string dest = Path.Combine(rem, Path.GetFileName(f));
                        if (File.Exists(dest)) { ClearAttr(dest); File.Delete(dest); }
                        File.Move(f, dest);
                        log("Removido da pasta mods (não faz mais parte do modpack): " + Path.GetFileName(f));
                    }
                }

                // 7. correcoes
                log("Aplicando correções (Java, skin do TLauncher, teclas, configurações)...");
                ApplyFixes(p, dir, mods);

                // 8. versao no TLauncher
                log("Criando a versão \"" + pack.Version + "\" no TLauncher...");
                CreateVersion(p, MC, baseV, srcJson, (name) => { n++; progress(n, total, name); });
            }

            // 9. TLauncher: pasta, versao e memoria
            log("Ajustando o TLauncher (pasta do jogo, versão e memória)...");
            if (TLauncherProps.Exists)
            {
                long ramGB = (long)Math.Round(new Microsoft.VisualBasic.Devices.ComputerInfo().TotalPhysicalMemory / 1073741824.0);
                int ram = ramGB >= 14 ? 6144 : ramGB >= 11 ? 5120 : 4096;
                TLauncherProps.Set(new Dictionary<string, string> {
                    { "minecraft.gamedir", dir }, { "login.version.game", pack.Version },
                    { "minecraft.memory.ram3", ram.ToString() }, { "minecraft.versions.modified", "true" } });
                log("Memória do jogo: " + (ram / 1024) + " GB (seu PC tem " + ramGB + " GB)");
                if (ramGB < 8) log("Aviso: seu PC tem menos de 8 GB de RAM. O jogo pode ficar pesado.");
            }
            try { File.Delete(mrFile); } catch { }
            WriteJsonFile(state, new Dictionary<string, object> {
                { "id", pack.Id }, { "revision", Json.Int(p, "revision", 0) }, { "installed", DateTime.Now.ToString("yyyy-MM-dd HH:mm") }, { "app", AppVersion } });
            if (markerPath != null) File.WriteAllText(markerPath, pack.Name + " instalado pelo Arranged Mods em " + DateTime.Now + "\r\n");
            pack.InstalledRevision = Json.Int(p, "revision", 0);
            pack.LegacyInstall = false;
            log("PRONTO!");
        }

        static void ApplyFixes(Dictionary<string, object> p, string dir, string mods)
        {
            string rem = Path.Combine(dir, "mods-removidos");
            foreach (var g in Json.Arr(p.ContainsKey("removeMods") ? p["removeMods"] : null))
                foreach (var f in Directory.GetFiles(mods))
                    if (Glob(Path.GetFileName(f), Convert.ToString(g)))
                    {
                        Directory.CreateDirectory(rem);
                        string dest = Path.Combine(rem, Path.GetFileName(f));
                        if (File.Exists(dest)) { ClearAttr(dest); File.Delete(dest); }
                        File.Move(f, dest);
                    }

            foreach (var pa in Json.Arr(p.ContainsKey("patches") ? p["patches"] : null))
                if (Convert.ToString(pa) == "c2me-java21") PatchC2me(mods);

            foreach (var fo in Json.Arr(p.ContainsKey("files") ? p["files"] : null))
            {
                var f = Json.Obj(fo);
                string rel = Json.Str(f, "path");
                if (!SafeRel(rel)) continue;
                string dest = Combine(dir, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                ClearAttr(dest);
                File.WriteAllText(dest, Json.Str(f, "content"), Utf8);
            }

            var keys = Json.Obj(p.ContainsKey("keys") ? p["keys"] : null);
            if (keys != null && keys.Count > 0)
            {
                var pairs = keys.ToDictionary(kv => kv.Key, kv => Convert.ToString(kv.Value));
                string kf = Json.Str(p, "keysFile");
                if (kf != null && SafeRel(kf)) SetLines(Combine(dir, kf), ':', pairs);
                // as teclas vao direto no options.txt (o Default Options nunca mexe em tecla que ja esta la)
                string opt = Path.Combine(dir, "options.txt");
                string defOpt = Json.Str(p, "defaultOptions");
                if (!File.Exists(opt) && defOpt != null && SafeRel(defOpt) && File.Exists(Combine(dir, defOpt))) File.Copy(Combine(dir, defOpt), opt);
                SetLines(opt, ':', pairs);
            }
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

        static void CreateVersion(Dictionary<string, object> p, string MC, string baseV, string srcJson, Action<string> tick)
        {
            string vname = Json.Str(p, "versionName");
            var loader = Json.Obj(p["loader"]);
            string repo = Json.Str(loader, "repo");
            var libs = Json.Arr(loader["libraries"]);
            string vdir = Path.Combine(MC, "versions", vname);
            Directory.CreateDirectory(vdir);
            var vj = Json.Obj(Json.Parse(File.ReadAllText(srcJson, Encoding.UTF8)));
            var keep = Json.Arr(vj["libraries"]).Where(l => Json.Str(Json.Obj(l), "url") != repo).ToList();
            foreach (var lo in libs) keep.Add(new Dictionary<string, object> { { "name", Json.Str(Json.Obj(lo), "name") }, { "url", repo } });
            vj["libraries"] = keep.ToArray();
            vj["id"] = vname;
            File.WriteAllText(Path.Combine(vdir, vname + ".json"), Json.Write(vj), Utf8);
            string jar = Path.Combine(vdir, vname + ".jar");
            ClearAttr(jar);
            File.Copy(Path.Combine(MC, "versions", baseV, baseV + ".jar"), jar, true);
            string add = Path.Combine(MC, "versions", baseV, "TLauncherAdditional.json");
            if (File.Exists(add)) { string d = Path.Combine(vdir, "TLauncherAdditional.json"); ClearAttr(d); File.Copy(add, d, true); }
            foreach (var lo in libs)
            {
                var l = Json.Obj(lo);
                string rel = Json.Str(l, "path");
                if (!SafeRel(rel)) continue;
                tick(Path.GetFileName(rel));
                Net.Download(repo + rel, Combine(Path.Combine(MC, "libraries"), rel), "SHA1", Json.Str(l, "sha1"), null);
            }
        }
    }

    // ---------- downloads com conferencia ----------
    public static class Net
    {
        static Net() { ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12; ServicePointManager.DefaultConnectionLimit = 8; }

        static HttpWebRequest Req(string url)
        {
            var r = (HttpWebRequest)WebRequest.Create(url);
            r.UserAgent = Core.UA;
            r.Timeout = 30000; r.ReadWriteTimeout = 60000;
            r.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            return r;
        }

        public static string GetString(string url)
        {
            using (var resp = Req(url).GetResponse())
            using (var r = new StreamReader(resp.GetResponseStream(), Encoding.UTF8)) return r.ReadToEnd();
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
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            if (File.Exists(dest) && Hash(dest, algo) == hash) return;
            string part = dest + ".part";
            Exception last = null;
            for (int i = 1; i <= 3; i++)
            {
                try
                {
                    using (var resp = Req(url).GetResponse())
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
                    last = new Exception("arquivo veio diferente do esperado");
                }
                catch (Exception e) { last = e; }
                try { File.Delete(part); } catch { }
                System.Threading.Thread.Sleep(2000 * i);
            }
            throw new UserMessageException("Não consegui baixar " + Path.GetFileName(dest) + " (" + (last != null ? last.Message : "") + "). Verifique a internet e tente de novo: o que já baixou não se perde.");
        }
    }
}
