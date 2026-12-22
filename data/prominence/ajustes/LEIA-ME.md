# Ajustes do grupo no Prominence II

Cada arquivo `.json` desta pasta é uma mudança nossa no modpack (tradução, guia, etc.).
Eles não mexem nos arquivos do pack: cada um vira um pacote de recursos próprio
(`resourcepacks/Arranged-...`) que o programa cria, liga e apaga sozinho.

- **Desligar/ligar:** mude `"ativo"` para `false`/`true`, rode o `gen_catalog.py` e publique.
  Na próxima vez que abrirem o programa aparece **Atualizar**; ao atualizar o pacote some (ou volta).
- **Mudou o conteúdo de um ajuste:** aumente `"versao"` (também faz aparecer **Atualizar**).
- **Ordem:** o número no começo do nome do arquivo. O último ganha quando dois mudam a mesma frase.

Campos: `id`, `nome`, `descricao`, `ativo`, `versao`, `pacote` (pasta, começa com `Arranged-`),
`idioma` (aplicado só quando o ajuste é ligado), `juntarTraducoes`, `arquivos` (`[{path, content}]`
dentro do pacote, ex.: `assets/simplyswords/lang/pt_br.json`), `pasta` (subpasta daqui cujos arquivos
entram no pacote; é o jeito mais fácil de guardar traduções).

| Arquivo | O que faz | Ligado |
|---|---|---|
| 01-traducao-base.json | Jogo em PT-BR + junta as 37 traduções que vêm no pack | sim |
| 02-traducao-rpg.json (+ pasta 02-traducao-rpg/) | Nossa tradução: armas, talentos, classes, magias, Prominence (6.939 frases) | sim |
| 03-traducao-missoes.json (+ pasta) | Livro de missões (FTB Quests) inteiro em PT-BR (3.751 textos) | sim |
| 04-traducao-geral.json (+ pasta) | Resto dos mods: blocos, trens, mapas, máquinas, Botania, árvore de talentos etc. (24.603 frases) | sim |
| 05-traducao-livros.json (+ pasta) | Livros-guia dentro do jogo (Botania, Enchanted, MI, Croptopia, Ad Astra…) | sim |
| 06-guia.json (+ pasta) | O guia do grupo: mod nosso com escolha de classe e caminho passo a passo (tecla L) | sim |
