package arranged.guide;

import net.fabricmc.api.ClientModInitializer;
import net.fabricmc.fabric.api.client.event.lifecycle.v1.ClientTickEvents;
import net.fabricmc.fabric.api.client.keybinding.v1.KeyBindingHelper;
import net.fabricmc.fabric.api.client.networking.v1.ClientPlayConnectionEvents;
import net.fabricmc.fabric.api.client.rendering.v1.HudRenderCallback;
import net.fabricmc.loader.api.FabricLoader;
import net.minecraft.client.MinecraftClient;
import net.minecraft.client.gui.screen.Screen;
import net.minecraft.client.gui.screen.ingame.HandledScreen;
import net.minecraft.client.gui.screen.ingame.InventoryScreen;
import net.minecraft.client.option.KeyBinding;
import net.minecraft.client.sound.PositionedSoundInstance;
import net.minecraft.item.ItemStack;
import net.minecraft.sound.SoundEvents;
import net.minecraft.world.World;
import org.lwjgl.glfw.GLFW;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;

import java.util.*;

public class GuideMod implements ClientModInitializer {
    public static final Logger LOG = LoggerFactory.getLogger("arranged_guide");
    public static KeyBinding abrir, hud;
    /** tela do guia esperando a pessoa fechar a receita */
    static Screen voltar;
    static int tick, noOverworld, voltarEm;

    @Override public void onInitializeClient() {
        Guide.load();
        LOG.info("Guia: {} classes", Guide.CLASSES.size());
        abrir = KeyBindingHelper.registerKeyBinding(new KeyBinding("key.arranged_guide.abrir", GLFW.GLFW_KEY_L, "key.categories.arranged_guide"));
        hud = KeyBindingHelper.registerKeyBinding(new KeyBinding("key.arranged_guide.hud", GLFW.GLFW_KEY_UNKNOWN, "key.categories.arranged_guide"));
        ClientPlayConnectionEvents.JOIN.register((h, s, mc) -> mc.execute(() -> { Progress.enter(mc); noOverworld = 0; Hud.reset(); }));
        ClientPlayConnectionEvents.DISCONNECT.register((h, mc) -> mc.execute(() -> { Progress.leave(); voltar = null; }));
        ClientTickEvents.END_CLIENT_TICK.register(GuideMod::tick);
        HudRenderCallback.EVENT.register(Hud::render);
        if (System.getProperty("arranged.guide.demo") != null) Demo.start();
    }

    static void tick(MinecraftClient mc) {
        if (mc.player == null || Progress.now == null || Guide.CLASSES.isEmpty()) return;
        Progress pr = Progress.now;
        while (abrir.wasPressed()) if (mc.currentScreen == null) open(mc);
        while (hud.wasPressed()) { pr.hud = !pr.hud; Progress.save(); }

        // a receita abre por cima do inventario; quando ela fecha, volta para o guia
        if (voltar != null && --voltarEm <= 0) {
            if (mc.currentScreen == null || mc.currentScreen instanceof HandledScreen) { Screen v = voltar; voltar = null; mc.setScreen(v); }
        }
        if (++tick % 20 != 0) return;

        // primeira vez no Overworld (o tutorial de Vaaz fica em outra dimensao): oferece a escolha de classe
        if (pr.classe() == null && !pr.visto && mc.world.getRegistryKey() == World.OVERWORLD) {
            if (mc.currentScreen == null && mc.player.isAlive() && ++noOverworld >= 4) { pr.visto = true; Progress.save(); mc.setScreen(new ClassScreen(null)); }
        }
        Guide.Classe c = pr.classe();
        if (c == null) return;
        boolean any = false;
        for (Guide.Passo p : c.passos()) if (!pr.done(p) && Guide.met(mc.player, p.concluir)) { pr.feitos.add(p.chave); Hud.completed(p); any = true; }
        if (any) { Progress.save(); mc.getSoundManager().play(PositionedSoundInstance.master(SoundEvents.ENTITY_EXPERIENCE_ORB_PICKUP, 1.2f)); }
    }

    static void open(MinecraftClient mc) { mc.setScreen(Progress.now.classe() == null ? new ClassScreen(null) : new GuideScreen()); }

    /** abre a receita (ou os usos) no EMI, que ja vem no modpack */
    static void recipe(ItemStack s, boolean usos) {
        MinecraftClient mc = MinecraftClient.getInstance();
        if (s.isEmpty() || mc.player == null || !FabricLoader.getInstance().isModLoaded("emi")) return;
        Screen from = mc.currentScreen;
        try {
            if (!Emi.ready()) { Hud.msg("As receitas ainda estão carregando. Isso leva alguns minutos."); return; }
            mc.setScreen(new InventoryScreen(mc.player)); // o EMI so abre por cima de um inventario
            Screen inv = mc.currentScreen;
            Emi.show(s, usos);
            if (mc.currentScreen == inv) { mc.setScreen(from); Hud.msg("Este item não tem receita: veja no texto como conseguir."); return; }
            voltar = from; voltarEm = 2;
        } catch (Throwable t) { LOG.warn("Guia: nao consegui abrir a receita", t); mc.setScreen(from); }
    }

    /** separado para o guia continuar funcionando se o EMI sair do pack */
    static class Emi {
        static boolean ready() { return dev.emi.emi.runtime.EmiReloadManager.isLoaded(); }
        static void show(ItemStack s, boolean usos) {
            dev.emi.emi.api.stack.EmiStack e = dev.emi.emi.api.stack.EmiStack.of(s);
            if (usos) dev.emi.emi.api.EmiApi.displayUses(e); else dev.emi.emi.api.EmiApi.displayRecipes(e);
        }
    }
}
