// Arranged Mods - servidor das skins (Cloudflare Worker + D1).
//   GET    /s/<nome>.json        perfil no formato CustomSkinAPI (lido pelo mod CustomSkinLoader)
//   GET    /s/textures/<hash>    a imagem
//   PUT    /v1/skin/<nome>?model=default|slim    guarda (cabecalho X-Chave, corpo = png)
//   DELETE /v1/skin/<nome>       apaga e solta o nome
// O primeiro PC a usar um nome fica dono dele: so a chave dele (guardamos apenas o hash) troca ou apaga.
const MAX = 32 * 1024, POR_DIA = 15, TOTAL = 5000;
const NOME = /^[A-Za-z0-9_]{3,16}$/, CHAVE = /^[0-9a-f]{64}$/;

const hex = async d => [...new Uint8Array(await crypto.subtle.digest("SHA-256", typeof d === "string" ? new TextEncoder().encode(d) : d))].map(b => b.toString(16).padStart(2, "0")).join("");
const json = (o, status = 200, cache = "no-store") => new Response(JSON.stringify(o), { status, headers: { "content-type": "application/json", "cache-control": cache, "x-content-type-options": "nosniff" } });
const erro = (status, erro) => json({ erro }, status);

// so aceita png de 64x64 sem nada fora do lugar no cabecalho
function skinValida(b) {
  const sig = [137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13, 73, 72, 68, 82];
  if (b.length < 60 || b.length > MAX || !sig.every((v, i) => b[i] === v)) return false;
  const v = new DataView(b.buffer, b.byteOffset);
  return v.getUint32(16) === 64 && v.getUint32(20) === 64;
}

// nomes novos por dia e por conexao; o endereco vira um hash com sal que some no dia seguinte
async function passouDoLimite(db, ip) {
  const dia = new Date().toISOString().slice(0, 10);
  await db.prepare("DELETE FROM limite WHERE dia <> ?").bind(dia).run();
  await db.prepare("INSERT INTO limite (dia, quem, n) SELECT ?, 'sal:' || hex(randomblob(16)), -1 WHERE NOT EXISTS (SELECT 1 FROM limite WHERE n = -1)").bind(dia).run();
  const sal = await db.prepare("SELECT quem FROM limite WHERE n = -1 ORDER BY quem LIMIT 1").first();
  const quem = await hex(sal.quem + ip);
  const r = await db.prepare("INSERT INTO limite (dia, quem, n) VALUES (?, ?, 1) ON CONFLICT (dia, quem) DO UPDATE SET n = n + 1 RETURNING n").bind(dia, quem).first();
  return r.n > POR_DIA;
}

export default {
  async fetch(req, env) {
    try { return await tratar(req, env.DB); }
    catch (e) { console.error(e); return erro(500, "falha no servidor"); }
  }
};

async function tratar(req, db) {
  const u = new URL(req.url), ler = req.method === "GET" || req.method === "HEAD";
  let m;
  if (ler && (m = u.pathname.match(/^\/s\/textures\/([0-9a-f]{64})$/))) {
    const r = await db.prepare("SELECT png FROM skins WHERE hash = ? LIMIT 1").bind(m[1]).first();
    if (!r) return erro(404, "nao tem");
    return new Response(Uint8Array.from(atob(r.png), c => c.charCodeAt(0)), { headers: { "content-type": "image/png", "cache-control": "public, max-age=31536000, immutable", "x-content-type-options": "nosniff" } });
  }
  if (ler && (m = u.pathname.match(/^\/s\/([^/]+)\.json$/)) && NOME.test(m[1])) {
    const r = await db.prepare("SELECT nome, hash, model FROM skins WHERE id = ?").bind(m[1].toLowerCase()).first();
    return r ? json({ username: r.nome, skins: { [r.model]: r.hash } }, 200, "public, max-age=20") : erro(404, "nao tem");
  }
  if ((req.method === "PUT" || req.method === "DELETE") && (m = u.pathname.match(/^\/v1\/skin\/([^/]+)$/))) {
    if (!NOME.test(m[1])) return erro(400, "nome invalido");
    const id = m[1].toLowerCase(), chave = req.headers.get("x-chave") || "";
    if (!CHAVE.test(chave)) return erro(401, "sem chave");
    const dono = await hex(chave);
    const atual = await db.prepare("SELECT dono FROM skins WHERE id = ?").bind(id).first();
    if (atual && atual.dono !== dono) return erro(403, "nome com dono");
    if (req.method === "DELETE") {
      await db.prepare("DELETE FROM skins WHERE id = ? AND dono = ?").bind(id, dono).run();
      return json({ ok: true });
    }
    const model = u.searchParams.get("model");
    if (model !== "default" && model !== "slim") return erro(400, "modelo invalido");
    if (Number(req.headers.get("content-length") || 0) > MAX) return erro(413, "grande demais");
    const png = new Uint8Array(await req.arrayBuffer());
    if (!skinValida(png)) return erro(400, "nao e uma skin");
    if (!atual) {
      if (await passouDoLimite(db, req.headers.get("cf-connecting-ip") || "")) return erro(429, "muitos nomes hoje");
      if ((await db.prepare("SELECT count(*) AS n FROM skins").first()).n >= TOTAL) return erro(507, "cheio");
    }
    const hash = await hex(png);
    // o WHERE decide na propria gravacao: dois PCs ao mesmo tempo nao ficam donos do mesmo nome
    const r = await db.prepare("INSERT INTO skins (id, nome, dono, model, hash, png, quando) VALUES (?, ?, ?, ?, ?, ?, ?) ON CONFLICT (id) DO UPDATE SET nome = excluded.nome, model = excluded.model, hash = excluded.hash, png = excluded.png, quando = excluded.quando WHERE skins.dono = excluded.dono")
      .bind(id, m[1], dono, model, hash, btoa(String.fromCharCode(...png)), new Date().toISOString().slice(0, 10)).run();
    return r.meta.changes ? json({ ok: true, hash }) : erro(403, "nome com dono");
  }
  if (ler && u.pathname === "/") return new Response("Arranged Mods: servidor de skins do grupo.\n", { headers: { "content-type": "text/plain; charset=utf-8" } });
  return erro(404, "nao tem");
}
