# Mod do guia (tecla L)

Mod Fabric 1.20.1 só do lado do jogador: funciona em qualquer mundo ou servidor.

- **Conteúdo**: `resources/assets/arranged_guide/guia/`. Uma classe por arquivo em `classes/`, etapas usadas por várias classes em
  `comum/` e as dicas gerais em `comum/dicas.json`. Para corrigir um texto basta mudar o .json; não precisa mexer no código.
- **Código**: `src/arranged/guide/`.
- **Compilar**: `python -I -X utf8 mod-guia/build.py <pasta temporária>`. Usa o Java e os arquivos do Prominence já instalado,
  não baixa nada. O .jar sai em `data/prominence/ajustes/06-guia/mods/`.
- **Publicar**: compile, aumente `"versao"` em `data/prominence/ajustes/06-guia.json`, rode o `gen_catalog.py` e publique.
- **Testar**: abrir o jogo com `-Darranged.guide.demo=1` percorre as telas sozinho, tira prints em `screenshots/` e fecha.

O progresso de cada pessoa fica em `config/arranged-guide.json`, separado por mundo ou servidor.
