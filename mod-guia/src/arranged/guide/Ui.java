package arranged.guide;

import net.minecraft.client.MinecraftClient;
import net.minecraft.client.font.TextRenderer;
import net.minecraft.client.gui.DrawContext;
import net.minecraft.client.gui.screen.Screen;
import net.minecraft.client.sound.PositionedSoundInstance;
import net.minecraft.item.ItemStack;
import net.minecraft.sound.SoundEvents;
import net.minecraft.text.OrderedText;
import net.minecraft.text.Text;

import java.util.*;

/** Base das telas: desenha tudo a cada quadro e guarda as areas clicaveis do ultimo desenho. */
public abstract class Ui extends Screen {
    static final int BG = 0xF2161220, PANEL = 0xFF221C2C, CARD = 0xFF2C2538, HOVER = 0xFF3A3149, LINE = 0xFF4C4260,
        GOLD = 0xFFFC9D03, TEXT = 0xFFE9E4F0, MUTED = 0xFFA69DB5, GREEN = 0xFF6FCF7A, RED = 0xFFE57373;
    record Area(int x, int y, int w, int h, Runnable left, Runnable right) { boolean in(double a, double b) { return a >= x && b >= y && a < x + w && b < y + h; } }

    /** pedaco da tela que rola */
    class Scroll {
        int x, y, w, h, content; double pos;
        void begin(DrawContext d, int x, int y, int w, int h) { this.x = x; this.y = y; this.w = w; this.h = h; pos = Math.max(0, Math.min(pos, Math.max(0, content - h))); d.enableScissor(x, y, x + w, y + h); clip = this; }
        int top() { return y - (int) pos; }
        void end(DrawContext d, int bottom) {
            d.disableScissor(); clip = null; content = bottom - top();
            if (content > h) { int bh = Math.max(16, h * h / content), by = y + (int) ((h - bh) * pos / (content - h)); d.fill(x + w - 3, y, x + w, y + h, 0x40000000); d.fill(x + w - 3, by, x + w, by + bh, LINE); }
        }
        boolean in(double a, double b) { return a >= x && b >= y && a < x + w && b < y + h; }
    }

    final List<Area> areas = new ArrayList<>();
    final List<Scroll> scrolls = new ArrayList<>();
    Scroll clip;
    int mx, my;
    ItemStack tip = ItemStack.EMPTY;

    Ui(String t) { super(Text.literal(t)); }
    TextRenderer f() { return textRenderer; }
    Scroll scroll() { Scroll s = new Scroll(); scrolls.add(s); return s; }
    abstract void paint(DrawContext d);

    @Override public void render(DrawContext d, int mouseX, int mouseY, float delta) {
        areas.clear(); tip = ItemStack.EMPTY; mx = mouseX; my = mouseY;
        renderBackground(d);
        paint(d);
        if (Hud.msg != null && net.minecraft.util.Util.getMeasuringTimeMs() < Hud.ate) {   // aviso no rodape da tela
            int w = Math.min(width - 20, f().getWidth(Hud.msg) + 16), x = (width - w) / 2, y = height - 34;
            d.getMatrices().push(); d.getMatrices().translate(0, 0, 300);
            box(d, x, y, w, 18, 0xFF17131F, GOLD); line(d, Hud.msg, x + 8, y + 5, w - 12, TEXT);
            d.getMatrices().pop();
        }
        if (!tip.isEmpty()) {
            List<Text> t = new ArrayList<>(getTooltipFromItem(client, tip));
            if (t.size() > 14) t = new ArrayList<>(t.subList(0, 14));
            t.add(Text.literal("§6Clique: receita   §7Botão direito: usos"));
            d.drawTooltip(f(), t, mouseX, mouseY);
        }
    }
    boolean over(int x, int y, int w, int h) { return mx >= x && my >= y && mx < x + w && my < y + h && (clip == null || clip.in(mx, my)); }
    void area(int x, int y, int w, int h, Runnable l) { area(x, y, w, h, l, null); }
    void area(int x, int y, int w, int h, Runnable l, Runnable r) {
        if (clip != null) { int b = Math.min(y + h, clip.y + clip.h); y = Math.max(y, clip.y); h = b - y; if (h <= 0) return; }
        areas.add(new Area(x, y, w, h, l, r));
    }
    void box(DrawContext d, int x, int y, int w, int h, int fill, int border) { d.fill(x, y, x + w, y + h, fill); d.drawBorder(x, y, w, h, border); }
    /** texto com quebra de linha; devolve o y de baixo */
    int wrap(DrawContext d, String s, int x, int y, int w, int color) {
        if (s == null || s.isEmpty()) return y;
        for (OrderedText l : f().wrapLines(Text.literal(s), Math.max(20, w))) { if (y + 9 > (clip == null ? 0 : clip.y) && y < height) d.drawText(f(), l, x, y, color, false); y += 10; }
        return y;
    }
    int lines(String s, int w) { return s == null || s.isEmpty() ? 0 : f().wrapLines(Text.literal(s), Math.max(20, w)).size() * 10; }
    String cut(String s, int w) { return f().getWidth(s) <= w ? s : f().trimToWidth(s, w - f().getWidth("...")) + "..."; }
    void line(DrawContext d, String s, int x, int y, int w, int color) { d.drawText(f(), cut(s, w), x, y, color, false); }
    boolean button(DrawContext d, String s, int x, int y, int w, int h, boolean main, Runnable r) {
        boolean o = over(x, y, w, h);
        box(d, x, y, w, h, main ? (o ? 0xFFFFB637 : GOLD) : o ? HOVER : CARD, main ? 0xFFFFD07A : o ? GOLD : LINE);
        String c = cut(s, w - 6);
        d.drawText(f(), c, x + (w - f().getWidth(c)) / 2, y + (h - 8) / 2, main ? 0xFF221300 : TEXT, false);
        area(x, y, w, h, r);
        return o;
    }
    /** quadradinho de item; clicar abre a receita */
    boolean item(DrawContext d, String id, int x, int y) {
        ItemStack s = Guide.stack(id);
        if (s.isEmpty()) return false;
        boolean o = over(x, y, 20, 20), has = client.player != null && Guide.count(client.player, id) > 0;
        box(d, x, y, 20, 20, o ? HOVER : 0xFF17131F, has ? GREEN : o ? GOLD : LINE);
        d.drawItem(s, x + 2, y + 2);
        if (o) tip = s;
        area(x, y, 20, 20, () -> GuideMod.recipe(s, false), () -> GuideMod.recipe(s, true));
        return true;
    }
    @Override public boolean mouseClicked(double x, double y, int b) {
        for (int i = areas.size() - 1; i >= 0; i--) {
            Area a = areas.get(i);
            if (!a.in(x, y)) continue;
            Runnable r = b == 1 ? a.right : b == 0 ? a.left : null;
            if (r == null) return true;
            client.getSoundManager().play(PositionedSoundInstance.master(SoundEvents.UI_BUTTON_CLICK, 1f));
            r.run();
            return true;
        }
        return super.mouseClicked(x, y, b);
    }
    @Override public boolean mouseScrolled(double x, double y, double n) {
        for (Scroll s : scrolls) if (s.in(x, y)) { s.pos -= n * 24; return true; }
        return super.mouseScrolled(x, y, n);
    }
    @Override public boolean keyPressed(int k, int sc, int m) {
        if (GuideMod.abrir.matchesKey(k, sc)) { close(); return true; }
        return super.keyPressed(k, sc, m);
    }
    @Override public boolean shouldPause() { return false; }
}
