// servidor de teste no proprio PC (Node 22+): imita o banco D1 com o sqlite do Node.  node local.mjs [porta]
import { createServer } from "node:http"; import { DatabaseSync } from "node:sqlite"; import { readFileSync } from "node:fs";
import worker from "./worker.js";
export function banco() {
  const d = new DatabaseSync(":memory:"); d.exec(readFileSync(new URL("schema.sql", import.meta.url), "utf8"));
  const p = (q, a = []) => ({ bind: (...x) => p(q, x), first: async () => d.prepare(q).get(...a) ?? null, run: async () => ({ meta: { changes: Number(d.prepare(q).run(...a).changes) } }) });
  return { prepare: q => p(q) };
}
export const abrir = porta => new Promise(ok => { const env = { DB: banco() };
  const s = createServer(async (q, r) => { const b = []; for await (const c of q) b.push(c);
    const x = await worker.fetch(new Request("http://localhost" + q.url, { method: q.method, headers: { ...q.headers, "cf-connecting-ip": "1.2.3.4" }, body: b.length && q.method !== "GET" ? Buffer.concat(b) : undefined }), env);
    console.log(q.method, q.url, x.status); r.writeHead(x.status, Object.fromEntries(x.headers)); r.end(Buffer.from(await x.arrayBuffer())); }).listen(porta, "127.0.0.1", () => ok(s)); });
if (process.argv[2]) await abrir(+process.argv[2]);
