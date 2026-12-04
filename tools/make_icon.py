# desenha o icone (bau estilo pixel) em varios tamanhos -> icon.ico + docs/icon.png
import sys, os
from PIL import Image, ImageDraw
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
def chest(n):
    g = 16; im = Image.new("RGBA", (g, g), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    wood, dark, light, metal, edge = (176, 112, 52), (110, 66, 28), (205, 140, 72), (230, 200, 90), (60, 36, 16)
    d.rectangle([1, 3, 14, 14], fill=wood, outline=edge)          # corpo
    d.rectangle([1, 3, 14, 7], fill=light, outline=edge)          # tampa
    d.line([2, 8, 13, 8], fill=dark)                               # sombra da tampa
    d.line([2, 13, 13, 13], fill=dark)
    d.rectangle([6, 6, 9, 10], fill=metal, outline=edge)           # fecho
    d.point([7, 8], fill=edge); d.point([8, 8], fill=edge)
    d.rectangle([2, 4, 4, 4], fill=(120, 200, 110))               # "mod" verde na tampa
    d.rectangle([11, 4, 13, 4], fill=(90, 160, 230))
    return im.resize((n, n), Image.NEAREST)
big = chest(256)
big.save(os.path.join(root, "icon.ico"), sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)])
big.save(os.path.join(root, "docs", "icon.png"))
print("ok")
