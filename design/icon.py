# Значок Клацка: рамка выделения и щелчок. Рисует все файлы значков.
# Нужен Pillow. Запуск из корня репозитория: python design/icon.py
import io, struct
from PIL import Image, ImageDraw
W = (255, 255, 255, 255)

def base(c1, c2, S):
    g = Image.new('RGBA', (1, S))
    for y in range(S):
        t = y / (S - 1); g.putpixel((0, y), tuple(round(a + (b - a) * t) for a, b in zip(c1, c2)) + (255,))
    m = Image.new('L', (S, S), 0); ImageDraw.Draw(m).rounded_rectangle((0, 0, S - 1, S - 1), S * .225, fill=255)
    out = Image.new('RGBA', (S, S), (0, 0, 0, 0)); out.paste(g.resize((S, S)), (0, 0), m); return out

def line(d, pts, w, c, S):
    p = [(x * S, y * S) for x, y in pts]; r = w * S / 2
    d.line(p, fill=c, width=round(w * S), joint='curve')
    for x, y in p: d.ellipse((x - r, y - r, x + r, y + r), fill=c)

def poly(d, pts, c, S): d.polygon([(x * S, y * S) for x, y in pts], fill=c)

def draw(S):   # уголки рамки и курсор
    im = base((255, 122, 61), (240, 62, 62), S); d = ImageDraw.Draw(im); w = .085
    line(d, [(.20, .43), (.20, .20), (.43, .20)], w, W, S)
    line(d, [(.63, .20), (.80, .20), (.80, .37)], w, W, S)
    line(d, [(.20, .63), (.20, .80), (.37, .80)], w, W, S)
    poly(d, [(.42, .40), (.86, .59), (.67, .67), (.59, .86)], W, S)
    return im

def render(size):
    return draw(max(1024, size * 4)).resize((size, size), Image.LANCZOS)

def png(size):
    b = io.BytesIO(); render(size).save(b, 'PNG', optimize=True); return b.getvalue()

for s in (16, 32, 64, 256):
    open('cross/Screenshoter/Assets/icon-%d.png' % s, 'wb').write(png(s))
open('cross/packaging/macos/icon-1024.png', 'wb').write(png(1024))

sizes = (16, 20, 24, 32, 48, 64, 256)
data = [png(s) for s in sizes]
head, off = struct.pack('<HHH', 0, 1, len(sizes)), 6 + 16 * len(sizes)
for s, d in zip(sizes, data):
    head += struct.pack('<BBBBHHII', s % 256, s % 256, 0, 0, 1, 32, len(d), off); off += len(d)
open('src/app.ico', 'wb').write(head + b''.join(data))
