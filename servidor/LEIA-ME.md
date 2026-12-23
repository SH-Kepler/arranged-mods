# Servidor de skins do grupo

Guarda a skin de cada nome para os amigos se verem no jogo. Roda no Cloudflare (Worker + banco D1, plano gratuito).

- `worker.js`: o servidor. `schema.sql`: as tabelas. `wrangler.toml`: configuração de publicação.
- `node teste.mjs`: testes, sem instalar nada. `node local.mjs 8791`: servidor de teste no próprio PC.
- O programa descobre o endereço pelo campo `skinServer` do `catalogo.json`.

**O que fica guardado:** nome, skin (só os pontos da imagem), modelo do braço, data e o hash da chave do PC. O endereço de internet não é guardado; para limitar nomes novos por dia usamos um código embaralhado que é apagado no dia seguinte, quando alguém registra outro nome.

**Alguém formatou o PC e perdeu a chave** (o programa diz que o nome já tem dono): solte o nome com
`npx wrangler d1 execute arranged-skins --remote --command "DELETE FROM skins WHERE id = 'nome_em_minusculas'"`
