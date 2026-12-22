"""Compila o mod do guia so com o que ja existe no PC de quem tem o Prominence instalado (nada e baixado).
uso: python -I -X utf8 mod-guia/build.py <pasta temporaria> [pasta do jogo]     -> data/prominence/ajustes/06-guia/mods/arranged-guide.jar"""
import glob, os, shutil, subprocess, sys, zipfile
here = os.path.dirname(os.path.abspath(__file__)); root = os.path.dirname(here)
app = os.environ["APPDATA"]; tmp = os.path.abspath(sys.argv[1]); os.makedirs(tmp, exist_ok=True)
game = sys.argv[2] if len(sys.argv) > 2 else os.path.join(app, ".minecraft-modpacks", "prominence")
mc = os.path.join(app, ".minecraft"); lib = os.path.join(mc, "libraries")
java = os.path.join(mc, "runtime", "java-runtime-gamma", "windows", "java-runtime-gamma", "bin", "java.exe")
one = lambda *p: sorted(glob.glob(os.path.join(*p)))[-1]
loader = one(lib, "net/fabricmc/fabric-loader/0.19.5/*.jar")
asm = [one(lib, f"org/ow2/asm/{n}/9.*/*.jar") for n in ("asm", "asm-commons", "asm-tree", "asm-util", "asm-analysis")]
yarn = one(game, "stackdeobf_mappings", "yarn_1.20.1*.gz"); client = one(game, ".fabric/remappedJars/minecraft-1.20.1-*/client-intermediary.jar")
libs = [p for p in glob.glob(lib + "/**/*.jar", recursive=True) if any(x in p.replace("\\", "/") for x in ("/com/mojang/", "/gson/", "/slf4j-api/", "/joml/", "/lwjgl-glfw/", "/lwjgl/", "/log4j-api/", "/it/unimi/", "/netty-buffer/", "/guava/"))]
J = lambda *a: subprocess.run([java, *a], check=True)
javac = lambda cp, out, src: J("-m", "jdk.compiler/com.sun.tools.javac.Main", "-encoding", "UTF-8", "-nowarn", "-proc:none", "-g", "-cp", ";".join(cp), "-d", out, *src)
j = lambda *p: os.path.join(tmp, *p)

if not os.path.exists(j("tool", "Remap.class")) or os.path.getmtime(j("tool", "Remap.class")) < os.path.getmtime(os.path.join(here, "tools", "Remap.java")):
    os.makedirs(j("tool"), exist_ok=True); javac([loader, *asm], j("tool"), [os.path.join(here, "tools", "Remap.java")])
remap = lambda way, cp, *io: J("-cp", ";".join([j("tool"), loader, *asm]), "Remap", yarn, way, ";".join(cp), *io)

need = {"mc.jar": client, "emi.jar": one(game, "mods", "emi-1*.jar")}
if not os.path.exists(j("named", "ok")):
    os.makedirs(j("named"), exist_ok=True); os.makedirs(j("fapi"), exist_ok=True)
    z = zipfile.ZipFile(one(game, "mods", "fabric-api-*.jar"))
    for n in z.namelist():
        if n.startswith("META-INF/jars/") and any(k in n for k in ("api-base", "key-binding", "lifecycle-events-v1", "rendering-v1", "screen-api", "resource-loader", "networking-api-v1")) and "data-attachment" not in n:
            b = n.split("/")[-1]; open(j("fapi", b), "wb").write(z.read(n)); need["f-" + b] = j("fapi", b)
    remap("paraNamed", libs, *[f"{v}={j('named', k)}" for k, v in need.items()]); open(j("named", "ok"), "w").close()
named = glob.glob(j("named", "*.jar"))

shutil.rmtree(j("cls"), ignore_errors=True); os.makedirs(j("cls"))
javac(named + libs + [loader], j("cls"), glob.glob(here + "/src/**/*.java", recursive=True))
raw = j("raw.jar")
with zipfile.ZipFile(raw, "w", zipfile.ZIP_DEFLATED) as z:
    for a, _, fs in os.walk(j("cls")):
        for f in fs: z.write(os.path.join(a, f), os.path.relpath(os.path.join(a, f), j("cls")))
remap("paraJogo", named + libs, f"{raw}={j('done.jar')}")
# junta codigo + recursos num jar sempre igual (mesma entrada, mesmo sha)
items = {}
with zipfile.ZipFile(j("done.jar")) as z:
    for n in z.namelist():
        if n.endswith(".class"): items[n] = z.read(n)
for a, _, fs in os.walk(os.path.join(here, "resources")):
    for f in fs: items[os.path.relpath(os.path.join(a, f), os.path.join(here, "resources")).replace("\\", "/")] = open(os.path.join(a, f), "rb").read()
out = os.path.join(root, "data", "prominence", "ajustes", "06-guia", "mods", "arranged-guide.jar"); os.makedirs(os.path.dirname(out), exist_ok=True)
with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED) as z:
    for n in sorted(items):
        i = zipfile.ZipInfo(n, (1980, 1, 1, 0, 0, 0)); i.compress_type = zipfile.ZIP_DEFLATED; z.writestr(i, items[n])
print("ok", out, os.path.getsize(out) // 1024, "KB")
