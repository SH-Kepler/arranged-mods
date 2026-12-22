# Arranged Mods

Programa para Windows que instala e troca os modpacks do grupo no TLauncher com um clique,
garantindo que todo mundo tenha exatamente a mesma versão.

Site: https://sh-kepler.github.io/arranged-mods/

## Como funciona

- `docs/catalogo.json` é a **lista oficial**: quais modpacks existem, de onde vem cada mod e o hash
  (SHA-512/SHA-1) de cada arquivo. O programa lê essa lista do site toda vez que abre.
- Os mods **não** ficam neste repositório: são baixados das páginas oficiais no Modrinth (ou no servidor de arquivos do CurseForge, para mods que só existem lá)
  (`cdn.modrinth.com`) e conferidos pelo hash.
- Cada modpack fica numa pasta própria. O Cobbleverse usa `%APPDATA%\.minecraft`; os outros
  ficam em `%APPDATA%\.minecraft-modpacks\<nome>`, com atalhos (junctions) para
  `assets`, `libraries`, `versions` e `runtime`. Trocar de modpack só muda
  `minecraft.gamedir` e `login.version.game` no arquivo de configuração do TLauncher.

## Atualizar o modpack do grupo

1. Mude os dados em `data/cobbleverse/` (por exemplo, adicione uma linha em `extras.txt`).
2. Instale o resultado na sua própria `.minecraft` e confira se o jogo abre.
3. Aumente `REVISION` em `tools/gen_catalog.py` e rode:
   `python -I tools/gen_catalog.py "%APPDATA%\.minecraft"`
4. Publique (`git commit` + `git push`). Na próxima vez que cada pessoa abrir o programa, aparece **Atualizar**.

## Ajustes do grupo (liga/desliga)

Mudanças nossas dentro de um modpack (tradução, guia...) ficam em `data/<id>/ajustes/NN-nome.json`,
uma por arquivo. Cada uma vira um pacote de recursos próprio (`resourcepacks/Arranged-...`), sem mexer
nos arquivos do pack. Para desligar, `"ativo": false`; mudou o conteúdo, aumente `"versao"`. Rode o
`gen_catalog.py` e publique: aparece **Atualizar** para todo mundo. Detalhes no `LEIA-ME.md` da pasta.
Um ajuste sem `"pacote"` é um mod nosso (hoje só o guia do Prominence, tecla L): o zip dele leva `mods/arranged-*.jar`.
O código e o conteúdo do guia ficam em [mod-guia/](mod-guia/LEIA-ME.md).

## Nova versão do programa

1. Mude `AppVersion` em `src/Core.cs` e `APP_VERSION` em `tools/gen_catalog.py`.
2. Compile: `powershell -ExecutionPolicy Bypass -File tools\build.ps1` (usa o compilador que já vem no Windows).
3. Só depois de compilar, rode o `gen_catalog.py` (ele guarda o sha512 do `.exe`).
4. Crie o release `v<versão>` no GitHub com esse mesmo `dist\ArrangedMods.exe` e publique o novo `catalogo.json`.

O `.exe` é instalador e programa ao mesmo tempo (`src/Setup.cs`): fora de `%LOCALAPPDATA%\Programs\Arranged Mods`
ele se instala; dentro, é o programa, e se atualiza sozinho pelo aviso de versão nova.

## Teste sem mexer no jogo de verdade

```
set AM_ROOT=C:\pasta\de\teste        (faz o papel de %APPDATA%)
set AM_CATALOG=docs\catalogo.json
set AM_CMD=list;install|cobbleverse;props
dist\test\ArrangedMods-teste.exe
```

Projeto entre amigos, sem fins lucrativos. Não é afiliado à Mojang, à Microsoft, ao TLauncher nem aos autores dos mods.
