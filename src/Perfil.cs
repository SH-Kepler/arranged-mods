// Arranged Mods - personagem: nome (o mesmo do TLauncher) e skins guardadas no programa.
// Tudo fica em .arranged-mods: perfil.json (nome pendente, lista e skin em uso) e skins\<id>.png
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace ArrangedMods
{
    public class Skin
    {
        public string Id, Name;
        public bool Slim;            // braco fino (modelo "Alex")
        public string File { get { return Path.Combine(Perfil.SkinDir, Id + ".png"); } }
    }

    public enum Envio { Nada, Enviada, Ocupado, Falhou }
    public enum Conta { Nenhuma, Livre, Outra }

    public static class Perfil
    {
        public const int MaxSkins = 10;
        const string Loader = "Arranged Mods";                       // nome da nossa fonte no mod de skin
        const string LoaderSkin = "ArrangedSkin/{USERNAME}.png";     // relativo a pasta CustomSkinLoader do modpack
        const string LoaderNet = "Arranged Mods (amigos)";            // skins dos outros, pelo servidor do grupo
        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        public static List<Skin> Skins = new List<Skin>();
        public static string ActiveId;       // null = sem skin
        public static string PendingName;    // escolhido aqui, mas ainda nao gravado no TLauncher

        static string sentName, sentSig;     // o que esta no servidor agora
        static readonly object sync = new object(), saving = new object();

        // endereco do servidor de skins (vem da lista do site; null = ainda nao tem)
        public static string Server { get; private set; }
        public static void SetServer(Dictionary<string, object> catalog)
        {
            string u = Json.Str(catalog, "skinServer");
            Server = u != null && (u.StartsWith("https://") || (Paths.Test && u.StartsWith("http://127.0.0.1:"))) ? u.TrimEnd('/') : null;
        }

        public static string SkinDir { get { return Path.Combine(Paths.AppDir, "skins"); } }
        static string FilePath { get { return Path.Combine(Paths.AppDir, "perfil.json"); } }
        static string Accounts { get { return Path.Combine(Paths.MC, "TlauncherProfiles.json"); } }
        public static Skin Active { get { return Skins.FirstOrDefault(s => s.Id == ActiveId); } }

        // ---------- perfil.json ----------
        public static void Load()
        {
            Skins = new List<Skin>(); ActiveId = null; PendingName = null; sentName = sentSig = null;
            Dictionary<string, object> o = null;
            try { if (File.Exists(FilePath)) o = Json.Obj(Json.Parse(File.ReadAllText(FilePath, Encoding.UTF8))); } catch { }
            foreach (var x in Json.ArrAt(o, "skins"))
            {
                var j = Json.Obj(x);
                string id = Json.Str(j, "id");
                if (id == null || !Regex.IsMatch(id, "^[0-9a-f]{32}$")) continue;
                var s = new Skin { Id = id, Name = Json.Str(j, "name") ?? "Skin", Slim = Json.Str(j, "model") == "slim" };
                if (File.Exists(s.File)) Skins.Add(s);
            }
            // perfil.json estragado ou apagado: as skins continuam na pasta, entao voltam para a lista
            if (o == null && Directory.Exists(SkinDir))
                foreach (var f in Directory.GetFiles(SkinDir, "*.png").Take(MaxSkins))
                {
                    string id = Path.GetFileNameWithoutExtension(f);
                    if (!Regex.IsMatch(id, "^[0-9a-f]{32}$")) continue;
                    try { Skins.Add(new Skin { Id = id, Name = "Skin " + (Skins.Count + 1), Slim = SkinArt.LooksSlim(SkinArt.Load(f)) }); } catch { }
                }
            string act = Json.Str(o, "active");
            if (Skins.Any(s => s.Id == act)) ActiveId = act;
            string pn = Json.Str(o, "pendingName");
            if (ValidName(pn)) PendingName = pn;
            if (ValidName(Json.Str(o, "sentName"))) { sentName = Json.Str(o, "sentName"); sentSig = Json.Str(o, "sentSig"); }
        }

        static void Save()
        {
            lock (saving)
            {
                var list = Skins.ToArray().Select(s => (object)new Dictionary<string, object> { { "id", s.Id }, { "name", s.Name }, { "model", s.Slim ? "slim" : "default" } }).ToArray();
                WriteSafe(FilePath, Json.Pretty(new Dictionary<string, object> { { "pendingName", PendingName ?? "" }, { "active", ActiveId ?? "" }, { "sentName", sentName ?? "" }, { "sentSig", sentSig ?? "" }, { "skins", list } }));
            }
        }

        // grava num arquivo ao lado e so depois troca: se a luz cair no meio, o antigo continua inteiro
        static void WriteSafe(string path, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string tmp = path + ".am-novo";
            File.WriteAllText(tmp, text, Utf8);
            if (File.Exists(path)) { File.SetAttributes(path, FileAttributes.Normal); File.Replace(tmp, path, null); }
            else File.Move(tmp, path);
        }

        // ---------- nome ----------
        public static bool ValidName(string n) { return n != null && Regex.IsMatch(n, "^[A-Za-z0-9_]{3,16}$"); }

        static Dictionary<string, object> FindAccount(Dictionary<string, object> root, out Conta kind)
        {
            kind = Conta.Nenhuma;
            var accs = Json.ObjAt(root, "accounts");
            if (accs == null || accs.Count == 0) return null;
            Dictionary<string, object> a = null;
            foreach (var key in new[] { "selectedAccountUUID", "freeAccountUUID" })
            {
                string id = (Json.Str(root, key) ?? "").Replace("-", "");
                if (id != "") a = accs.Values.Select(Json.Obj).FirstOrDefault(x => x != null && (Json.Str(x, "uuid") ?? "").Replace("-", "") == id);
                if (a != null) break;
            }
            if (a == null) a = accs.Values.Select(Json.Obj).FirstOrDefault(x => x != null);
            if (a == null) return null;
            kind = Json.Str(a, "type") == "free" ? Conta.Livre : Conta.Outra;
            return a;
        }

        static Dictionary<string, object> ReadAccounts()
        {
            try { return File.Exists(Accounts) ? Json.Obj(Json.Parse(File.ReadAllText(Accounts, Encoding.UTF8))) : null; }
            catch { return null; }
        }

        public static string TLauncherName(out Conta kind)
        {
            var a = FindAccount(ReadAccounts(), out kind);
            return a == null ? null : Json.Str(a, "displayName") ?? Json.Str(a, "username");
        }

        // nome que vale para a skin: o que o jogo vai usar
        public static string CurrentName
        {
            get { Conta k; string t = TLauncherName(out k); return k == Conta.Outra ? t : PendingName ?? t; }
        }

        // true = ja esta no TLauncher; false = guardado, entra quando der (TLauncher aberto ou nunca usado)
        public static bool SetName(string name)
        {
            name = (name ?? "").Trim();
            if (!ValidName(name)) throw new UserMessageException("Use de 3 a 16 letras, números ou _ (sem espaço e sem acento).");
            Conta kind;
            TLauncherName(out kind);
            if (kind == Conta.Outra) throw new UserMessageException("Você usa uma conta com login no TLauncher. O nome vem dessa conta e só muda por lá.");
            PendingName = name;
            Save();
            return FlushName();
        }

        public static bool FlushName()
        {
            if (PendingName == null) return true;
            Conta kind;
            var root = ReadAccounts();
            var a = FindAccount(root, out kind);
            if (kind != Conta.Livre) return false;
            string old = Json.Str(a, "username");
            if (old != PendingName || Json.Str(a, "displayName") != PendingName)
            {
                // com o TLauncher aberto ele gravaria o nome antigo por cima ao fechar
                if (Core.Busy()) return false;
                if (!File.Exists(Accounts + ".antes-arranged")) File.Copy(Accounts, Accounts + ".antes-arranged");
                if (Json.Str(a, "userID") == old) a["userID"] = PendingName;
                a["username"] = PendingName;
                a["displayName"] = PendingName;
                WriteSafe(Accounts, Json.Pretty(root));
            }
            PendingName = null;
            Save();
            return true;
        }

        // ---------- skins ----------
        public static Skin Add(string file)
        {
            if (Skins.Count >= MaxSkins) throw new UserMessageException("Já tem " + MaxSkins + " skins guardadas. Apague uma para colocar outra.");
            var fi = new FileInfo(file);
            if (!fi.Exists) throw new UserMessageException("Não achei esse arquivo.");
            const string bad = "Este arquivo não é uma skin do Minecraft.\n\nA skin é uma imagem .png pequena, de 64x64. No site, use o botão de baixar (Download), e não \"salvar imagem\".";
            if (fi.Length > 1024 * 1024) throw new UserMessageException(bad);
            byte[] data = File.ReadAllBytes(file);
            uint[] px;
            try { px = SkinArt.Decode(data); } catch { throw new UserMessageException(bad); }
            if (px == null) throw new UserMessageException(bad);
            string name = Path.GetFileNameWithoutExtension(file).Trim();
            if (name.Length > 24) name = name.Substring(0, 24).Trim();
            var s = new Skin { Id = Guid.NewGuid().ToString("N"), Name = name == "" ? "Skin" : name, Slim = SkinArt.LooksSlim(px) };
            Directory.CreateDirectory(SkinDir);
            File.WriteAllBytes(s.File, data);
            Skins.Add(s);
            ActiveId = s.Id;
            Save();
            return s;
        }

        public static void Remove(Skin s)
        {
            Skins.Remove(s);
            if (ActiveId == s.Id) ActiveId = null;
            Save();
            try { File.Delete(s.File); } catch { }
        }
        public static void Use(Skin s) { ActiveId = s == null ? null : s.Id; Save(); }
        public static void SetSlim(Skin s, bool slim) { s.Slim = slim; Save(); }

        // ---------- servidor do grupo ----------
        // senha deste computador: quem usa um nome primeiro fica dono dele no servidor
        static string Key()
        {
            string f = Path.Combine(Paths.AppDir, "chave-skins.txt");
            try { string k = File.ReadAllText(f).Trim(); if (Regex.IsMatch(k, "^[0-9a-f]{64}$")) return k; } catch (IOException) { }
            var b = new byte[32];
            using (var g = RandomNumberGenerator.Create()) g.GetBytes(b);
            string n = BitConverter.ToString(b).Replace("-", "").ToLowerInvariant();
            WriteSafe(f, n);
            return n;
        }

        // deixa o servidor igual ao que esta aqui. So fala com ele se algo mudou; se falhar, tenta na proxima abertura
        public static string SendError;     // motivo da ultima falha (vai para "Ver detalhes")
        public static Envio Send()
        {
            lock (sync)
            {
                if (Server == null) return Envio.Nada;
                string name = CurrentName;
                var skin = Active;
                bool on = skin != null && ValidName(name);
                try
                {
                    byte[] png = null; string sig = null;
                    if (on)
                    {
                        png = SkinArt.Encode(SkinArt.Load(skin.File));
                        using (var h = SHA256.Create()) sig = Server + "|" + (skin.Slim ? "slim" : "default") + "|" + BitConverter.ToString(h.ComputeHash(png)).Replace("-", "");
                        if (sentSig == sig && sentName == name) return Envio.Enviada;
                    }
                    // trocou de nome ou tirou a skin: solta o nome antigo
                    if (sentName != null && (!on || !string.Equals(sentName, name, StringComparison.OrdinalIgnoreCase)))
                    {
                        int d = Net.Send("DELETE", Server + "/v1/skin/" + sentName, Key(), null);
                        if (d != 200 && d != 403) { SendError = "o servidor respondeu " + d; return Envio.Falhou; }
                        sentName = sentSig = null; Save();
                    }
                    if (!on) return Envio.Nada;
                    int c = Net.Send("PUT", Server + "/v1/skin/" + name + "?model=" + (skin.Slim ? "slim" : "default"), Key(), png);
                    if (c == 403) return Envio.Ocupado;
                    if (c != 200) { SendError = "o servidor respondeu " + c; return Envio.Falhou; }
                    sentName = name; sentSig = sig; Save();
                    return Envio.Enviada;
                }
                catch (Exception ex) { SendError = ex.Message; return Envio.Falhou; }
            }
        }

        // poe a skin em uso em todos os modpacks que tem o mod de skin. Devolve em quantos entrou.
        public static int Apply(IEnumerable<PackInfo> packs)
        {
            int n = 0;
            string name = CurrentName;
            var skin = Active;
            foreach (var p in packs) try { if (ApplyTo(p.Dir, name, skin)) n++; } catch { }
            return n;
        }

        static bool ApplyTo(string dir, string name, Skin skin)
        {
            string mods = Path.Combine(dir, "mods"), data = Path.Combine(dir, "CustomSkinLoader");
            if (!Directory.Exists(mods) || Directory.GetFiles(mods, "CustomSkinLoader*.jar").Length == 0) return false;
            string mine = Path.Combine(data, "ArrangedSkin"), cfg = Path.Combine(data, "CustomSkinLoader.json");
            bool on = skin != null && ValidName(name);

            if (Directory.Exists(mine))
                foreach (var f in Directory.GetFiles(mine, "*.png"))
                    if (!on || !string.Equals(Path.GetFileName(f), name + ".png", StringComparison.OrdinalIgnoreCase)) File.Delete(f);
            if (on)
            {
                Directory.CreateDirectory(mine);
                string dst = Path.Combine(mine, name + ".png");
                byte[] want = File.ReadAllBytes(skin.File);
                if (!File.Exists(dst) || !File.ReadAllBytes(dst).SequenceEqual(want)) File.WriteAllBytes(dst, want);
            }

            // sem o arquivo do mod (ou estragado) nao mexe: Instalar/Reparar poe o certo de volta
            if (!File.Exists(cfg)) return on;
            string text = File.ReadAllText(cfg, Encoding.UTF8);
            var root = Json.Obj(Json.Parse(text));
            if (root == null) return on;
            var list = Json.ArrAt(root, "loadlist").Where(x => Json.Str(Json.Obj(x), "name") != Loader && Json.Str(Json.Obj(x), "name") != LoaderNet).ToList();
            if (Server != null) list.Insert(0, new Dictionary<string, object> { { "name", LoaderNet }, { "type", "CustomSkinAPI" }, { "root", Server + "/s/" } });
            if (on) list.Insert(0, new Dictionary<string, object> { { "name", Loader }, { "type", "Legacy" }, { "checkPNG", false }, { "skin", LoaderSkin }, { "model", skin.Slim ? "slim" : "default" } });
            root["loadlist"] = list.ToArray();
            string now = Json.Pretty(root);
            if (now != text) WriteSafe(cfg, now);
            return on;
        }
    }
}
