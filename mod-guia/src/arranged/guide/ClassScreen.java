package arranged.guide;

import net.minecraft.client.gui.DrawContext;
import net.minecraft.client.gui.screen.Screen;

import java.util.*;

/** "O que voce quer ser?": escolha da classe. */
public class ClassScreen extends Ui {
    final Screen back;
    final Scroll left = scroll(), right = scroll();
    Guide.Classe sel;

    ClassScreen(Screen back) {
        super("Escolha sua classe");
        this.back = back;
        sel = Progress.now.classe() != null ? Progress.now.classe() : Guide.CLASSES.values().iterator().next();
    }

    @Override void paint(DrawContext d) {
        int W = Math.min(width - 12, 620), H = height - 12, x0 = (width - W) / 2, y0 = 6;
        box(d, x0, y0, W, H, BG, LINE);
        d.drawText(f(), "Como você quer jogar?", x0 + 8, y0 + 7, GOLD, false);
        line(d, "Escolha uma classe: o guia mostra o caminho dela, do começo ao fim. Dá para trocar quando quiser.", x0 + 8, y0 + 19, W - 16, MUTED);
        int top = y0 + 33, h = H - 39, rw = Math.max(170, W * 2 / 5), lw = W - rw - 20;

        left.begin(d, x0 + 6, top, lw, h);
        int y = left.top(), cols = Math.max(2, lw / 112), cw = (lw - 6 - (cols - 1) * 4) / cols;
        for (Map.Entry<String, String> g : Guide.GRUPOS.entrySet()) {
            int i = 0;
            for (Guide.Classe c : Guide.CLASSES.values()) {
                if (!g.getKey().equals(c.grupo)) continue;
                if (i == 0) { d.drawText(f(), g.getValue(), x0 + 8, y + 3, MUTED, false); y += 15; }
                int cx = x0 + 6 + (i % cols) * (cw + 4), cy = y + (i / cols) * 28;
                boolean o = over(cx, cy, cw, 24), s = c == sel;
                box(d, cx, cy, cw, 24, s ? HOVER : o ? HOVER : CARD, s ? GOLD : LINE);
                d.drawItem(Guide.stack(c.icone), cx + 4, cy + 4);
                List<net.minecraft.text.OrderedText> n = f().wrapLines(net.minecraft.text.Text.literal(c.nome), cw - 27);
                for (int k = 0; k < Math.min(2, n.size()); k++) d.drawText(f(), n.get(k), cx + 24, cy + (n.size() > 1 ? 3 + k * 10 : 8), s ? GOLD : TEXT, false);
                area(cx, cy, cw, 24, () -> { sel = c; right.pos = 0; });
                i++;
            }
            if (i > 0) y += ((i + cols - 1) / cols) * 28 + 2;
        }
        left.end(d, y);

        int rx = x0 + W - rw - 6;
        box(d, rx, top, rw, h, PANEL, LINE);
        right.begin(d, rx + 1, top + 1, rw - 2, h - 30);
        int tx = rx + 8, tw = rw - 18; y = right.top() + 7;
        d.drawItem(Guide.stack(sel.icone), tx, y);
        line(d, sel.nome, tx + 22, y, tw - 22, GOLD);
        String dif = sel.dificuldade <= 1 ? "Fácil" : sel.dificuldade == 2 ? "Média" : "Difícil";
        line(d, Guide.GRUPOS.getOrDefault(sel.grupo, "") + ", " + dif.toLowerCase(), tx + 22, y + 10, tw - 22, sel.dificuldade <= 1 ? GREEN : sel.dificuldade == 2 ? MUTED : RED);
        y = wrap(d, sel.resumo, tx, y + 24, tw, TEXT) + 5;
        y = wrap(d, sel.como_joga, tx, y, tw, MUTED) + 6;
        for (String s : sel.fortes) y = wrap(d, "+ " + s, tx, y, tw, GREEN) + 1;
        for (String s : sel.fracos) y = wrap(d, "- " + s, tx, y, tw, RED) + 1;
        if (!sel.atributos.isEmpty()) { d.drawText(f(), "Atributos principais", tx, y + 5, GOLD, false); y = wrap(d, String.join(", ", sel.atributos), tx, y + 16, tw, TEXT) + 4; }
        List<String> ic = new ArrayList<>();
        for (Guide.Fase p : sel.armas) for (Guide.Arma a : p.itens) if (!Guide.stack(a.item).isEmpty() && !ic.contains(a.item)) ic.add(a.item);
        if (!ic.isEmpty()) {
            d.drawText(f(), "Armas pelo caminho", tx, y + 3, GOLD, false); y += 14;
            int n = Math.max(1, tw / 22), i = 0;
            for (String s : ic.subList(0, Math.min(ic.size(), n * 2))) { item(d, s, tx + (i % n) * 22, y + (i / n) * 22); i++; }
            y += ((i + n - 1) / n) * 22;
        }
        right.end(d, y + 6);
        boolean same = sel == Progress.now.classe();
        button(d, same ? "Continuar como " + sel.nome : "Jogar como " + sel.nome, rx + 6, top + h - 25, rw - 12, 20, true, () -> {
            Progress p = Progress.now;
            p.classe = sel.id; p.visto = true; p.hud = true; Progress.save(); Hud.reset();
            client.setScreen(new GuideScreen());
        });
    }

    @Override public void close() {
        if (back == null && Progress.now != null && Progress.now.classe() == null) Hud.msg("Aperte " + Hud.key() + " quando quiser escolher sua classe.");
        client.setScreen(back);
    }
}
