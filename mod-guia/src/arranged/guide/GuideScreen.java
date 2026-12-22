package arranged.guide;

import net.minecraft.client.gui.DrawContext;

import java.util.*;

/** O guia da classe: caminho (etapas e passos), armas, armaduras, magias, talentos e dicas. */
public class GuideScreen extends Ui {
    static final String[] TABS = {"Caminho", "Armas", "Armaduras", "Magias", "Talentos", "Dicas"};
    static int tab;          // lembra a ultima aba aberta
    int stage = -1;
    final Scroll left = scroll(), main = scroll();
    final Guide.Classe c = Progress.now.classe();

    GuideScreen() {
        super("Guia");
        Guide.Passo n = Progress.now.next();
        for (int i = 0; i < c.etapas.size(); i++) if (n != null && c.etapas.get(i).passos.contains(n)) stage = i;
        if (stage < 0) stage = c.etapas.size() - 1;
    }

    void go(int t) { tab = t; main.pos = 0; }

    @Override void paint(DrawContext d) {
        Progress pr = Progress.now;
        if (pr == null || c == null) return;
        int W = Math.min(width - 12, 620), H = height - 12, x0 = (width - W) / 2, y0 = 6;
        box(d, x0, y0, W, H, BG, LINE);
        d.drawItem(Guide.stack(c.icone), x0 + 7, y0 + 6);
        d.drawText(f(), c.nome, x0 + 28, y0 + 6, GOLD, false);
        int tot = 0, ok = 0;
        for (Guide.Etapa e : c.etapas) { tot += e.passos.size(); ok += pr.done(e); }
        int bw = Math.min(150, W / 4);
        d.fill(x0 + 28, y0 + 18, x0 + 28 + bw, y0 + 22, LINE); d.fill(x0 + 28, y0 + 18, x0 + 28 + (tot == 0 ? 0 : bw * ok / tot), y0 + 22, GREEN);
        d.drawText(f(), ok + "/" + tot, x0 + 32 + bw, y0 + 16, MUTED, false);
        int b2 = f().getWidth("Trocar classe") + 12, b1 = f().getWidth("Lembrete: não") + 12;
        button(d, "Trocar classe", x0 + W - b2 - 6, y0 + 6, b2, 16, false, () -> client.setScreen(new ClassScreen(this)));
        button(d, "Lembrete: " + (pr.hud ? "sim" : "não"), x0 + W - b2 - b1 - 10, y0 + 6, b1, 16, false, () -> { pr.hud = !pr.hud; Progress.save(); });

        int tw = (W - 12) / TABS.length;
        for (int i = 0; i < TABS.length; i++) {
            int k = i, x = x0 + 6 + i * tw; boolean o = over(x, y0 + 28, tw - 2, 16);
            d.fill(x, y0 + 28, x + tw - 2, y0 + 44, i == tab ? PANEL : o ? HOVER : 0xFF1B1624);
            if (i == tab) d.fill(x, y0 + 28, x + tw - 2, y0 + 29, GOLD);
            String s = cut(TABS[i], tw - 4);
            d.drawText(f(), s, x + (tw - 2 - f().getWidth(s)) / 2, y0 + 33, i == tab ? GOLD : MUTED, false);
            area(x, y0 + 28, tw - 2, 16, () -> go(k));
        }
        int top = y0 + 44, h = H - 50;
        box(d, x0 + 6, top, W - 14, h, PANEL, PANEL);
        switch (tab) {
            case 0: path(d, pr, x0 + 6, top, W - 14, h); break;
            case 1: tree(d, c.armas, "Da primeira arma até a melhor. Verde: você já tem no inventário. Clique no item para ver a receita.", x0 + 6, top, W - 14, h); break;
            case 2: tree(d, c.armaduras, "Troque de armadura conforme avança. Clique no item para ver a receita.", x0 + 6, top, W - 14, h); break;
            case 3: texts(d, c.magias, x0 + 6, top, W - 14, h); break;
            case 4: texts(d, c.talentos, x0 + 6, top, W - 14, h); break;
            default: texts(d, Guide.dicas, x0 + 6, top, W - 14, h);
        }
    }

    void path(DrawContext d, Progress pr, int x, int y0, int w, int h) {
        int lw = Math.max(112, w * 3 / 10);
        left.begin(d, x + 4, y0 + 4, lw - 4, h - 8);
        int y = left.top();
        for (int i = 0; i < c.etapas.size(); i++) {
            Guide.Etapa e = c.etapas.get(i); int k = i, n = pr.done(e), th = Math.max(10, lines(e.titulo, lw - 30)), ch = th + 17;
            boolean all = n == e.passos.size(), o = over(x + 4, y, lw - 9, ch);
            box(d, x + 4, y, lw - 9, ch, i == stage || o ? HOVER : CARD, i == stage ? GOLD : LINE);
            d.drawText(f(), all ? "✔" : String.valueOf(i + 1), x + 9, y + 4, all ? GREEN : GOLD, false);
            wrap(d, e.titulo, x + 22, y + 4, lw - 30, all ? MUTED : TEXT);
            d.drawText(f(), n + " de " + e.passos.size(), x + 22, y + th + 5, all ? GREEN : MUTED, false);
            area(x + 4, y, lw - 9, ch, () -> { stage = k; main.pos = 0; });
            y += ch + 3;
        }
        left.end(d, y);

        Guide.Etapa e = c.etapas.get(stage); Guide.Passo next = pr.next();
        int mx0 = x + lw + 2, mw = w - lw - 6, tw = mw - 34;
        main.begin(d, mx0, y0 + 4, mw, h - 8);
        y = main.top() + 2;
        y = wrap(d, e.titulo, mx0 + 2, y, mw - 10, GOLD) + 2;
        y = wrap(d, e.intro, mx0 + 2, y, mw - 10, MUTED) + 5;
        for (Guide.Passo p : e.passos) {
            boolean done = pr.done(p), cur = p == next;
            List<String> it = new ArrayList<>();
            for (String s : p.itens) if (!Guide.stack(s).isEmpty()) it.add(s);
            int per = Math.max(1, tw / 22), rows = (it.size() + per - 1) / per;
            int ch = 6 + Math.max(10, lines(p.titulo, tw)) + 2 + lines(p.texto, tw) + (p.dica == null ? 0 : 3 + lines("Dica: " + p.dica, tw)) + (rows == 0 ? 0 : 4 + rows * 22) + 5;
            box(d, mx0, y, mw - 6, ch, CARD, cur ? GOLD : LINE);
            boolean oc = over(mx0 + 5, y + 5, 12, 12);
            box(d, mx0 + 5, y + 5, 12, 12, oc ? HOVER : 0xFF17131F, done ? GREEN : cur ? GOLD : MUTED);
            if (done) d.drawText(f(), "✔", mx0 + 8, y + 7, GREEN, false);
            area(mx0 + 3, y + 3, 16, 16, () -> { pr.set(p, !done); Hud.reset(); });
            int ty = wrap(d, p.titulo, mx0 + 23, y + 7, tw, done ? MUTED : cur ? GOLD : TEXT) + 2;
            ty = wrap(d, p.texto, mx0 + 23, ty, tw, done ? 0xFF7D7489 : 0xFFCFC8DA);
            if (p.dica != null) ty = wrap(d, "Dica: " + p.dica, mx0 + 23, ty + 3, tw, 0xFFFFD07A);
            for (int i = 0; i < it.size(); i++) item(d, it.get(i), mx0 + 23 + (i % per) * 22, ty + 4 + (i / per) * 22);
            y += ch + 4;
        }
        if (stage + 1 < c.etapas.size()) { button(d, "Próxima etapa: " + c.etapas.get(stage + 1).titulo, mx0, y, mw - 6, 18, pr.done(e) == e.passos.size(), () -> { stage++; main.pos = 0; }); y += 22; }
        main.end(d, y);
    }

    void tree(DrawContext d, List<Guide.Fase> fs, String intro, int x, int y0, int w, int h) {
        main.begin(d, x + 4, y0 + 4, w - 8, h - 8);
        int y = wrap(d, intro, x + 8, main.top() + 3, w - 20, MUTED) + 6, prev = -1;
        for (int i = 0; i < fs.size(); i++) {
            Guide.Fase p = fs.get(i); int cols = w > 380 ? 2 : 1, cw = (w - 40 - (cols - 1) * 4) / cols, dot = y + 4;
            if (prev >= 0) d.fill(x + 13, prev + 8, x + 15, dot, GOLD);   // linha da evolucao
            d.fill(x + 10, dot - 2, x + 18, dot + 6, GOLD); prev = dot;
            d.drawText(f(), (i + 1) + ". " + p.fase, x + 24, y + 1, GOLD, false);
            y += 13;
            List<Guide.Arma> it = new ArrayList<>();
            for (Guide.Arma a : p.itens) if (!Guide.stack(a.item).isEmpty()) it.add(a);
            for (int r = 0; r < it.size(); r += cols) {
                int rh = 0;
                for (int k = r; k < Math.min(it.size(), r + cols); k++) rh = Math.max(rh, 17 + lines(it.get(k).como, cw - 34));
                rh = Math.max(rh, 28);
                for (int k = r; k < Math.min(it.size(), r + cols); k++) {
                    Guide.Arma a = it.get(k); int cx = x + 24 + (k - r) * (cw + 4);
                    box(d, cx, y, cw, rh, CARD, LINE);
                    item(d, a.item, cx + 4, y + 4);
                    line(d, Guide.stack(a.item).getName().getString(), cx + 28, y + 4, cw - 32, TEXT);
                    wrap(d, a.como, cx + 28, y + 15, cw - 34, MUTED);
                }
                y += rh + 4;
            }
            y += 6;
        }
        main.end(d, y);
    }

    void texts(DrawContext d, List<Guide.Texto> ts, int x, int y0, int w, int h) {
        main.begin(d, x + 4, y0 + 4, w - 8, h - 8);
        int y = main.top() + 2, i = 1;
        for (Guide.Texto t : ts) {
            boolean ic = !Guide.stack(t.item).isEmpty(); int tx = x + (ic ? 34 : 12), tw = w - (ic ? 50 : 28), ch = Math.max(ic ? 28 : 0, 21 + lines(t.texto, tw));
            box(d, x + 6, y, w - 16, ch, CARD, LINE);
            if (ic) item(d, t.item, x + 10, y + 4);
            line(d, (tab == 5 ? "" : i++ + ". ") + t.titulo(), tx, y + 5, tw, GOLD);
            wrap(d, t.texto, tx, y + 16, tw, 0xFFCFC8DA);
            y += ch + 4;
        }
        main.end(d, y);
    }
}
