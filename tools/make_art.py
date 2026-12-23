# desenha o cenario (pixel art propria, 240x96) de cada modpack -> src/art/<id>.png
import os, random, math
from PIL import Image, ImageDraw
OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "src", "art")
W, H = 240, 96
def sky(cols):
    im = Image.new("RGB", (W, H)); d = ImageDraw.Draw(im); n = len(cols)
    for i, c in enumerate(cols): d.rectangle([0, i * H // n, W, (i + 1) * H // n], fill=c)
    return im, d
def ridge(d, base, amp, step, col, seed, cap=None, peak=1):
    r = random.Random(seed); a, b = r.random() * 9, r.random() * 9
    for x in range(0, W, step):
        t = abs(math.sin(x / 31 + a)) ** peak * .65 + abs(math.sin(x / 13 + b)) * .35
        y = int(base - amp * t) // step * step
        d.rectangle([x, y, x + step - 1, H], fill=col)
        if cap: d.rectangle([x, y, x + step - 1, y + cap[1] - 1], fill=cap[0])
def cloud(d, x, y, c):
    d.rectangle([x, y, x + 22, y + 3], fill=c); d.rectangle([x + 5, y - 3, x + 16, y], fill=c)
def tree(d, x, y, leaf, dark, trunk=(92, 62, 38), s=1):
    d.rectangle([x - 1, y - 8 * s, x + 1, y], fill=trunk)
    d.rectangle([x - 6 * s, y - 15 * s, x + 6 * s, y - 7 * s], fill=leaf); d.rectangle([x - 4 * s, y - 19 * s, x + 4 * s, y - 15 * s], fill=leaf)
    d.rectangle([x - 6 * s, y - 9 * s, x + 6 * s, y - 7 * s], fill=dark)
def pine(d, x, y, c):
    for i in range(4): d.rectangle([x - 1 - i * 2, y - 18 + i * 4, x + 1 + i * 2, y - 15 + i * 4], fill=c)
    d.rectangle([x, y - 2, x, y], fill=(70, 48, 32))
def stars(d, n, seed, h, c=(230, 230, 255)):
    r = random.Random(seed)
    for _ in range(n): d.point([r.randrange(W), r.randrange(h)], fill=c)

def cobbleverse():
    im, d = sky([(96, 178, 228), (118, 192, 234), (146, 206, 238), (178, 220, 240)])
    d.rectangle([196, 10, 209, 23], fill=(255, 236, 150))
    for x, y in ((30, 18), (104, 12), (150, 26)): cloud(d, x, y, (240, 248, 252))
    ridge(d, 66, 20, 4, (112, 170, 160), 3); ridge(d, 76, 14, 3, (84, 156, 96), 8)
    d.rectangle([0, 76, W, H], fill=(104, 184, 88)); d.rectangle([0, 76, W, 77], fill=(134, 208, 106))
    d.rectangle([150, 50, 194, 78], fill=(236, 232, 222)); d.rectangle([146, 42, 198, 51], fill=(214, 84, 76)); d.rectangle([146, 50, 198, 51], fill=(166, 58, 56))
    d.rectangle([168, 64, 177, 78], fill=(92, 130, 170)); d.rectangle([154, 58, 162, 66], fill=(142, 204, 230)); d.rectangle([183, 58, 190, 66], fill=(142, 204, 230))
    for x in (134, 212, 230): tree(d, x, 80, (62, 146, 74), (46, 116, 60))
    r = random.Random(4)
    for _ in range(46):
        x, y = r.randrange(W), r.randrange(80, H); d.line([x, y, x, y + 1], fill=r.choice([(74, 150, 66), (74, 150, 66), (250, 222, 110), (240, 130, 140)]))
    for x, c in ((112, (246, 206, 74)), (206, (110, 190, 226))):      # bichinhos inventados
        d.rectangle([x, 81, x + 8, 88], fill=c); d.rectangle([x, 77, x + 1, 81], fill=c); d.rectangle([x + 7, 77, x + 8, 81], fill=c)
        d.point([x + 2, 83], fill=(30, 30, 40)); d.point([x + 6, 83], fill=(30, 30, 40))
    return im
def homestead():
    im, d = sky([(242, 158, 96), (246, 178, 108), (250, 198, 124), (252, 216, 148)])
    d.rectangle([112, 34, 130, 52], fill=(255, 240, 186))
    for x, y in ((20, 20), (160, 14)): cloud(d, x, y, (255, 226, 184))
    ridge(d, 66, 18, 4, (188, 124, 92), 5); ridge(d, 72, 12, 3, (138, 118, 70), 2)
    d.rectangle([0, 72, W, H], fill=(112, 134, 60)); d.rectangle([0, 72, W, 73], fill=(140, 160, 74))
    for i in range(11): d.rectangle([160 - i, 32 + i * 2, 186 + i, 34 + i * 2], fill=(150, 62, 48) if i % 2 else (168, 74, 56))
    d.rectangle([154, 53, 192, 76], fill=(206, 164, 112)); d.rectangle([154, 53, 155, 76], fill=(116, 76, 46)); d.rectangle([191, 53, 192, 76], fill=(116, 76, 46))
    d.rectangle([169, 62, 177, 76], fill=(100, 64, 40)); d.rectangle([159, 60, 165, 66], fill=(255, 232, 140)); d.rectangle([181, 60, 187, 66], fill=(255, 232, 140))
    d.rectangle([179, 26, 183, 38], fill=(120, 100, 92))
    for i, y in enumerate((21, 16, 11)): d.rectangle([181 + i * 2, y, 184 + i * 3, y + 2], fill=(248, 220, 190))
    tree(d, 138, 76, (190, 116, 48), (150, 86, 38)); tree(d, 210, 78, (206, 142, 56), (164, 104, 42))
    for x in range(98, 238, 3):
        for y in (86, 92):
            d.line([x + (y == 92), y - 4, x + (y == 92), y + 3], fill=(226, 184, 74)); d.point([x + (y == 92), y - 5], fill=(250, 220, 120))
    return im
def landscapes():
    im, d = sky([(62, 118, 168), (92, 152, 190), (134, 184, 204), (182, 212, 210), (226, 222, 196)])
    cloud(d, 60, 16, (220, 234, 238)); cloud(d, 130, 22, (220, 234, 238))
    for cx, top, w, c, s in ((190, 14, 60, (92, 116, 140), (124, 148, 170)), (136, 28, 46, (104, 130, 150), (136, 160, 178)), (60, 38, 50, (116, 142, 158), (142, 166, 178))):
        for y in range(top, 80, 2):
            k = (y - top) * w // 66; d.rectangle([cx - k, y, cx + k, y + 1], fill=c); d.rectangle([cx, y, cx + k, y + 1], fill=s)
            if y < top + 14: d.rectangle([cx - k, y, cx + k, y + 1], fill=(244, 248, 250)); d.rectangle([cx - k, y, cx - k // 3, y + 1], fill=(206, 222, 234))
    ridge(d, 78, 12, 3, (58, 106, 84), 6)
    d.rectangle([0, 74, W, 84], fill=(74, 150, 178))
    r = random.Random(9)
    for _ in range(30):
        x = r.randrange(W); y = r.randrange(75, 84); d.line([x, y, x + r.randrange(3, 9), y], fill=(134, 194, 210))
    d.rectangle([0, 84, W, H], fill=(52, 98, 70)); d.rectangle([0, 84, W, 85], fill=(78, 128, 84))
    for x in (104, 118, 160, 174, 216, 226, 236): pine(d, x, 88 + x % 5, (34, 76, 60) if x % 4 else (44, 90, 66))
    return im
def medievalmc():
    im, d = sky([(48, 40, 84), (76, 56, 108), (120, 78, 124), (172, 104, 122), (222, 146, 118)])
    stars(d, 40, 2, 40); d.rectangle([98, 12, 108, 22], fill=(250, 236, 206)); d.rectangle([102, 12, 110, 19], fill=(48, 40, 84))
    ridge(d, 74, 22, 4, (84, 62, 100), 7)
    st, sh, li = (112, 106, 130), (82, 76, 102), (136, 130, 152)
    def tower(x, y, w, b=82):
        d.rectangle([x, y, x + w, b], fill=st); d.rectangle([x + w - 3, y, x + w, b], fill=sh); d.rectangle([x, y, x + 1, b], fill=li)
        for i in range(x - 1, x + w + 1, 4): d.rectangle([i, y - 4, i + 1, y], fill=st)
        d.rectangle([x + w // 2, y + 8, x + w // 2 + 1, y + 13], fill=(255, 206, 110))
    d.rectangle([144, 56, 208, 82], fill=st)
    for i in range(144, 208, 4): d.rectangle([i, 53, i + 1, 56], fill=st)
    for y in range(60, 82, 4):
        for x in range(146 + y % 8, 206, 8): d.line([x, y, x + 3, y], fill=sh)
    tower(136, 38, 12); tower(204, 38, 12); tower(168, 24, 16)
    d.rectangle([171, 68, 181, 82], fill=(52, 36, 40)); d.rectangle([173, 66, 179, 68], fill=(52, 36, 40))
    for x, y in ((142, 24), (210, 24), (176, 10)):
        d.line([x, y, x, y + 10], fill=(60, 48, 60)); d.rectangle([x + 1, y, x + 8, y + 4], fill=(206, 70, 74)); d.point([x + 8, y + 2], fill=(120, 78, 124))
    d.rectangle([0, 82, W, H], fill=(58, 70, 66)); d.rectangle([0, 82, W, 83], fill=(82, 98, 84))
    d.polygon([(171, 82), (181, 82), (200, 96), (150, 96)], fill=(122, 104, 96))
    for x in (110, 122, 226, 236): pine(d, x, 88, (40, 48, 58))
    return im
def prominence():
    im, d = sky([(18, 26, 52), (22, 40, 68), (28, 58, 84), (38, 80, 98), (56, 106, 110)])
    stars(d, 80, 5, 70)
    for x, y in ((34, 14), (120, 10), (222, 30)): d.line([x - 1, y, x + 1, y], fill="white"); d.line([x, y - 1, x, y + 1], fill="white")
    d.ellipse([186, 6, 214, 34], fill=(196, 232, 222)); d.rectangle([194, 13, 198, 16], fill=(164, 206, 200)); d.rectangle([203, 21, 208, 25], fill=(164, 206, 200))
    ridge(d, 92, 16, 4, (24, 50, 66), 4)
    def isle(x, y, w, g=(78, 176, 128)):
        d.rectangle([x, y, x + w, y + 2], fill=g)
        for i in range(w // 4): d.rectangle([x + i * 2, y + 3 + i * 2, x + w - i * 2, y + 4 + i * 2], fill=(72, 72, 100) if i % 2 else (88, 84, 116))
    isle(128, 58, 72); isle(210, 52, 24); isle(94, 44, 22)
    tree(d, 104, 44, (98, 206, 160), (66, 160, 130)); tree(d, 222, 52, (98, 206, 160), (66, 160, 130)); tree(d, 142, 58, (98, 206, 160), (66, 160, 130))
    d.rectangle([164, 28, 176, 58], fill=(120, 124, 156)); d.rectangle([173, 28, 176, 58], fill=(92, 94, 128)); d.rectangle([162, 26, 178, 29], fill=(142, 146, 178))
    for i in range(6): d.rectangle([164 + i, 24 - i * 2, 176 - i, 26 - i * 2], fill=(110, 82, 170))
    d.rectangle([169, 34, 171, 39], fill=(140, 250, 220)); d.rectangle([168, 50, 172, 58], fill=(48, 44, 70))
    for x, y in ((186, 46), (190, 40), (156, 40), (152, 48)): d.rectangle([x, y, x + 1, y + 2], fill=(150, 255, 226))
    return im
def padrao():
    im, d = sky([(74, 100, 130), (92, 122, 150), (116, 146, 168), (146, 172, 186)])
    cloud(d, 50, 18, (196, 212, 222)); cloud(d, 170, 14, (196, 212, 222))
    ridge(d, 72, 20, 4, (92, 116, 128), 3)
    d.rectangle([0, 72, W, H], fill=(124, 90, 64)); d.rectangle([0, 72, W, 77], fill=(98, 158, 82))
    r = random.Random(1)
    for _ in range(90):
        x, y = r.randrange(0, W, 2), r.randrange(80, H, 2); d.rectangle([x, y, x + 1, y + 1], fill=r.choice([(106, 76, 54), (140, 104, 74)]))
    for x in (130, 160, 214): tree(d, x, 72, (76, 140, 74), (58, 112, 60))
    return im
os.makedirs(OUT, exist_ok=True)
ims = [("cobbleverse", cobbleverse), ("homestead", homestead), ("landscapes", landscapes), ("medievalmc", medievalmc), ("prominence", prominence), ("padrao", padrao)]
for n, f in ims: f().save(os.path.join(OUT, n + ".png"), optimize=True)
import sys
if len(sys.argv) > 1:
    s = Image.new("RGB", (W * 2 + 8, H * 3 + 16))
    for i, (n, _) in enumerate(ims): s.paste(Image.open(os.path.join(OUT, n + ".png")), (i % 2 * (W + 8), i // 2 * (H + 8)))
    s.resize((s.width * 2, s.height * 2), Image.NEAREST).save(sys.argv[1])
