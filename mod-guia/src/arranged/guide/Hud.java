package arranged.guide;

import net.minecraft.client.MinecraftClient;
import net.minecraft.client.font.TextRenderer;
import net.minecraft.client.gui.DrawContext;
import net.minecraft.client.gui.screen.ChatScreen;
import net.minecraft.item.ItemStack;
import net.minecraft.text.OrderedText;
import net.minecraft.text.Text;
import net.minecraft.util.Util;
import net.minecraft.world.World;

import java.util.*;

/** Lembrete do proximo passo, no canto esquerdo da tela do jogo. */
public class Hud {
    static final Deque<String> feitos = new ArrayDeque<>();
    static String msg; static long ate;

    static void reset() { feitos.clear(); msg = null; ate = 0; }
    static void completed(Guide.Passo p) { feitos.add(p.titulo); if (feitos.size() > 3) feitos.removeFirst(); }
    static void msg(String s) { msg = s; ate = Util.getMeasuringTimeMs() + 7000; }
    static String key() { return GuideMod.abrir.getBoundKeyLocalizedText().getString().toUpperCase(); }

    static void render(DrawContext d, float delta) {
        MinecraftClient mc = MinecraftClient.getInstance(); Progress pr = Progress.now;
        if (pr == null || mc.player == null || mc.options.hudHidden || mc.options.debugEnabled) return;
        if (mc.currentScreen != null && !(mc.currentScreen instanceof ChatScreen)) return;
        long now = Util.getMeasuringTimeMs();
        if (now > ate) { msg = null; if (!feitos.isEmpty()) { msg = "✔ " + feitos.removeFirst(); ate = now + 3500; } }
        TextRenderer f = mc.textRenderer;
        int w = Math.min(160, d.getScaledWindowWidth() / 4), x = 4, y = d.getScaledWindowHeight() * 2 / 5;

        if (msg != null) {
            boolean ok = msg.startsWith("✔");
            List<OrderedText> l = f.wrapLines(Text.literal(msg), w - 10);
            panel(d, x, y, w, l.size() * 10 + 8, ok ? Ui.GREEN : Ui.GOLD);
            for (int i = 0; i < l.size(); i++) d.drawText(f, l.get(i), x + 6, y + 5 + i * 10, ok ? Ui.GREEN : Ui.TEXT, true);
            return;
        }
        if (!pr.hud) return;
        if (pr.classe() == null) {
            if (mc.world.getRegistryKey() != World.OVERWORLD) return;      // no tutorial, nao atrapalha
            String s = "[" + key() + "] Escolher classe";
            panel(d, x, y, f.getWidth(s) + 12, 17, Ui.GOLD); d.drawText(f, s, x + 6, y + 5, Ui.TEXT, true);
            return;
        }
        Guide.Passo p = pr.next();
        if (p == null) return;
        ItemStack ic = ItemStack.EMPTY;
        for (String s : p.itens) if (!(ic = Guide.stack(s)).isEmpty()) break;
        int in = ic.isEmpty() ? 6 : 25;
        List<OrderedText> l = f.wrapLines(Text.literal(p.titulo), w - in - 4);
        String foot = "[" + key() + "] Guia";
        if (p.concluir.tipo.equals("item") && p.concluir.qtd > 1) foot = Math.min(p.concluir.qtd, Guide.have(mc.player, p.concluir)) + "/" + p.concluir.qtd + "   " + foot;
        int h = Math.max(ic.isEmpty() ? 0 : 24, l.size() * 10 + 18);
        panel(d, x, y, w, h, Ui.GOLD);
        if (!ic.isEmpty()) d.drawItem(ic, x + 5, y + 4);
        for (int i = 0; i < l.size(); i++) d.drawText(f, l.get(i), x + in, y + 5 + i * 10, Ui.TEXT, true);
        d.drawText(f, foot, x + in, y + 6 + l.size() * 10, Ui.MUTED, true);
    }
    static void panel(DrawContext d, int x, int y, int w, int h, int c) { d.fill(x, y, x + w, y + h, 0xA0100C18); d.fill(x, y, x + 2, y + h, c); }
}
