"""Gera docs/catalogo.json (a "lista oficial" que o Arranged Mods le).

Uso: python -I tools/gen_catalog.py <pasta .minecraft com o pack instalado>
Os hashes dos mods extras e das bibliotecas do Fabric sao calculados a partir
dos arquivos ja instalados e conferidos nessa pasta.
Para soltar uma atualizacao para todo mundo: mude os dados em data/ e aumente
REVISION (ou APP_VERSION, quando o programa mudar).
"""
import zipfile
import hashlib, json, os, sys

APP_VERSION = "1.2.1"
REVISION = 3
SITE = "https://sh-kepler.github.io/arranged-mods/"

root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
mc = sys.argv[1]
data = os.path.join(root, "data", "cobbleverse")


def h(path, algo):
    return hashlib.new(algo, open(path, "rb").read()).hexdigest()


extras = []
for line in open(os.path.join(data, "extras.txt"), encoding="utf-8"):
    if not line.strip():
        continue
    fn, url = line.strip().split("|")
    assert url.startswith("https://cdn.modrinth.com/"), url
    extras.append({"file": fn, "url": url, "sha512": h(os.path.join(mc, "mods", fn), "sha512")})

libs = []
for name in json.load(open(os.path.join(data, "fabric-libs.json"))):
    g, a, v = name.split(":")
    rel = "/".join(g.split(".") + [a, v, f"{a}-{v}.jar"])
    libs.append({"name": name, "path": rel, "sha1": h(os.path.join(mc, "libraries", *rel.split("/")), "sha1")})

keys = {}
for line in open(os.path.join(data, "keys.txt"), encoding="utf-8"):
    if line.strip():
        k, v = line.strip().split(":", 1)
        keys[k] = v

catalog = {
    "format": 2,
    # servidor das skins do grupo (pasta servidor/)
    "skinServer": "https://arranged-skins.arranged-mods.workers.dev",
    # exe + sha512: o programa instalado se atualiza sozinho (compile ANTES de gerar o catalogo e suba esse mesmo .exe)
    "app": {"version": APP_VERSION, "download": SITE,
            "exe": f"https://github.com/SH-Kepler/arranged-mods/releases/download/v{APP_VERSION}/ArrangedMods.exe",
            "sha512": h(os.path.join(root, "dist", "ArrangedMods.exe"), "sha512")},
    "packs": [
        {
            "id": "cobbleverse",
            "name": "Cobbleverse",
            "revision": REVISION,
            "description": "Pokémon no Minecraft (Cobblemon), com ginásios, lendários e regiões. "
                           "Versão do grupo: COBBLEVERSE 1.8.1 + árvore inteira, minerar veio, colheita, "
                           "construção e estruturas novas.",
            "folder": "main",
            "marker": "cobbleverse-instalador.txt",
            "baseVersion": "Fabric 1.21.1",
            "versionName": "Cobbleverse 1.21.1",
            "mrpack": {
                "url": "https://cdn.modrinth.com/data/Jkb29YJU/versions/3H4vNHWe/COBBLEVERSE%201.8.1.mrpack",
                "sha1": "f12b68dc82e2552015ad2a7c6aac6abc4f7c7ddf",
                "sizeMB": 230,
            },
            "extraMods": extras,
            "removeMods": ["tl_skin_cape*.jar"],
            "patches": ["c2me-java21"],
            "files": [
                {"path": "config/carryon-common.json",
                 "content": open(os.path.join(data, "carryon-common.json"), encoding="utf-8").read()},
            ],
            "keys": keys,
            "keysFile": "config/defaultoptions/keybindings.txt",
            "defaultOptions": "config/defaultoptions/options.txt",
            "loader": {"repo": "https://maven.fabricmc.net/", "libraries": libs},
        }
    ],
}

def por_ajustes(entry, d):
    # ajustes do grupo (liga/desliga): data/<id>/ajustes/NN-nome.json, na ordem do nome
    aj = os.path.join(root, "data", d, "ajustes")
    if os.path.isdir(aj):
        entry["ajustes"] = [json.load(open(os.path.join(aj, f), encoding="utf-8")) for f in sorted(os.listdir(aj)) if f.endswith(".json")]
        for a in entry["ajustes"]:
            # "pasta": os arquivos do ajuste ficam em data/<id>/ajustes/<pasta>/ e viram um .zip no site
            # (docs/ajustes/). config/... vai para a pasta config do jogo, mods/arranged-*.jar para a pasta mods, patchouli_books/ para os livros do pack;
            # o resto, para o pacote de recursos.
            if a.get("pasta"):
                base = os.path.join(aj, a.pop("pasta"))
                zname = "%s-%s.zip" % (d, a["id"])
                os.makedirs(os.path.join(root, "docs", "ajustes"), exist_ok=True)
                zpath = os.path.join(root, "docs", "ajustes", zname)
                entries = []
                for dp, _, fs in os.walk(base):
                    for f in fs:
                        full = os.path.join(dp, f)
                        rel = os.path.relpath(full, base).replace(os.sep, "/")
                        data = open(full, "rb").read()
                        if rel.endswith(".json"):
                            data = json.dumps(json.loads(data.decode("utf-8")), ensure_ascii=False, separators=(",", ":"), sort_keys=not rel.startswith("config/")).encode("utf-8")
                        entries.append((rel if rel.startswith(("config/", "mods/", "patchouli_books/")) else "pacote/" + rel, data))
                with zipfile.ZipFile(zpath, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as z:
                    for name, data in sorted(entries):
                        zi = zipfile.ZipInfo(name, date_time=(1980, 1, 1, 0, 0, 0)); zi.compress_type = zipfile.ZIP_DEFLATED
                        z.writestr(zi, data)
                a["zip"] = {"url": SITE + "ajustes/" + zname, "sha512": hashlib.sha512(open(zpath, "rb").read()).hexdigest()}
            assert a["id"] and isinstance(a["ativo"], bool) and a.get("pacote", "Arranged-").startswith("Arranged-"), (d, a.get("id"))

# outros modpacks do grupo: entradas prontas em data/<id>/entry.json
for d in sorted(os.listdir(os.path.join(root, "data"))):
    e = os.path.join(root, "data", d, "entry.json")
    if not os.path.exists(e):
        continue
    entry = json.load(open(e, encoding="utf-8"))
    assert entry["folder"] != "main" and entry["id"] == d, d
    assert entry["mrpack"]["url"].startswith("https://cdn.modrinth.com/"), d
    assert all(x["url"].startswith(("https://cdn.modrinth.com/", "https://mediafilez.forgecdn.net/")) and x.get("folder", "mods") in ("mods", "resourcepacks") and len(x["sha512"]) == 128 for x in entry.get("extraMods", [])), d
    assert entry["loader"]["repo"] == "https://maven.fabricmc.net/", d
    catalog["packs"].append(entry)

for pk in catalog["packs"]:
    por_ajustes(pk, pk["id"])

# mods do grupo em TODOS os packs: skin do TLauncher (o TLauncher so mostra skin nas versoes dele)
SKIN_MOD = {"file": "CustomSkinLoader_Universal-15.1.jar",
            "url": "https://cdn.modrinth.com/data/idMHQ4n2/versions/yyYvYfZI/CustomSkinLoader_Universal-15.1.jar",
            "sha512": "1c3ee525200d3dff69b19d4667f0c40155d0a8eedcfed4749ec8883fcf169bcf1123942a87ca73ecf46002fded35ec653bb902b0d3900c42f4eab0323793daf2"}
SKIN_CFG = {"path": "CustomSkinLoader/CustomSkinLoader.json",
            "content": json.dumps({"version": "15.1", "buildNumber": 0,
                                   "loadlist": [{"name": "TLauncher"}, {"name": "Mojang"}]}, indent=2) + "\n"}
for pk in catalog["packs"]:
    pk["extraMods"] = [x for x in pk["extraMods"] if not x["file"].lower().startswith("customskinloader")] + [SKIN_MOD]
    pk["files"] = [f for f in pk["files"] if f["path"] != SKIN_CFG["path"]] + [SKIN_CFG]

out = os.path.join(root, "docs", "catalogo.json")
with open(out, "w", encoding="utf-8", newline="\n") as f:
    json.dump(catalog, f, ensure_ascii=False, indent=1)
print(out, os.path.getsize(out), "bytes,", len(extras), "extras,", len(libs), "libs,", len(keys), "teclas")
