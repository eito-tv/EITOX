"""Banner de Inicio de EITOX en pixel art (arte original de EITO).

Genera las propuestas del banner con el kit de escenarios procedurales de la biblioteca de pixel art de
EITO (06_Sprites8bits/_herramientas/kit_3D). El kit se importa; no se copia en este repositorio.

Uso:
    python scripts/arte/banner_eitox.py --kit "<biblioteca>/_herramientas/kit_3D" --out docs/planes/banner-propuestas
    python scripts/arte/banner_eitox.py --kit "<...>/kit_3D" --final   (recurso de la app, propuesta elegida)
    (o la variable de entorno L4D_KIT en lugar de --kit)

El kit encuentra los sprites por su cuenta (variable L4D_LIB o su ruta por defecto).

Reglas que cumple el script:
- Una sola escala de pixel entero (SCALE) para todo el banner, vecino mas cercano.
- Sin desenfoque ni suavizado: el kit suaviza sus capas con GaussianBlur y rotula con texto antialias;
  aqui se desactivan las dos cosas antes de llamarlo. La luz y la niebla van en escalones con tramado
  ordenado (Bayer 4x4), no en degradados suaves.
- Sin reduccion automatica de paleta: colores del kit y acentos EITO puestos a mano.
- Infectados: solo comunes genericos de la biblioteca, en silueta. Nada de supervivientes,
  especiales ni poco comunes; nada de logos, tipografias ni texturas del juego.
"""
import argparse
import math
import os
import random
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ART_W, ART_H = 928, 116      # lienzo de arte, 8:1
SCALE = 4                    # salida 3712 x 464. En Inicio se muestra a 232 DIP de alto: x2 a 100 %, x3 a 150 %, x4 a 200 %
SIDEWALK, CURB, STREET = 88, 96, 98   # filas: pie de las fachadas, bordillo, calle
SKY_TOP = 230                # fila de midfar_layer del kit que cae arriba del banner (deja ver azoteas y cielo)

# Marca EITO (eito-tv.github.io, css/style.css)
EITO_BG = (5, 7, 13)
EITO_TEXT = (244, 247, 253)
EITO_RED = (255, 42, 61)
EITO_RGB = [(255, 23, 68), (255, 138, 0), (255, 230, 0), (57, 255, 20),
            (0, 245, 255), (22, 119, 255), (138, 43, 255), (255, 0, 184)]

FOG = (30, 42, 50)
AMB = (6, 14, 18)            # color de la oscuridad del kit (TEAL_AMB)
SIL = (7, 9, 15)             # silueta de los infectados
BAYER = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]], np.float32) / 16.0

kit = None                   # modulo nomercy del kit (piezas laterales), cargado por load_kit()
core = None


# ---------------------------------------------------------------- carga del kit
class _NoBlur(ImageFilter.MultibandFilter):
    """Sustituto de GaussianBlur: devuelve la imagen igual (integridad del pixel)."""
    name = 'NoBlur'

    def __init__(self, radius=0):
        self.radius = radius

    def filter(self, image):
        return image.copy()


def load_kit(path):
    global kit, core
    if not os.path.isfile(os.path.join(path, 'lat_sets.py')):
        sys.exit(f'No encuentro lat_sets.py en {path}. Pasa --kit con la carpeta kit_3D de la biblioteca.')
    ImageFilter.GaussianBlur = _NoBlur
    _draw = ImageDraw.Draw

    def draw_1bit(im, mode=None):
        d = _draw(im, mode)
        d.fontmode = '1'     # texto sin antialias
        return d
    ImageDraw.Draw = draw_1bit
    sys.path.insert(0, path)
    import lat_sets          # escenarios laterales del kit (reexporta nomercy y core)
    import nomercy
    import core as _core
    kit, core = nomercy, _core
    return lat_sets


# ---------------------------------------------------------------- utilidades de pixel
def arr(im):
    return np.asarray(im.convert('RGBA')).astype(np.float32)


def bayer(h, w, ox=0, oy=0):
    return np.tile(BAYER, (h // 4 + 2, w // 4 + 2))[oy % 4:oy % 4 + h, ox % 4:ox % 4 + w]


def quantize(v, levels):
    """v en 0..1 -> escalones con tramado ordenado."""
    h, w = v.shape
    return np.clip(np.floor(v * levels + bayer(h, w)), 0, levels) / levels


def sky(stops, w=ART_W, h=ART_H):
    """Cielo por bandas: entre dos colores de parada se trama, no se interpola."""
    out = np.zeros((h, w, 3), np.uint8)
    for y in range(h):
        for (y0, c0), (y1, c1) in zip(stops, stops[1:]):
            if y0 <= y <= y1:
                u = (y - y0) / max(1, y1 - y0)
                pick = bayer(1, w, 0, y)[0] < u
                out[y] = np.where(pick[:, None], np.array(c1, np.uint8), np.array(c0, np.uint8))
                break
        else:
            out[y] = stops[-1][1]
    return Image.fromarray(out, 'RGB').convert('RGBA')


def tint(layer, col, k):
    """Mezcla fija hacia un color (profundidad atmosferica). Conserva la transparencia."""
    a = arr(layer)
    a[..., :3] = a[..., :3] * (1 - k) + np.array(col, np.float32) * k
    return Image.fromarray(a.clip(0, 255).astype(np.uint8), 'RGBA')


def darken(layer, lights, ambient=0.78, col=AMB, levels=4):
    """Noche del kit (lightmap) en escalones: oscuridad 'ambient' con huecos donde hay luz."""
    a = arr(layer)
    h, w = a.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    lit = np.zeros((h, w), np.float32)
    for cx, cy, rx, ry, s in lights:
        d = np.sqrt(((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2)
        lit = np.maximum(lit, np.clip(1 - d, 0, 1) * s)
    k = quantize(1 - lit, levels) * ambient
    a[..., :3] = a[..., :3] * (1 - k[..., None]) + np.array(col, np.float32) * k[..., None]
    return Image.fromarray(a.clip(0, 255).astype(np.uint8), 'RGBA')


def glow(size, cx, cy, rx, ry, col, amax, levels=4):
    """Resplandor de color en escalones (glowlayer del kit sin desenfoque)."""
    w, h = size
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    d = np.sqrt(((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2)
    v = quantize(np.clip(1 - d, 0, 1), levels)
    out = np.zeros((h, w, 4), np.float32)
    out[..., :3] = col
    out[..., 3] = v * amax * 255
    return Image.fromarray(out.astype(np.uint8), 'RGBA')


def fog_band(cv, y0, y1, amax, col=FOG, peak=0.55, levels=4, x0=0, x1=ART_W):
    h = y1 - y0
    u = np.linspace(0, 1, h)[:, None]
    prof = np.clip(1 - np.abs(u - peak) / max(peak, 1 - peak), 0, 1) * np.ones((1, x1 - x0))
    v = quantize(prof, levels) * amax
    out = np.zeros((h, x1 - x0, 4), np.float32)
    out[..., :3] = col
    out[..., 3] = v * 255
    cv.alpha_composite(Image.fromarray(out.astype(np.uint8), 'RGBA'), (x0, y0))


def silhouette(spr, fill=SIL, rim=None, rim2=None):
    """Sprite de la biblioteca -> silueta plana con borde de luz (rim) a la derecha y arriba."""
    m = np.asarray(spr)[..., 3] > 40
    out = np.zeros(m.shape + (4,), np.uint8)
    out[m] = fill + (255,)
    if rim:
        right = m & ~np.roll(m, -1, axis=1)
        out[right] = rim + (255,)
    if rim2:
        top = m & ~np.roll(m, 1, axis=0)
        out[top & ~right if rim else top] = rim2 + (255,)
    im = Image.fromarray(out, 'RGBA')
    return im.crop(im.getbbox())


def common(v, anim, k):
    return core.COM(v, anim)[k]


def put_feet(cv, spr, x, yfeet):
    """Coloca un sprite recortado con los pies en (x, yfeet)."""
    cv.alpha_composite(spr, (int(x - spr.width // 2), int(yfeet - spr.height)))


def tiny_infected(d, x, yf, h, col, rng):
    """Infectado comun lejano dibujado a su escala (sin reducir sprites): torso inclinado, brazos al frente."""
    hip = (x, yf - int(h * 0.45))
    sh = (x + max(1, int(h * 0.18)), yf - int(h * 0.80))
    wd = max(1, h // 7)
    d.line((hip, sh), fill=col, width=wd)
    r = max(1, h // 9)
    d.rectangle((sh[0] - r + 1, sh[1] - 2 * r - 1, sh[0] + r + 1, sh[1] - 1), fill=col)
    st = rng.randint(1, max(2, h // 5))
    d.line((hip, (x - st, yf)), fill=col, width=max(1, wd - 1))
    d.line((hip, (x + st, yf)), fill=col, width=max(1, wd - 1))
    reach = rng.randint(h // 4, h // 3 + 1)
    d.line((sh, (sh[0] + reach, sh[1] + rng.randint(0, h // 6))), fill=col, width=1)
    if rng.random() < 0.6:
        d.line(((sh[0] - 1, sh[1] + 1), (sh[0] + reach - 1, sh[1] + h // 5)), fill=col, width=1)


def paint(text, size, col, rng, drips=0.12, wobble=0.15):
    """Pintada a mano: texto en fuente pixel (OFL); cada letra con su propio salto de altura y
    separacion (pulso irregular sin deformar el glifo) y chorreones."""
    f = ImageFont.truetype(core.FONT, size)
    w, h = int(f.getlength(text)) + len(text) + 2, size * 2 + 2
    m = Image.new('L', (w, h), 0)
    md = ImageDraw.Draw(m)
    x, off = 0, 0
    for ch in text:
        if rng.random() < wobble * 3:
            off = max(-1, min(1, off + rng.choice((-1, 1))))
        md.text((x, 2 + off), ch, font=f, fill=255)
        x += int(f.getlength(ch)) + (1 if rng.random() < wobble else 0)
    out = np.asarray(m) > 0
    out = out.copy()
    for x in range(w):
        ys = np.nonzero(out[:, x])[0]
        if len(ys) and rng.random() < drips:
            y = ys.max()
            out[y:min(h, y + rng.randint(2, max(3, size // 2))), x] = True
    img = np.zeros(out.shape + (4,), np.uint8)
    img[out] = col + (255,)
    im = Image.fromarray(img, 'RGBA')
    return im.crop(im.getbbox())


def rgb_stripe(d, x, y, seg=5, hgt=2, rng=None):
    """Acento EITO: franja de spray con el degradado RGB de la marca, en segmentos planos."""
    for k, c in enumerate(EITO_RGB):
        j = rng.randint(-1, 1) if rng else 0
        d.rectangle((x + k * seg, y + j, x + (k + 1) * seg - 1, y + j + hgt - 1), fill=c + (255,))


def tally(d, x, y, groups, col, h=7):
    for g in range(groups):
        gx = x + g * 9
        for k in range(4):
            d.line((gx + k * 2, y, gx + k * 2, y + h), fill=col)
        d.line((gx - 1, y + h - 1, gx + 7, y + 1), fill=col)


def arrow(d, x0, x1, y, col, w=2):
    d.line((x0, y, x1, y), fill=col, width=w)
    s = 1 if x1 > x0 else -1
    d.polygon([(x1 + 3 * s, y), (x1 - 3 * s, y - 4), (x1 - 3 * s, y + 4)], fill=col)


# ---------------------------------------------------------------- piezas propias del banner
def safe_door(d, x, base, w=40, h=69):
    """La puerta de los refugios de Left 4 Dead 2 en pequeno (dibujo propio): la misma de la entrada de la aplicacion
    (puerta_refugio, en escenarios.py), con su franja de peligro, los barrotes, la tranca, EXIT y los listones."""
    claro, medio, oscuro, acero = (205, 194, 171, 255), (162, 150, 127, 255), (74, 66, 58, 255), (108, 97, 83, 255)
    rojo, rojo2, tinta = (178, 60, 43, 255), (143, 47, 37, 255), (38, 32, 38, 255)
    top, der = base - h, x + w

    def fila(v):
        return top + round(v * h / 69)

    def liston(x0, y0, x1, y1):
        d.rectangle((x0, y0, x1, y1), fill=medio)
        d.line((x0, y0, x1, y0), fill=claro)
        d.line((x0, y1 + 1, x1, y1 + 1), fill=oscuro)

    d.rectangle((x - 4, top - 4, der + 4, base), fill=(34, 34, 38, 255))
    d.rectangle((x, top, der, base), fill=acero, outline=(18, 20, 20, 255))
    for y0, y1 in ((11, 38), (39, 48), (51, 58), (61, 66)):      # planchas rojas, con la pintura gastada por las orillas
        d.rectangle((x + 6, fila(y0), der - 6, fila(y1)), fill=rojo)
        for k, y in enumerate(range(fila(y0), fila(y1) + 1)):
            d.line((x + 6, y, x + 6 + (k * 5) % 4, y), fill=acero)
            d.line((der - 6 - (k * 3) % 4, y, der - 6, y), fill=acero)
            if k % 3 == 1:
                d.line((x + 14 + (k * 7) % 9, y, x + 19 + (k * 7) % 9, y), fill=rojo2)
    d.rectangle((x + 5, fila(5), der - 5, fila(9)), fill=tinta)  # franja de peligro
    for y in range(fila(5), fila(9) + 1):
        for px in range(x + 5, der - 4):
            if (px + y) % 8 < 4:
                d.point((px, y), fill=(217, 168, 52, 255))
    d.rectangle((x + 9, fila(14), der - 9, fila(33)), fill=(14, 16, 18, 255), outline=claro)
    for bx in range(x + 12, der - 10, 4):
        d.line((bx, fila(15), bx, fila(32)), fill=medio)
    d.line((x + 7, fila(23), der - 7, fila(23)), fill=claro)
    liston(x + 1, top + 1, der - 1, fila(4) - 1)                 # marco
    for px in (x + 1, der - 4):
        d.rectangle((px, fila(5), px + 3, base - 1), fill=medio)
        d.line((px, fila(5), px, base - 1), fill=claro)
        for ry in range(fila(8), base - 2, 9):
            d.point((px + 2, ry), fill=(239, 232, 216, 255))
    for y in (49, 59):
        liston(x + 2, fila(y), der - 2, fila(y) + 1)
    liston(x + 1, base - 3, der - 1, base - 1)
    d.line((der - 13, fila(2), der - 2, fila(10)), fill=oscuro, width=4)      # refuerzo torcido
    d.line((der - 13, fila(1), der - 2, fila(9)), fill=claro, width=2)
    liston(x, fila(35), der, fila(36))                                      # la tranca y sus agarres
    for px in (x + 6, der - 8):
        d.rectangle((px, fila(33), px + 2, fila(40)), fill=medio, outline=oscuro)
    cx = x + w // 2                                                          # EXIT
    d.rectangle((cx - 9, fila(39), cx + 9, fila(39) + 8), fill=(168, 48, 31, 255), outline=(221, 211, 189, 255))
    for k, letra in enumerate(('111100110100111', '101101010101101', '111010010010111', '111010010010010')):
        for n, c in enumerate(letra):
            if c == '1':
                d.point((cx - 7 + k * 4 + n % 3, fila(39) + 2 + n // 3), fill=(239, 231, 211, 255))


def red_lamp(d, x, y):
    """Luz roja de emergencia enjaulada (emisor, se dibuja al final)."""
    d.rectangle((x - 5, y - 1, x + 5, y + 5), fill=(26, 26, 28, 255))
    d.rectangle((x - 3, y + 1, x + 3, y + 4), fill=EITO_RED + (255,))
    d.rectangle((x - 1, y + 2, x + 1, y + 3), fill=(255, 170, 176, 255))
    for cx in (x - 3, x, x + 3):
        d.line((cx, y + 1, cx, y + 5), fill=(26, 26, 28, 255))


def street_lamp(d, x, top=18, base=STREET):
    d.rectangle((x - 1, top, x + 1, base), fill=(32, 34, 36, 255))
    d.line((x, top + 1, x + 20, top - 2), fill=(32, 34, 36, 255), width=2)
    return (x + 20, top - 1)


def lamp_head(d, p):
    x, y = p
    d.rectangle((x - 6, y - 1, x + 5, y + 1), fill=(36, 38, 40, 255))
    d.rectangle((x - 5, y + 2, x + 4, y + 3), fill=(255, 236, 180, 255))


def street(d, rng, curb_red=None):
    d.rectangle((0, SIDEWALK, ART_W, CURB - 1), fill=(88, 90, 90, 255))
    for xx in range(0, ART_W, 34):
        d.line((xx, SIDEWALK, xx - 3, CURB - 1), fill=(70, 72, 72, 255))
    d.rectangle((0, CURB, ART_W, STREET - 1), fill=(126, 126, 120, 255))
    if curb_red:
        d.rectangle((curb_red[0], CURB, curb_red[1], STREET - 1), fill=(170, 40, 34, 255))
    d.rectangle((0, STREET, ART_W, ART_H), fill=(30, 32, 36, 255))
    for _ in range(1600):
        x, y = rng.randint(0, ART_W - 1), rng.randint(STREET, ART_H - 1)
        d.point((x, y), fill=(40, 44, 48, 255) if rng.random() < .5 else (22, 24, 28, 255))
    for _ in range(7):
        x, y, w = rng.randint(20, ART_W - 20), rng.randint(STREET + 4, ART_H - 3), rng.randint(10, 26)
        d.ellipse((x - w, y - 1, x + w, y + 1), fill=(44, 58, 64, 255))
    for x in range(0, ART_W, 64):
        d.rectangle((x, 108, x + 30, 109), fill=(160, 140, 60, 255))


def skyline(cv, seed, top, mix, x_shift=0):
    """Capa lejana del kit (midfar_layer: azoteas con tanques de agua) recortada en franja."""
    far = Image.new('RGBA', (ART_W, ART_H), (0, 0, 0, 0))
    for i, x in enumerate(range(-x_shift, ART_W, 600)):
        band = kit.midfar_layer(seed + i).crop((0, top, 620, top + ART_H))
        far.alpha_composite(band, (x, 0))
    cv.alpha_composite(tint(far, FOG, mix))


def distant_horde(cv, rng, x0, x1, n, yf0, yf1, h0, h1, col):
    d = ImageDraw.Draw(cv)
    pts = sorted((rng.randint(yf0, yf1), rng.randint(x0, x1)) for _ in range(n))
    for yf, x in pts:
        u = (yf - yf0) / max(1, yf1 - yf0)
        tiny_infected(d, x, yf, int(h0 + (h1 - h0) * u), col, rng)


def wires(d, x0, x1, y, sag, col=(10, 10, 12, 255)):
    pts = [(x0 + (x1 - x0) * u, y + sag * math.sin(math.pi * u)) for u in np.linspace(0, 1, 40)]
    d.line([(round(a), round(b)) for a, b in pts], fill=col)


# ---------------------------------------------------------------- propuestas
def scene_refugio():
    """A · Refugio: calle a ras de suelo; la puerta del refugio con su luz roja es el foco."""
    rng = random.Random(11)
    cv = sky([(0, EITO_BG), (30, (9, 14, 22)), (64, (18, 28, 36)), (96, (24, 36, 44))])
    skyline(cv, seed=2, top=SKY_TOP, mix=0.55)
    fog_band(cv, 44, 96, 0.55)
    distant_horde(cv, rng, 60, 560, 34, 84, 90, 11, 16, (16, 22, 28, 255))
    fog_band(cv, 70, 100, 0.35)

    mid = Image.new('RGBA', (ART_W, ART_H), (0, 0, 0, 0))
    d = ImageDraw.Draw(mid)
    street(d, rng, curb_red=(760, 900))
    kit.bricks(d, 0, -4, 150, SIDEWALK, (60, 30, 26), (44, 22, 18))
    for wx in (14, 84):
        kit.window(d, wx, 18, 28, 34, rng.random() < 0.3)
    kit.bricks(d, 620, -4, ART_W, SIDEWALK, kit.BRICK[0], (84, 38, 30))
    d.rectangle((618, 4, ART_W, 7), fill=(70, 34, 28, 255))
    d.rectangle((618, -4, 621, SIDEWALK), fill=(50, 24, 20, 255))
    kit.window(d, 642, 14, 28, 36, False)
    for py in (20, 30, 40):          # ventana tapiada con tablones
        d.rectangle((638, py, 674, py + 4), fill=(96, 70, 46, 255), outline=(50, 36, 24, 255))
    kit.window(d, 884, 14, 28, 36, True)
    door_x = 818
    safe_door(d, door_x, SIDEWALK)
    g = paint('REFUGIO', 8, (232, 232, 226), rng, drips=0)
    mid.alpha_composite(g, (730, 40))
    arrow(d, 730, 800, 54, (232, 232, 226, 255))
    rgb_stripe(d, 730, 59, seg=8, rng=rng)
    tally(d, 870, 58, 2, (220, 220, 214, 255))
    mid.alpha_composite(paint('4 VIVOS', 8, (210, 44, 52), rng, drips=0.08), (690, 20))
    for bx in (870, 886, 902):
        d.ellipse((bx, 80, bx + 16, 94), fill=(22, 24, 26, 255), outline=(10, 10, 10, 255))
    lamp = street_lamp(d, 300)
    wires(d, -10, 620, 6, 10)
    bar = kit.police_car(d, 470, 112)
    mid = darken(mid, [(door_x + 20, 44, 140, 90, 1.0), (lamp[0], 70, 70, 55, 0.9), (bar[0], 70, 50, 26, 0.6)], ambient=0.72)
    cv.alpha_composite(mid)
    cv.alpha_composite(glow(cv.size, door_x + 20, 30, 150, 90, EITO_RED, 0.32))
    cv.alpha_composite(glow(cv.size, lamp[0], 70, 60, 50, (255, 220, 160), 0.16))
    cv.alpha_composite(glow(cv.size, bar[0] - 6, 66, 60, 26, EITO_RED, 0.22))

    put_feet(cv, silhouette(common('common_oldman', 'walk', 2), rim=(170, 30, 40)), 430, 92)
    put_feet(cv, silhouette(common('common_woman', 'walk', 1), rim=EITO_RED), 640, 93)
    put_feet(cv, silhouette(common('common_fat', 'run', 1), rim=EITO_RED, rim2=(120, 26, 34)), 712, 114)
    fog_band(cv, 96, 116, 0.30, peak=0.4)

    d = ImageDraw.Draw(cv)
    red_lamp(d, door_x + 20, 8)
    lamp_head(d, lamp)
    d.rectangle((bar[0] - 14, bar[1], bar[0] - 1, bar[1] + 3), fill=EITO_RED + (255,))
    d.rectangle((bar[0] + 1, bar[1], bar[0] + 14, bar[1] + 3), fill=(20, 30, 90, 255))
    return cv


def scene_niebla():
    """B · Niebla roja: plano abierto; la horda a contraluz de bengalas sobre una calle de coches abandonados."""
    rng = random.Random(23)
    cv = sky([(0, EITO_BG), (40, (10, 12, 22)), (80, (30, 22, 34)), (100, (44, 26, 34))])
    skyline(cv, seed=7, top=SKY_TOP + 20, mix=0.62)
    fog_band(cv, 40, 100, 0.65, col=(36, 30, 40))
    distant_horde(cv, rng, 300, 760, 40, 84, 92, 10, 17, (18, 16, 24, 255))

    mid = Image.new('RGBA', (ART_W, ART_H), (0, 0, 0, 0))
    d = ImageDraw.Draw(mid)
    street(d, rng)
    # refugio: caseta baja de hormigon a la derecha
    d.rectangle((790, 30, ART_W, SIDEWALK), fill=(92, 92, 88, 255))
    d.rectangle((788, 26, ART_W, 30), fill=(64, 64, 62, 255))
    for yy in range(36, SIDEWALK, 10):
        d.line((790, yy, ART_W, yy), fill=(80, 80, 76, 255))
    safe_door(d, 872, SIDEWALK, w=34, h=56)
    mid.alpha_composite(paint('SIGUE', 8, (230, 230, 224), rng, drips=0), (800, 42))
    mid.alpha_composite(paint('LA LUZ', 8, (230, 230, 224), rng, drips=0), (800, 54))
    arrow(d, 802, 852, 68, (230, 230, 224, 255))
    rgb_stripe(d, 802, 73, seg=6, rng=rng)
    # coches abandonados
    bar = kit.police_car(d, 560, 113)
    for cx, col in ((300, (80, 90, 110)), (700, (120, 46, 40))):
        d.rounded_rectangle((cx, 92, cx + 120, 110), 4, fill=col + (255,), outline=(8, 8, 10, 255))
        d.polygon([(cx + 26, 92), (cx + 40, 78), (cx + 86, 78), (cx + 100, 92)], fill=tuple(int(v * .7) for v in col) + (255,), outline=(8, 8, 10, 255))
        d.polygon([(cx + 32, 91), (cx + 42, 81), (cx + 60, 81), (cx + 60, 91)], fill=(40, 56, 66, 255))
        d.polygon([(cx + 64, 91), (cx + 64, 81), (cx + 84, 81), (cx + 94, 91)], fill=(40, 56, 66, 255))
        for wx in (cx + 22, cx + 98):
            d.ellipse((wx - 9, 103, wx + 9, 116), fill=(10, 10, 12, 255))
    d.line((300, 82, 420, 94), fill=(8, 8, 10, 255))      # puerta abierta / restos
    lamp = street_lamp(d, 470, top=14)
    flares = [(512, 112), (668, 114), (770, 111)]
    mid = darken(mid, [(x, y - 8, 60, 34, 0.9) for x, y in flares] + [(lamp[0], 60, 50, 46, 0.7), (889, 40, 80, 70, 0.9)], ambient=0.72)
    cv.alpha_composite(mid)
    for x, y in flares:
        cv.alpha_composite(glow(cv.size, x, y - 6, 70, 40, EITO_RED, 0.32))
    cv.alpha_composite(glow(cv.size, 889, 30, 90, 64, EITO_RED, 0.28))
    cv.alpha_composite(glow(cv.size, lamp[0], 60, 50, 40, (255, 220, 160), 0.12))

    spots = [('common_woman', 'walk', 0, 430, 111), ('common_fat', 'walk', 2, 470, 114), ('common_oldman', 'run', 1, 520, 112),
             ('common_woman', 'run', 2, 606, 113), ('common_oldman', 'walk', 0, 650, 110), ('common_fat', 'run', 0, 712, 114)]
    for v, a, k, x, y in spots:
        put_feet(cv, silhouette(common(v, a, k), rim=EITO_RED, rim2=(110, 20, 30)), x, y)
    fog_band(cv, 92, 116, 0.35, col=(40, 30, 40), peak=0.5)

    d = ImageDraw.Draw(cv)
    for x, y in flares:
        d.rectangle((x - 2, y - 1, x + 2, y), fill=(120, 20, 24, 255))
        d.rectangle((x - 1, y - 3, x + 1, y - 2), fill=(255, 200, 190, 255))
        d.point((x, y - 4), fill=EITO_RED + (255,))
    red_lamp(d, 889, 22)
    lamp_head(d, lamp)
    d.rectangle((bar[0] - 14, bar[1], bar[0] - 1, bar[1] + 3), fill=(110, 20, 24, 255))
    return cv


def scene_muro():
    """C · Muro EITOX: callejon del refugio con la marca pintada en la pared; la horda empuja la reja."""
    rng = random.Random(37)
    cv = sky([(0, EITO_BG), (36, (8, 12, 20)), (80, (16, 24, 32))])
    skyline(cv, seed=4, top=SKY_TOP - 10, mix=0.6)
    fog_band(cv, 40, 96, 0.55)
    distant_horde(cv, rng, 40, 520, 30, 84, 90, 11, 16, (16, 22, 28, 255))

    mid = Image.new('RGBA', (ART_W, ART_H), (0, 0, 0, 0))
    d = ImageDraw.Draw(mid)
    street(d, rng)
    kit.bricks(d, 360, -4, ART_W, SIDEWALK, kit.BRICK[1], (70, 34, 28))
    d.rectangle((358, -4, 362, SIDEWALK), fill=(40, 20, 16, 255))
    kit.window(d, 380, 10, 26, 30, True)
    kit.window(d, 626, 10, 26, 30, False)
    # escalera de incendios simplificada (piezas del kit a esta altura de cuadro)
    for y in (8, 46):
        d.rectangle((420, y, 500, y + 2), fill=(22, 22, 24, 255))
        for xx in range(420, 500, 5):
            d.line((xx, y - 10, xx, y), fill=(22, 22, 24, 255))
        d.line((420, y - 10, 500, y - 10), fill=(22, 22, 24, 255))
    d.line((430, 10, 490, 44), fill=(22, 22, 24, 255), width=2)
    # EITOX pintado (Press Start 2P, OFL) con chorreones y franja RGB
    big = paint('EITOX', 24, EITO_TEXT, rng, drips=0.10, wobble=0.08)
    shadow = Image.fromarray(np.where(np.asarray(big)[..., 3:4] > 0, np.array((150, 18, 30, 255), np.uint8), 0).astype(np.uint8), 'RGBA')
    mid.alpha_composite(shadow, (682, 26))
    mid.alpha_composite(big, (680, 24))
    rgb_stripe(d, 682, 58, seg=15, hgt=3, rng=rng)
    door_x = 846
    safe_door(d, door_x, SIDEWALK)
    tally(d, 802, 62, 2, (220, 220, 214, 255))
    d.rectangle((584, 66, 612, SIDEWALK), fill=(36, 70, 52, 255), outline=(14, 26, 20, 255))   # contenedor
    d.rectangle((580, 62, 616, 66), fill=(28, 54, 40, 255))
    lamp = street_lamp(d, 330, top=16)
    mid = darken(mid, [(door_x + 20, 44, 120, 80, 1.0), (730, 40, 110, 60, 0.75), (lamp[0], 60, 50, 50, 0.8)], ambient=0.72)
    cv.alpha_composite(mid)
    cv.alpha_composite(glow(cv.size, door_x + 20, 30, 140, 84, EITO_RED, 0.30))
    cv.alpha_composite(glow(cv.size, lamp[0], 60, 50, 46, (255, 220, 160), 0.14))

    for v, a, k, x, y in (('common_oldman', 'walk', 1, 360, 112), ('common_woman', 'run', 0, 414, 114), ('common_fat', 'walk', 0, 470, 113)):
        put_feet(cv, silhouette(common(v, a, k), rim=(200, 36, 50)), x, y)
    # reja de alambre en primer plano (como la del kit, en pixel duro)
    fence = Image.new('RGBA', (ART_W, ART_H), (0, 0, 0, 0))
    fd = ImageDraw.Draw(fence)
    for k in range(-20, 60):
        fd.line((300 + k * 6, 40, 300 + k * 6 + 76, ART_H), fill=(52, 56, 60, 200))
        fd.line((300 + k * 6, 40, 300 + k * 6 - 76, ART_H), fill=(52, 56, 60, 200))
    fd.rectangle((0, 0, 299, ART_H), fill=(0, 0, 0, 0))
    fd.rectangle((541, 0, ART_W, ART_H), fill=(0, 0, 0, 0))
    fd.rectangle((0, 0, ART_W, 39), fill=(0, 0, 0, 0))
    fd.rectangle((300, 38, 540, 40), fill=(30, 32, 34, 255))
    for px in (300, 420, 538):
        fd.rectangle((px, 38, px + 2, ART_H), fill=(26, 28, 30, 255))
    cv.alpha_composite(fence)
    fog_band(cv, 96, 116, 0.30, peak=0.4)

    d = ImageDraw.Draw(cv)
    red_lamp(d, door_x + 20, 8)
    lamp_head(d, lamp)
    return cv


SCENES = [('A-refugio', scene_refugio), ('B-niebla-roja', scene_niebla), ('C-muro-eitox', scene_muro)]
FINAL = 'C-muro-eitox'                                   # elegida por Eito el 2026-11-23
FINAL_PATH = 'src/ModLoader.App/Assets/banner-eitox.png'


# ---------------------------------------------------------------- salida y simulacion de Inicio
def upscale(art):
    out = art.convert('RGB').resize((art.width * SCALE, art.height * SCALE), Image.NEAREST)
    a = np.asarray(out)
    blocks = a.reshape(art.height, SCALE, art.width, SCALE, 3)
    assert (blocks == blocks[:, :1, :, :1, :]).all(), 'escala no entera'
    return out


def hero_mock(art, width, repo):
    """Simula el bloque de Inicio (HomePage.xaml) a 100 %: banner a x2, alineado a la derecha, con los
    degradados, el logo y el titulo de la app encima. Solo para comparar; no es el recurso."""
    H = 232
    img = Image.new('RGBA', (width, H), (10, 15, 30, 255))
    ban = art.convert('RGB').resize((art.width * 2, art.height * 2), Image.NEAREST).convert('RGBA')
    img.alpha_composite(Image.new('RGBA', (width, H), EITO_BG + (255,)))
    img.alpha_composite(ban, (width - ban.width, 0)) if ban.width <= width else img.alpha_composite(ban.crop((ban.width - width, 0, ban.width, H)))
    x = np.linspace(0, 1, width)
    stops = [(0, (10, 15, 30), 0xF5), (0.42, (10, 15, 30), 0xC8), (1, (14, 20, 48), 0x55)]
    ov = np.zeros((H, width, 4), np.float32)
    for (u0, c0, a0), (u1, c1, a1) in zip(stops, stops[1:]):
        m = (x >= u0) & (x <= u1)
        t = (x[m] - u0) / (u1 - u0)
        for i in range(3):
            ov[:, m, i] = c0[i] + (c1[i] - c0[i]) * t
        ov[:, m, 3] = a0 + (a1 - a0) * t
    img.alpha_composite(Image.fromarray(ov.astype(np.uint8), 'RGBA'))
    yy, xx = np.mgrid[0:H, 0:width].astype(np.float32)
    r = np.sqrt(((xx - 0.12 * width) / (0.35 * width)) ** 2 + ((yy - H / 2) / (0.9 * H)) ** 2)
    pv = np.zeros((H, width, 4), np.float32)
    pv[..., :3] = (168, 85, 247)
    pv[..., 3] = np.clip(1 - r, 0, 1) * 0x40
    img.alpha_composite(Image.fromarray(pv.astype(np.uint8), 'RGBA'))
    d = ImageDraw.Draw(img)
    logo = os.path.join(repo, 'src', 'ModLoader.App', 'Assets', 'eito-rgb.png')
    if os.path.exists(logo):
        lg = Image.open(logo).convert('RGBA')
        lg.thumbnail((150, 150), Image.LANCZOS)
        img.alpha_composite(lg, (34 + (150 - lg.width) // 2, (H - lg.height) // 2))
    d.rectangle((34 + 150 + 26, 60, 34 + 150 + 26, 171), fill=(255, 255, 255, 64))
    tx = 34 + 150 + 26 + 27
    try:
        bf = ImageFont.truetype('C:/Windows/Fonts/bahnschrift.ttf', 60)
        bf.set_variation_by_name('Bold')
        sf = ImageFont.truetype('C:/Windows/Fonts/segoeui.ttf', 17)
    except OSError:
        bf = sf = ImageFont.load_default()
    d.fontmode = 'L'
    d.text((tx, 58), 'EITO', font=bf, fill=(255, 255, 255, 255))
    d.text((tx + d.textlength('EITO', font=bf), 58), 'X', font=bf, fill=(168, 85, 247, 255))
    d.text((tx + 2, 128), 'Gaming Suite para Left 4 Dead 2', font=sf, fill=(214, 222, 245, 255))
    for i in range(200):
        t = i / 199
        d.line((tx + 2 + i, 160, tx + 2 + i, 162), fill=(int(139 + (34 - 139) * t), int(92 + (211 - 92) * t), int(246 + (238 - 246) * t), 255))
    mask = Image.new('L', (width, H), 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, width - 1, H - 1), 18, fill=255)
    out = Image.new('RGBA', (width, H), (10, 15, 30, 255))
    out.paste(img, (0, 0), mask)
    ImageDraw.Draw(out).rounded_rectangle((0, 0, width - 1, H - 1), 18, outline=(36, 50, 90, 255))
    return out


def main():
    ap = argparse.ArgumentParser(description=__doc__.split('\n')[0])
    ap.add_argument('--kit', default=os.environ.get('L4D_KIT'), help='carpeta kit_3D de la biblioteca (o L4D_KIT)')
    ap.add_argument('--out', default='docs/planes/banner-propuestas')
    ap.add_argument('--only', nargs='*', help='propuestas a generar (A, B, C)')
    ap.add_argument('--final', action='store_true',
                    help=f'escribe solo la propuesta elegida ({FINAL}) como recurso de la app: {FINAL_PATH}')
    a = ap.parse_args()
    if not a.kit:
        sys.exit('Falta --kit (o la variable L4D_KIT) con la carpeta kit_3D de la biblioteca de pixel art.')
    load_kit(a.kit)
    repo = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
    if a.final:
        art = dict(SCENES)[FINAL]()
        path = os.path.join(repo, *FINAL_PATH.split('/'))
        # 192 ppp: WPF lo mide como 1856 x 232 DIP, la altura exacta del bloque de Inicio.
        upscale(art).save(path, optimize=True, dpi=(96 * SCALE // 2, 96 * SCALE // 2))
        print(f'{FINAL} -> {FINAL_PATH} ({art.width * SCALE}x{art.height * SCALE}, {96 * SCALE // 2} ppp)')
        return
    os.makedirs(a.out, exist_ok=True)
    mocks = []
    for name, fn in SCENES:
        if a.only and name[0] not in a.only:
            continue
        art = fn()
        upscale(art).save(os.path.join(a.out, f'propuesta-{name}.png'), optimize=True)
        m = [hero_mock(art, w, repo) for w in (1100, 1630)]
        sheet = Image.new('RGBA', (1630, 232 * 2 + 16), (12, 14, 20, 255))
        sheet.alpha_composite(m[0], (0, 0))
        sheet.alpha_composite(m[1], (0, 248))
        sheet.convert('RGB').save(os.path.join(a.out, f'propuesta-{name}-en-inicio.png'), optimize=True)
        mocks.append((name, art))
        print(f'{name}: {art.width}x{art.height} arte -> x{SCALE}; colores unicos: {len(art.convert("RGB").getcolors(1 << 20))}')


if __name__ == '__main__':
    main()
