package arranged.guide;

import net.fabricmc.fabric.api.client.event.lifecycle.v1.ClientTickEvents;
import net.minecraft.client.MinecraftClient;
import net.minecraft.client.util.ScreenshotRecorder;

import java.util.*;

/** So para teste (-Darranged.guide.demo): percorre as telas, tira prints em screenshots/ e fecha o jogo. */
class Demo {
    static int t = -1, i, EMI; static final List<Runnable> steps = new ArrayList<>();
    static void start() {
        MinecraftClient mc = MinecraftClient.getInstance();
        steps.add(() -> { if (mc.player.isDead()) mc.player.requestRespawn(); }); steps.add(() -> mc.player.networkHandler.sendChatCommand("gamemode creative"));
        steps.add(() -> mc.player.networkHandler.sendChatCommand("effect give @s minecraft:slow_falling 600"));
        steps.add(() -> mc.player.networkHandler.sendChatCommand("execute in minecraft:overworld run tp @s 0 160 0"));
        steps.add(() -> { }); steps.add(() -> { }); steps.add(() -> { });
        shot("escolha");
        steps.add(() -> { if (mc.currentScreen instanceof ClassScreen s) { s.sel = Guide.CLASSES.getOrDefault("rogue", s.sel); } });
        shot("escolha_ladino");
        steps.add(() -> { Progress.now.classe = Guide.CLASSES.containsKey("rogue") ? "rogue" : Guide.CLASSES.keySet().iterator().next(); Progress.save(); mc.setScreen(null); });
        shot("lembrete");
        steps.add(() -> mc.setScreen(new GuideScreen()));
        for (int k = 0; k < GuideScreen.TABS.length; k++) { int n = k; steps.add(() -> ((GuideScreen) mc.currentScreen).go(n)); shot("aba" + k); }
        steps.add(() -> { ((GuideScreen) mc.currentScreen).go(0); });
        for (String c : Guide.CLASSES.keySet()) steps.add(() -> { Progress.now.classe = c; GuideScreen g = new GuideScreen(); mc.setScreen(g);
            for (int k = 0; k < GuideScreen.TABS.length; k++) g.go(k);
            long ruins = 0; Guide.Classe cl = Guide.CLASSES.get(c);
            for (Guide.Passo p : cl.passos()) if (p.itens != null) for (String it : p.itens) if (Guide.stack(it).isEmpty()) { ruins++; GuideMod.LOG.warn("DEMO item vazio {} em {}", it, p.chave); }
            GuideMod.LOG.info("DEMO classe {} etapas={} passos={} vazios={}", c, cl.etapas.size(), cl.passos().size(), ruins); });
        steps.add(() -> { Progress.now.classe = "blood_death_knight"; if (!Guide.CLASSES.containsKey("blood_death_knight")) Progress.now.classe = "rogue"; mc.setScreen(new GuideScreen()); ((GuideScreen) mc.currentScreen).go(1); });
        shot("outra");
        steps.add(() -> { Progress.now.classe = "rogue"; mc.setScreen(new GuideScreen()); });
        steps.add(() -> { for (String k : new String[]{"prominence.skills.prom.path_rogue.title", "prominence.skills.prom.fate_fire_archmage.title", "prominent_talents.talent_menu.current_points"}) GuideMod.LOG.info("DEMO texto {} = {}", k, net.minecraft.client.resource.language.I18n.translate(k, 1)); });
        EMI = steps.size();
        steps.add(() -> GuideMod.recipe(Guide.stack("minecraft:iron_sword"), false));
        shot("receita");
        steps.add(() -> mc.currentScreen.close());
        shot("voltou");
        steps.add(() -> { mc.setScreen(null); mc.player.networkHandler.sendChatCommand("give @s minecraft:stone_pickaxe"); });
        shot("item_feito");
        steps.add(() -> { GuideMod.LOG.info("DEMO FIM feitos={}", Progress.now.feitos); mc.scheduleStop(); });
        ClientTickEvents.END_CLIENT_TICK.register(m -> {
            if (m.player == null || m.getOverlay() != null) return;
            if (i == EMI && !GuideMod.Emi.ready()) return;
            if (++t < 200 || t % 30 != 0 || i >= steps.size()) return;
            try { steps.get(i++).run(); } catch (Throwable e) { GuideMod.LOG.error("DEMO passo " + i, e); }
        });
    }
    static void shot(String n) {
        steps.add(() -> { MinecraftClient mc = MinecraftClient.getInstance(); GuideMod.LOG.info("DEMO {} tela={}", n, mc.currentScreen == null ? "-" : mc.currentScreen.getClass().getSimpleName());
            ScreenshotRecorder.saveScreenshot(mc.runDirectory, "guia_" + n + ".png", mc.getFramebuffer(), x -> { }); });
    }
}
