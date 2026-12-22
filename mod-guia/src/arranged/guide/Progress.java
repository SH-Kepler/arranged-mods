package arranged.guide;

import com.google.gson.*;
import com.google.gson.reflect.TypeToken;
import net.fabricmc.loader.api.FabricLoader;
import net.minecraft.client.MinecraftClient;
import net.minecraft.util.WorldSavePath;

import java.nio.file.*;
import java.util.*;

/** O que a pessoa escolheu e ja fez, separado por mundo ou servidor (config/arranged-guide.json). */
public class Progress {
    public String classe;
    public boolean hud = true, visto;
    public Set<String> feitos = new LinkedHashSet<>();

    private static final Path FILE = FabricLoader.getInstance().getConfigDir().resolve("arranged-guide.json");
    private static final Gson G = new GsonBuilder().setPrettyPrinting().create();
    private static Map<String, Progress> all;
    public static Progress now;

    public static void enter(MinecraftClient mc) {
        if (all == null) {
            try { all = G.fromJson(Files.readString(FILE), new TypeToken<LinkedHashMap<String, Progress>>() { }.getType()); } catch (Exception ignored) { }
            if (all == null) all = new LinkedHashMap<>();
        }
        String key = mc.getServer() != null && mc.isInSingleplayer() ? "mundo:" + mc.getServer().getSavePath(WorldSavePath.ROOT).toAbsolutePath().normalize().getFileName()
            : "servidor:" + (mc.getCurrentServerEntry() != null ? mc.getCurrentServerEntry().address : "?");
        now = all.computeIfAbsent(key, k -> new Progress());
        if (now.feitos == null) now.feitos = new LinkedHashSet<>();
    }
    public static void leave() { now = null; }
    public static void save() {
        try {
            Path t = FILE.resolveSibling("arranged-guide.json.tmp");
            Files.writeString(t, G.toJson(all));
            Files.move(t, FILE, StandardCopyOption.REPLACE_EXISTING);
        } catch (Exception e) { GuideMod.LOG.warn("Guia: nao consegui salvar o progresso", e); }
    }

    public Guide.Classe classe() { return classe == null ? null : Guide.CLASSES.get(classe); }
    public boolean done(Guide.Passo p) { return feitos.contains(p.chave); }
    public void set(Guide.Passo p, boolean on) { if (on) feitos.add(p.chave); else feitos.remove(p.chave); save(); }
    public int done(Guide.Etapa e) { int n = 0; for (Guide.Passo p : e.passos) if (done(p)) n++; return n; }
    public Guide.Passo next() {
        Guide.Classe c = classe();
        if (c != null) for (Guide.Etapa e : c.etapas) for (Guide.Passo p : e.passos) if (!done(p)) return p;
        return null;
    }
}
