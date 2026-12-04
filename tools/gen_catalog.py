"""Gera docs/catalogo.json (a "lista oficial" que o Arranged Mods le).

Uso: python -I tools/gen_catalog.py <pasta .minecraft com o pack instalado>
Os hashes dos mods extras e das bibliotecas do Fabric sao calculados a partir
dos arquivos ja instalados e conferidos nessa pasta.
Para soltar uma atualizacao para todo mundo: mude os dados em data/ e aumente
REVISION (ou APP_VERSION, quando o programa mudar).
"""
import hashlib, json, os, sys

APP_VERSION = "1.0.2"
REVISION = 2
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
    "app": {"version": APP_VERSION, "download": SITE},
    "packs": [
        {
            "id": "cobbleverse",
            "name": "Cobbleverse",
            "revision": REVISION,
            "description": "PokÃ©mon no Minecraft (Cobblemon), com ginÃ¡sios, lendÃ¡rios e regiÃµes. "
                           "VersÃ£o do grupo: COBBLEVERSE 1.8.1 + Ã¡rvore inteira, minerar veio, colheita, "
                           "construÃ§Ã£o, chat de voz e estruturas novas.",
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

out = os.path.join(root, "docs", "catalogo.json")
with open(out, "w", encoding="utf-8", newline="\n") as f:
    json.dump(catalog, f, ensure_ascii=False, indent=1)
print(out, os.path.getsize(out), "bytes,", len(extras), "extras,", len(libs), "libs,", len(keys), "teclas")
