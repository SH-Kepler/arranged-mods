package arranged.guide;

import com.google.gson.Gson;
import com.google.gson.reflect.TypeToken;
import net.fabricmc.loader.api.FabricLoader;
import net.minecraft.entity.player.PlayerEntity;
import net.minecraft.item.Item;
import net.minecraft.item.ItemStack;
import net.minecraft.registry.Registries;
import net.minecraft.registry.RegistryKeys;
import net.minecraft.registry.tag.TagKey;
import net.minecraft.util.Identifier;

import java.io.Reader;
import java.nio.file.*;
import java.util.*;
import java.util.stream.Collectors;
import java.util.stream.Stream;

/** Conteudo do guia: lido dos .json em assets/arranged_guide/guia (classes, etapas comuns e dicas). */
public class Guide {
    public static class Concluir { public String tipo = "manual"; public List<String> qualquer = List.of(); public int qtd = 1; public String id = ""; public int valor; }
    public static class Passo { public String id, titulo, texto, dica; public List<String> itens = List.of(); public Concluir concluir = new Concluir(); public transient String chave; }
    public static class Etapa { public String usar, id, titulo, intro; public List<Passo> passos = List.of(); }
    public static class Arma { public String item, como; }
    public static class Fase { public String fase; public List<Arma> itens = List.of(); }
    public static class Texto { public String titulo, nome, item, texto; public String titulo() { return titulo != null ? titulo : nome; } }
    public static class Classe {
        public String id, nome, nome_en, grupo, icone, resumo, como_joga; public int dificuldade = 1, ordem;
        public List<String> fortes = List.of(), fracos = List.of(), atributos = List.of();
        public List<Etapa> etapas = new ArrayList<>(); public List<Fase> armas = List.of(), armaduras = List.of();
        public List<Texto> magias = List.of(), talentos = List.of();
        public List<Passo> passos() { return etapas.stream().flatMap(e -> e.passos.stream()).collect(Collectors.toList()); }
    }

    public static final LinkedHashMap<String, String> GRUPOS = new LinkedHashMap<>();
    static {
        GRUPOS.put("corpo", "Corpo a corpo"); GRUPOS.put("tanque", "Tanque"); GRUPOS.put("distancia", "Longa distância");
        GRUPOS.put("magia", "Magia"); GRUPOS.put("lamina_magica", "Lâmina mágica"); GRUPOS.put("suporte", "Suporte");
    }
    public static final Map<String, Classe> CLASSES = new LinkedHashMap<>();
    public static List<Texto> dicas = List.of();

    public static void load() {
        Path root = FabricLoader.getInstance().getModContainer("arranged_guide").orElseThrow().findPath("assets/arranged_guide/guia").orElse(null);
        if (root == null) return;
        Gson g = new Gson();
        Map<String, Etapa> comum = new HashMap<>();
        for (Path p : json(root.resolve("comum"))) {
            if (p.getFileName().toString().equals("dicas.json")) { List<Texto> l = read(g, p, new TypeToken<List<Texto>>() { }.getType()); if (l != null) dicas = l; continue; }
            Etapa e = read(g, p, Etapa.class);
            if (e != null) { for (Passo s : e.passos) s.chave = "comum/" + e.id + "/" + s.id; comum.put(e.id, e); }
        }
        // etapa comum que nenhuma classe usa como etapa: aparece no fim da aba Dicas
        if (comum.containsKey("artefato")) {
            List<Texto> l = new ArrayList<>(dicas);
            for (Passo s : comum.get("artefato").passos) { Texto t = new Texto(); t.titulo = s.titulo; t.texto = s.texto; if (s.itens != null && !s.itens.isEmpty()) t.item = s.itens.get(0); l.add(t); }
            dicas = l;
        }
        List<Classe> all = new ArrayList<>();
        for (Path p : json(root.resolve("classes"))) {
            Classe c = read(g, p, Classe.class);
            if (c == null) continue;
            List<Etapa> es = new ArrayList<>();
            for (Etapa e : c.etapas) {
                if (e.usar != null) { if (comum.containsKey(e.usar)) es.add(comum.get(e.usar)); continue; }
                for (Passo s : e.passos) s.chave = c.id + "/" + e.id + "/" + s.id;
                es.add(e);
            }
            c.etapas = es;
            all.add(c);
        }
        List<String> gs = new ArrayList<>(GRUPOS.keySet());
        all.sort(Comparator.<Classe>comparingInt(c -> gs.indexOf(c.grupo)).thenComparingInt(c -> c.ordem).thenComparing(c -> c.nome));
        for (Classe c : all) CLASSES.put(c.id, c);
    }

    private static List<Path> json(Path dir) {
        if (!Files.isDirectory(dir)) return List.of();
        try (Stream<Path> s = Files.list(dir)) { return s.filter(p -> p.toString().endsWith(".json")).sorted().collect(Collectors.toList()); }
        catch (Exception e) { return List.of(); }
    }
    private static <T> T read(Gson g, Path p, java.lang.reflect.Type t) {
        try (Reader r = Files.newBufferedReader(p)) { return g.fromJson(r, t); }
        catch (Exception e) { GuideMod.LOG.error("Guia: arquivo com problema: " + p, e); return null; }
    }

    // ---------- itens ----------
    private static final Map<String, ItemStack> STACKS = new HashMap<>();
    /** vazio se o mod do item nao estiver instalado */
    public static ItemStack stack(String id) {
        return STACKS.computeIfAbsent(id == null ? "" : id, k -> {
            Identifier i = Identifier.tryParse(k);
            return i == null || k.isEmpty() ? ItemStack.EMPTY : Registries.ITEM.getOrEmpty(i).map(ItemStack::new).orElse(ItemStack.EMPTY);
        });
    }
    public static int count(PlayerEntity p, String id) {
        int n = 0;
        TagKey<Item> tag = id.startsWith("#") ? TagKey.of(RegistryKeys.ITEM, new Identifier(id.substring(1))) : null;
        Item it = tag == null ? stack(id).getItem() : null;
        if (tag == null && stack(id).isEmpty()) return 0;
        for (int i = 0; i < p.getInventory().size(); i++) {
            ItemStack s = p.getInventory().getStack(i);
            if (!s.isEmpty() && (tag != null ? s.isIn(tag) : s.isOf(it))) n += s.getCount();
        }
        return n;
    }
    /** quanto a pessoa ja tem do que o passo pede */
    public static int have(PlayerEntity p, Concluir c) { int n = 0; for (String id : c.qualquer) n += count(p, id); return n; }
    public static boolean met(PlayerEntity p, Concluir c) {
        switch (c.tipo) {
            case "item": return have(p, c) >= Math.max(1, c.qtd);
            case "dimensao": return p.getWorld().getRegistryKey().getValue().toString().equals(c.id);
            case "nivel": return p.experienceLevel >= c.valor;
            default: return false;
        }
    }
}
