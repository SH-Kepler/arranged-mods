// Arranged Mods - desenho da skin: miniatura, rosto e boneco 3D (sem biblioteca de fora)
using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

namespace ArrangedMods
{
    // a skin e sempre um vetor de 64x64 pontos (BGRA)
    public static class SkinArt
    {
        const int N = 64;

        public static uint[] Load(string file) { return Decode(File.ReadAllBytes(file)); }

        // null = nao tem tamanho de skin
        public static uint[] Decode(byte[] png)
        {
            BitmapSource b;
            using (var ms = new MemoryStream(png))
                b = new PngBitmapDecoder(ms, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
            int h = b.PixelHeight;
            if (b.PixelWidth != N || (h != N && h != 32)) return null;
            b = new FormatConvertedBitmap(b, PixelFormats.Bgra32, null, 0);
            var px = new uint[N * N];
            b.CopyPixels(new Int32Rect(0, 0, N, h), px, N * 4, 0);
            if (h == 32)
            {
                // skin antiga: so tem um braco e uma perna; o outro lado e o espelho
                Mirror(px, 0, 16, 16, 48);
                Mirror(px, 40, 16, 32, 48);
            }
            return px;
        }

        static void Mirror(uint[] p, int sx, int sy, int dx, int dy)
        {
            Action<int, int, int, int, int> flip = (fx, tx, y, w, h) =>
            {
                for (int j = 0; j < h; j++) for (int i = 0; i < w; i++)
                    p[(dy + y + j) * N + dx + tx + i] = p[(sy + y + j) * N + sx + fx + w - 1 - i];
            };
            flip(4, 4, 0, 4, 4); flip(8, 8, 0, 4, 4);          // cima e baixo
            flip(8, 0, 4, 4, 12); flip(0, 8, 4, 4, 12);        // lados trocam entre si
            flip(4, 4, 4, 4, 12); flip(12, 12, 4, 4, 12);      // frente e costas
        }

        // no braco fino, a ultima coluna do braco fica vazia
        public static bool LooksSlim(uint[] px)
        {
            for (int y = 20; y < 32; y++) if (px[y * N + 54] >> 24 != 0) return false;
            return true;
        }

        // boneco cinza para quem ainda nao tem skin
        public static uint[] Blank()
        {
            var p = new uint[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                bool overlay = (x >= 32 && y < 16) || (y >= 32 && y < 48) || (y >= 48 && (x < 16 || x >= 48));
                if (overlay) continue;
                bool head = y < 16, leg = (y < 32 && y >= 16 && x < 16) || (y >= 48 && x < 32);
                p[y * N + x] = head ? 0xFF6B7788 : leg ? 0xFF3A4554 : 0xFF515D6E;
            }
            p[12 * N + 10] = p[12 * N + 13] = 0xFF222A35;
            return p;
        }

        static uint Over(uint a, uint b)
        {
            uint t = a >> 24;
            if (t == 255 || b == 0) return a;
            if (t == 0) return b;
            uint r = 0xFF000000;
            for (int s = 0; s < 24; s += 8) r |= (((a >> s & 255) * t + (b >> s & 255) * (255 - t)) / 255) << s;
            return r;
        }

        // png limpo de 64x64: so os pontos, sem dados escondidos do arquivo original
        public static byte[] Encode(uint[] p)
        {
            var e = new PngBitmapEncoder();
            e.Frames.Add(BitmapFrame.Create(Make(p, N, N)));
            using (var ms = new MemoryStream()) { e.Save(ms); return ms.ToArray(); }
        }

        static BitmapSource Make(uint[] d, int w, int h)
        {
            var b = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, d, w * 4);
            b.Freeze();
            return b;
        }

        public static BitmapSource Face(uint[] p)
        {
            var d = new uint[64];
            for (int y = 0; y < 8; y++) for (int x = 0; x < 8; x++)
                d[y * 8 + x] = Over(p[(8 + y) * N + 40 + x], p[(8 + y) * N + 8 + x] | 0xFF000000);
            return Make(d, 8, 8);
        }

        public static BitmapSource Front(uint[] p, bool slim)
        {
            var d = new uint[16 * 32];
            int a = slim ? 3 : 4;
            Action<int, int, int, int, int, int, int, int> put = (u, v, ou, ov, x, y, w, h) =>
            {
                for (int j = 0; j < h; j++) for (int i = 0; i < w; i++)
                    d[(y + j) * 16 + x + i] = Over(p[(ov + j) * N + ou + i], p[(v + j) * N + u + i] | 0xFF000000);
            };
            put(8, 8, 40, 8, 4, 0, 8, 8);
            put(20, 20, 20, 36, 4, 8, 8, 12);
            put(44, 20, 44, 36, 4 - a, 8, a, 12);
            put(36, 52, 52, 52, 12, 8, a, 12);
            put(4, 20, 4, 36, 4, 20, 4, 12);
            put(20, 52, 4, 52, 8, 20, 4, 12);
            return Make(d, 16, 32);
        }

        // ---------- 3D ----------
        public static Model3D Model(uint[] p, bool slim)
        {
            int a = slim ? 3 : 4;
            double ax = 4 + a / 2.0;
            var low = new MeshGeometry3D(); var top = new MeshGeometry3D();
            Box(low, 0, 0, 8, 8, 8, 0, 28, 0); Box(top, 32, 0, 8, 8, 8, 0, 28, 0.5);
            Box(low, 16, 16, 8, 12, 4, 0, 18, 0); Box(top, 16, 32, 8, 12, 4, 0, 18, 0.25);
            Box(low, 40, 16, a, 12, 4, -ax, 18, 0); Box(top, 40, 32, a, 12, 4, -ax, 18, 0.25);
            Box(low, 32, 48, a, 12, 4, ax, 18, 0); Box(top, 48, 48, a, 12, 4, ax, 18, 0.25);
            Box(low, 0, 16, 4, 12, 4, -2, 6, 0); Box(top, 0, 32, 4, 12, 4, -2, 6, 0.24);
            Box(low, 16, 48, 4, 12, 4, 2, 6, 0); Box(top, 0, 48, 4, 12, 4, 2, 6, 0.24);
            var g = new Model3DGroup();
            g.Children.Add(new GeometryModel3D(low, new DiffuseMaterial(Texture(p, true))));
            g.Children.Add(new GeometryModel3D(top, new DiffuseMaterial(Texture(p, false))));   // camada de fora por ultimo (tem transparencia)
            g.Freeze();
            return g;
        }

        // aumenta 8x para os quadradinhos nao ficarem borrados
        static Brush Texture(uint[] p, bool opaque)
        {
            const int K = 8;
            var d = new uint[N * K * N * K];
            for (int y = 0; y < N * K; y++) for (int x = 0; x < N * K; x++)
                d[y * N * K + x] = p[y / K * N + x / K] | (opaque ? 0xFF000000u : 0u);
            var b = new ImageBrush(Make(d, N * K, N * K)) { ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, 1, 1), Stretch = Stretch.Fill };
            b.Freeze();
            return b;
        }

        static void Box(MeshGeometry3D m, int u, int v, int w, int h, int d, double cx, double cy, double grow)
        {
            double x0 = cx - w / 2.0 - grow, x1 = cx + w / 2.0 + grow, y0 = cy - h / 2.0 - grow, y1 = cy + h / 2.0 + grow, z0 = -d / 2.0 - grow, z1 = d / 2.0 + grow;
            Quad(m, u + d, v + d, w, h, P(x0, y1, z1), P(x1, y1, z1), P(x1, y0, z1), P(x0, y0, z1));                 // frente
            Quad(m, u + 2 * d + w, v + d, w, h, P(x1, y1, z0), P(x0, y1, z0), P(x0, y0, z0), P(x1, y0, z0));         // costas
            Quad(m, u, v + d, d, h, P(x0, y1, z0), P(x0, y1, z1), P(x0, y0, z1), P(x0, y0, z0));                     // lado direito
            Quad(m, u + d + w, v + d, d, h, P(x1, y1, z1), P(x1, y1, z0), P(x1, y0, z0), P(x1, y0, z1));             // lado esquerdo
            Quad(m, u + d, v, w, d, P(x0, y1, z0), P(x1, y1, z0), P(x1, y1, z1), P(x0, y1, z1));                     // cima
            Quad(m, u + d + w, v, w, d, P(x0, y0, z1), P(x1, y0, z1), P(x1, y0, z0), P(x0, y0, z0));                 // baixo
        }
        static Point3D P(double x, double y, double z) { return new Point3D(x, y, z); }

        // cantos: cima-esquerda, cima-direita, baixo-direita, baixo-esquerda (olhando de fora)
        static void Quad(MeshGeometry3D m, double u, double v, double w, double h, Point3D a, Point3D b, Point3D c, Point3D d)
        {
            const double e = 0.03;
            int i = m.Positions.Count;
            var n = Vector3D.CrossProduct(d - a, b - a); n.Normalize();
            foreach (var p in new[] { a, b, c, d }) { m.Positions.Add(p); m.Normals.Add(n); }
            m.TextureCoordinates.Add(new Point((u + e) / N, (v + e) / N));
            m.TextureCoordinates.Add(new Point((u + w - e) / N, (v + e) / N));
            m.TextureCoordinates.Add(new Point((u + w - e) / N, (v + h - e) / N));
            m.TextureCoordinates.Add(new Point((u + e) / N, (v + h - e) / N));
            foreach (int t in new[] { 0, 3, 2, 0, 2, 1 }) m.TriangleIndices.Add(i + t);
        }
    }
}
