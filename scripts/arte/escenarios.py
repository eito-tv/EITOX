"""Los escenarios vivos de Inicio en pixel art (arte original de EITO, dibujado por este archivo).

Cada escenario es un lugar de una campana, dibujado desde cero a 480x270 mirando como es el sitio real. No se usa
ningun archivo del juego. Por capas, para que la aplicacion mueva cosas entre medias (Infrastructure/Scenes):

  src/ModLoader.App/Assets/Escenas/<escenario>/cielo.png    lo de mas atras, sin huecos
                                               fondo.png    lo que queda delante de aviones, focos y fuegos
                                               frente.png   lo que queda delante de lo que cruza la calle (y el suelo)

Las luces que la aplicacion enciende y apaga van marcadas con el alfa: BOMBILLA, VENTANA y NEON (ver marca()).

El refugio de la entrada (Views/DoorScreen.cs) va aparte: cuarto.png, con el hueco de la puerta vacio, y puerta.png.

Uso:  python scripts/arte/escenarios.py [--solo no_mercy hard_rain] [--hoja hoja.png]

Reglas (DU7): lugares y objetos; sin personajes, infectados, logos ni arte del juego.
"""
import argparse
import math
import pathlib
import random

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

RAIZ = pathlib.Path(__file__).resolve().parents[2]
SALIDA = RAIZ / 'src/ModLoader.App/Assets/Escenas'
FUENTE = next((RAIZ / 'src/ModLoader.App/Assets').rglob('Silkscreen-Regular.ttf'))
ANCHO, ALTO, SUELO = 480, 270, 196
BOMBILLA, VENTANA, NEON = 254, 253, 252   # el alfa dice que luz es; la aplicacion las dibuja opacas
BAYER = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) / 16 + 1 / 32
TINTA = '#141226'


# ---------- Herramientas ----------

def rgb(c):
    if isinstance(c, str):
        c = c.lstrip('#')
        return tuple(int(c[i:i + 2], 16) for i in (0, 2, 4))
    return tuple(c[:3])


def mezcla(a, b, t):
    return tuple(round(x + (y - x) * t) for x, y in zip(rgb(a), rgb(b)))


def capa():
    return Image.new('RGBA', (ANCHO, ALTO), (0, 0, 0, 0))


def pincel(im):
    d = ImageDraw.Draw(im)
    d.fontmode = '1'
    return d


def ruido(ex, ey, semilla, octavas=3, ancho=ANCHO, alto=ALTO):
    """Ruido suave de 0 a 1; ex y ey son el tamano de las manchas en pixeles."""
    r = np.random.default_rng(semilla)
    total, peso = np.zeros((alto, ancho)), 0
    for o in range(octavas):
        sx, sy = max(1.0, ex / 2 ** o), max(1.0, ey / 2 ** o)
        g = r.random((int(alto / sy) + 3, int(ancho / sx) + 3))
        y, x = np.arange(alto) / sy, np.arange(ancho) / sx
        yi, xi = y.astype(int), x.astype(int)
        fy, fx = y - yi, x - xi
        fy, fx = (fy * fy * (3 - 2 * fy))[:, None], (fx * fx * (3 - 2 * fx))[None, :]
        a = g[np.ix_(yi, xi)] * (1 - fx) + g[np.ix_(yi, xi + 1)] * fx
        b = g[np.ix_(yi + 1, xi)] * (1 - fx) + g[np.ix_(yi + 1, xi + 1)] * fx
        total += (a * (1 - fy) + b * fy) / 2 ** o
        peso += 1 / 2 ** o
    return total / peso


def pintar(im, mascara, color, alfa=255):
    a = np.array(im)
    a[mascara] = (*rgb(color), alfa)
    im.paste(Image.fromarray(a))


def hecha(im):
    """Donde hay algo dibujado."""
    return np.array(im)[..., 3] > 0


def malla(ancho=ANCHO, alto=ALTO):
    return np.meshgrid(np.arange(ancho), np.arange(alto))


def trama():
    return np.tile(BAYER, (ALTO // 4 + 1, ANCHO // 4 + 1))[:ALTO, :ANCHO]


def cielo(paradas, pasos=3):
    """Degradado con trama ordenada: pocos colores, sin bandas duras."""
    im = Image.new('RGBA', (ANCHO, ALTO), (*rgb(paradas[-1][1]), 255))
    a = np.array(im)
    rampa, donde = [], []
    for (y0, c0), (y1, c1) in zip(paradas, paradas[1:]):
        for p in range(pasos):
            rampa.append(mezcla(c0, c1, p / pasos))
            donde.append(y0 + (y1 - y0) * p / pasos)
    rampa.append(rgb(paradas[-1][1]))
    donde.append(paradas[-1][0])
    y = np.arange(ALTO)
    pos = np.interp(y, donde, np.arange(len(donde)))
    idx = np.floor(pos[:, None] + trama() * 0.94).astype(int).clip(0, len(rampa) - 1)
    a[..., :3] = np.array(rampa, dtype=np.uint8)[idx]
    return Image.fromarray(a)


def nubes(im, y0, y1, cuanto, cuerpo, borde, semilla, ex=90, ey=14, sombra=None):
    """Un banco de nubes: el canto de arriba coge la luz."""
    n = ruido(ex, ey, semilla, 4)
    y = np.arange(ALTO)[:, None]
    centro, medio = (y0 + y1) / 2, max(1, (y1 - y0) / 2)
    ventana = np.clip(1 - ((y - centro) / medio) ** 2, 0, 1)
    m = n * ventana > 1 - cuanto
    pintar(im, m, cuerpo)
    alto = m & ~np.roll(m, 1, 0)
    pintar(im, alto, borde)
    segundo = m & ~np.roll(m, 2, 0) & ~alto & (trama() > .5)
    pintar(im, segundo, borde)
    if sombra:
        bajo = m & ~np.roll(m, -2, 0)
        pintar(im, bajo, sombra)


def halo(im, cx, cy, radio, color, fuerza=1.0, aplastado=1.0):
    """Resplandor con trama, solo sobre lo ya dibujado."""
    x, y = malla()
    d = np.hypot(x - cx, (y - cy) / aplastado) / radio
    luz = np.clip(1 - d, 0, 1) ** 1.6 * fuerza
    a = np.array(im)
    c = np.array(rgb(color))
    nivel = np.floor(luz * 4 + trama()).clip(0, 4) / 4 * 0.8
    vivo = a[..., 3] > 0
    mez = a[..., :3] + (c - a[..., :3]) * nivel[..., None]
    a[..., :3] = np.where(vivo[..., None], mez, a[..., :3]).astype(np.uint8)
    im.paste(Image.fromarray(a))


def astro(im, cx, cy, r, claro, oscuro, brillo=None, crateres=()):
    if brillo:
        halo(im, cx, cy, r * 3.2, brillo, .9)
    x, y = malla()
    d = np.hypot(x - cx + .5, y - cy + .5)
    pintar(im, d < r, claro)
    pintar(im, (d < r) & ((y - cy) / r * .55 + .12 > trama()), oscuro)
    for mx, my, mr in crateres:
        pintar(im, np.hypot(x - cx - mx, y - cy - my) < mr, oscuro)


def silueta(im, alturas, color, hasta=SUELO):
    a = np.array(im)
    y = np.arange(ALTO)[:, None]
    m = (y >= np.asarray(alturas)[None, :]) & (y < hasta)
    a[m] = (*rgb(color), 255)
    im.paste(Image.fromarray(a))


def lomas(base, amplitud, escala, semilla):
    return base - ruido(escala, 1, semilla, 3)[0] * amplitud


def texto(im, x, y, s, color, tam=8, alfa=255, centro=False, sombra=None):
    f = ImageFont.truetype(str(FUENTE), tam)
    d = pincel(im)
    if centro:
        x -= round(d.textlength(s, font=f) / 2)
    if sombra:
        d.text((x + 1, y + 1), s, font=f, fill=(*rgb(sombra), 255))
    d.text((x, y), s, font=f, fill=(*rgb(color), alfa))


def linea(d, x0, y0, x1, y1, color, grueso=1, alfa=255):
    d.line((x0, y0, x1, y1), fill=(*rgb(color), alfa), width=grueso)


def caja(d, x0, y0, x1, y1, color, alfa=255):
    if x1 >= x0 and y1 >= y0:
        d.rectangle((x0, y0, x1, y1), fill=(*rgb(color), alfa))


def poli(d, puntos, color, alfa=255):
    d.polygon(puntos, fill=(*rgb(color), alfa))


def cable(d, x0, y0, x1, y1, cae, color, cada=0, luces=()):
    """Un cable colgado; con `cada`, una bombilla cada tantos pixeles."""
    previo = (x0, y0)
    n = max(2, abs(x1 - x0))
    for i in range(1, n + 1):
        t = i / n
        p = (round(x0 + (x1 - x0) * t), round(y0 + (y1 - y0) * t + cae * 4 * t * (1 - t)))
        d.line((*previo, *p), fill=(*rgb(color), 255))
        previo = p
        if cada and i % cada == cada // 2:
            c = luces[(i // cada) % len(luces)]
            caja(d, p[0], p[1] + 1, p[0] + 1, p[1] + 2, c, BOMBILLA)


def ladrillos(im, x0, y0, x1, y1, muro, junta, claro, semilla=0, alto=4, largo=9):
    r = random.Random(semilla)
    d = pincel(im)
    caja(d, x0, y0, x1, y1, muro)
    for f, y in enumerate(range(y0, y1 + 1, alto)):
        linea(d, x0, y, x1, y, junta)
        for x in range(x0 + (f % 2) * largo // 2, x1, largo):
            linea(d, x, y, x, min(y1, y + alto - 1), junta)
            if r.random() < .13:
                caja(d, x + 1, y + 1, min(x1, x + largo - 1), min(y1, y + alto - 1), claro)


def ventanas(d, x0, y0, x1, y1, w, h, dx, dy, apagada, encendidas, cuantas, semilla, repisa=None, marco=None):
    """Una rejilla de ventanas; algunas encendidas (la aplicacion las hace parpadear)."""
    r = random.Random(semilla)
    for y in range(y0, y1 - h + 1, dy):
        for x in range(x0, x1 - w + 1, dx):
            on = r.random() < cuantas
            if marco:
                caja(d, x - 1, y - 1, x + w, y + h, marco)
            caja(d, x, y, x + w - 1, y + h - 1, r.choice(encendidas) if on else apagada, VENTANA if on else 255)
            if w >= 5:
                linea(d, x + w // 2, y, x + w // 2, y + h - 1, marco or apagada)
            if repisa:
                linea(d, x - 1, y + h, x + w, y + h, repisa)


def ciudad(im, base, alto, color, luz, semilla, ancho=(12, 30), cuantas=.12, desde=0, hasta=ANCHO):
    """Un perfil de edificios con azoteas distintas y luces sueltas."""
    r = random.Random(semilla)
    d = pincel(im)
    x = desde
    while x < hasta:
        w = r.randint(*ancho)
        h = round(alto * r.uniform(.45, 1))
        caja(d, x, base - h, x + w - 1, base, color)
        que = r.random()
        if que < .25:
            caja(d, x + 3, base - h - 4, x + w // 2, base - h, color)
        elif que < .42:
            linea(d, x + w // 2, base - h - r.randint(6, 13), x + w // 2, base - h, color)
        elif que < .55:
            caja(d, x + w // 3, base - h - 6, x + w // 3 + 6, base - h - 2, color)
            linea(d, x + w // 3 + 1, base - h - 2, x + w // 3 + 1, base - h, color)
            linea(d, x + w // 3 + 5, base - h - 2, x + w // 3 + 5, base - h, color)
        for wy in range(base - h + 3, base - 3, 5):
            for wx in range(x + 2, x + w - 3, 4):
                if r.random() < cuantas:
                    caja(d, wx, wy, wx + 1, wy + 1, r.choice(luz), VENTANA)
        x += w + r.choice((-2, 0, 0, 1, 3))


def rama(d, x, y, ang, largo, grueso, color, r, abierto=.5):
    if largo < 3:
        return
    x1, y1 = x + math.cos(ang) * largo, y - math.sin(ang) * largo
    d.line((x, y, x1, y1), fill=(*rgb(color), 255), width=max(1, round(grueso)))
    for _ in range(2 if grueso > 1.5 or r.random() < .75 else 1):
        rama(d, x1, y1, ang + r.uniform(-abierto, abierto) * 1.25, largo * r.uniform(.6, .84), grueso * .64, color, r, abierto)


def arbol_seco(im, x, y, alto, color, semilla, grueso=5, inclina=0.0, abierto=.5):
    r = random.Random(semilla)
    d = pincel(im)
    poli(d, [(x - grueso, y), (x - grueso // 2, y - 9), (x + grueso // 2, y - 9), (x + grueso + 1, y)], color)
    rama(d, x, y - 4, math.pi / 2 + inclina, alto * .3, grueso, color, r, abierto)


def copa(im, cx, cy, rx, ry, tonos, semilla, luz=(-.5, -.8), hueco=.32):
    """Follaje en racimos con luz de un lado. `tonos`: de oscuro a claro."""
    x, y = malla()
    grande, fino = ruido(13, 9, semilla, 2), ruido(4, 3, semilla + 7, 2)
    d = ((x - cx) / rx) ** 2 + ((y - cy) / ry) ** 2
    forma = d + (grande - .5) * 1.1 + (fino - .5) * .5 < 1 - hueco * .3
    nx, ny = (x - cx) / rx, (y - cy) / ry
    claridad = nx * luz[0] + ny * luz[1] + (fino - .5) * 1.7 + (grande - .5)
    pintar(im, forma, tonos[0])
    for i, t in enumerate(tonos[1:], 1):
        pintar(im, forma & (claridad > (i - 1) * .55 + .12), t)


def pino(im, x, base, alto, tonos, semilla):
    r = random.Random(semilla)
    d = pincel(im)
    caja(d, x - 1, base - alto // 6, x + 1, base, tonos[0])
    n = max(4, alto // 7)
    for i in range(n):
        t = i / n
        y = base - alto + t * alto * .92
        w = 2 + t * alto * .24 * r.uniform(.8, 1.15)
        poli(d, [(x, y - 3), (x + w, y + alto / n + 2), (x - w, y + alto / n + 2)], tonos[0])
        if len(tonos) > 1:
            linea(d, x - w * .8, y + alto / n + 1, x - 1, y, tonos[1])


def musgo(d, x, y, largo, color, r):
    for i in range(r.randint(2, 4)):
        xx = x + i - 1
        linea(d, xx, y, xx, y + largo * r.uniform(.4, 1), color)


def cipres(im, x, base, alto, ancho, tonos, semilla, con_musgo=None):
    """Cipres de pantano: tronco que se abre abajo, copa plana arriba y musgo colgando."""
    r = random.Random(semilla)
    d = pincel(im)
    for i in range(alto):
        t = i / alto
        w = ancho * (.5 + .16 * (1 - t) + 1.15 * max(0, 1 - t * 5.5) ** 2)
        xi = x + math.sin(t * 3 + semilla) * ancho * .22
        linea(d, xi - w, base - i, xi + w, base - i, tonos[0])
        if len(tonos) > 1:
            linea(d, xi - w, base - i, xi - w + max(1, w * .3), base - i, tonos[1])
        if w > 3 and i % 3:
            linea(d, xi + w * .3, base - i, xi + w * .3, base - i, mezcla(tonos[0], TINTA, .5))
    for i in range(3 + alto // 22):
        yy = base - alto * r.uniform(.5, .98)
        lado = r.choice((-1, 1))
        lar = r.uniform(.12, .3) * alto
        x1, y1 = x + lado * lar, yy - lar * .25
        linea(d, x, yy, x1, y1, tonos[0], max(1, ancho // 4))
        if con_musgo:
            for k in range(3, int(lar), 4):
                musgo(d, round(x + lado * k), round(yy - k * .25), r.uniform(6, 20), con_musgo, r)


def hierba(im, y, color, semilla, alto=(2, 6), cada=2, desde=0, hasta=ANCHO):
    r = random.Random(semilla)
    d = pincel(im)
    for x in range(desde, hasta, cada):
        h = r.randint(*alto)
        linea(d, x, y, x + r.choice((-1, 0, 0, 1)), y - h, color)


def textura(im, zona, color, semilla, ex, ey, umbral, alfa=255):
    m = np.zeros((ALTO, ANCHO), bool)
    x0, y0, x1, y1 = zona
    m[y0:y1 + 1, max(0, x0):x1 + 1] = True
    pintar(im, m & hecha(im) & (ruido(ex, ey, semilla, 2) > umbral), color, alfa)


def suelo(im, tono, claro, oscuro, canto, semilla, y0=SUELO):
    """El suelo donde se apoyan los objetos: mas oscuro hacia abajo, con desgaste y poco contraste."""
    d = pincel(im)
    caja(d, 0, y0, ANCHO, ALTO, tono)
    x, y = malla()
    bajo = (y - y0) / (ALTO - y0) * 1.15 - .25
    pintar(im, (y >= y0) & (bajo > trama()), oscuro)
    n = ruido(26, 3, semilla, 2)
    pintar(im, (y > y0 + 2) & (n > .74), oscuro)
    pintar(im, (y > y0 + 2) & (n < .23), claro)
    caja(d, 0, y0, ANCHO, y0, canto)


def carretera(im, tono, claro, oscuro, canto, raya, semilla, y0=SUELO):
    suelo(im, tono, claro, oscuro, canto, semilla, y0)
    d = pincel(im)
    for x in range(-30, ANCHO, 58):
        poli(d, [(x + 6, y0 + 30), (x + 38, y0 + 30), (x + 34, y0 + 33), (x + 1, y0 + 33)], raya)
    r = random.Random(semilla)
    for _ in range(6):
        gx, gy = r.randint(0, ANCHO), r.randint(y0 + 8, ALTO - 12)
        for _ in range(9):
            nx, ny = gx + r.randint(2, 8), gy + r.randint(-3, 3)
            linea(d, gx, gy, nx, ny, oscuro)
            gx, gy = nx, ny


def tablas(im, tono, claro, oscuro, canto, semilla, y0=SUELO, fuga=ANCHO // 2):
    suelo(im, tono, claro, oscuro, canto, semilla, y0)
    d = pincel(im)
    for k in range(-26, 27):
        linea(d, fuga + k * 15, y0 + 1, fuga + k * 34, ALTO, mezcla(oscuro, TINTA, .45))
    r = random.Random(semilla)
    for _ in range(46):
        k, yy = r.randint(-20, 20), r.randint(y0 + 5, ALTO - 3)
        t = (yy - y0) / (ALTO - y0)
        xx = fuga + k * (15 + 19 * t)
        linea(d, xx, yy, xx + 15 + 19 * t, yy, mezcla(oscuro, TINTA, .45))
        caja(d, xx + 2, yy + 1, xx + 2, yy + 1, claro)


def adoquines(im, tono, claro, oscuro, canto, semilla, y0=SUELO):
    suelo(im, tono, claro, oscuro, canto, semilla, y0)
    d = pincel(im)
    r = random.Random(semilla)
    y, h, f = y0 + 2, 4, 0
    while y < ALTO:
        w = h * 3
        for x in range(-w + (f % 2) * w // 2, ANCHO, w):
            linea(d, x, y, x, y + h - 1, oscuro)
            if r.random() < .16:
                linea(d, x + 2, y + 1, x + w - 3, y + 1, claro)
        linea(d, 0, y + h, ANCHO, y + h, oscuro)
        y += h
        h = min(10, h + 1)
        f += 1


def farola(d, x, base, alto, color, luz, brazo=0):
    caja(d, x, base - alto, x + 1, base, color)
    caja(d, x - 2, base - 5, x + 3, base, color)
    if brazo:
        linea(d, x, base - alto, x + brazo, base - alto - 2, color, 2)
        lx = x + brazo
        caja(d, lx - 3, base - alto - 3, lx + 3, base - alto - 1, color)
        caja(d, lx - 2, base - alto, lx + 2, base - alto + 1, luz, BOMBILLA)
    else:
        poli(d, [(x - 4, base - alto), (x + 5, base - alto), (x + 3, base - alto - 9), (x - 2, base - alto - 9)], color)
        caja(d, x - 2, base - alto - 7, x + 3, base - alto - 1, luz, BOMBILLA)
        poli(d, [(x - 4, base - alto - 9), (x + 5, base - alto - 9), (x + 1, base - alto - 14), (x, base - alto - 14)], color)


def coche(im, x, base, color, sombra, cristal, luz=None, largo=62, al_reves=False):
    c = Image.new('RGBA', (largo + 4, 24), (0, 0, 0, 0))
    d = pincel(c)
    L = largo
    poli(d, [(2, 19), (2, 12), (8, 9), (L * .26, 9), (L * .36, 2), (L * .68, 2), (L * .8, 9), (L - 2, 10), (L, 14), (L, 19)], color)
    poli(d, [(L * .3, 9), (L * .38, 3), (L * .5, 3), (L * .5, 9)], cristal)
    poli(d, [(L * .54, 9), (L * .54, 3), (L * .67, 3), (L * .76, 9)], cristal)
    caja(d, 2, 15, L, 19, sombra)
    linea(d, L * .52, 9, L * .52, 15, sombra)
    linea(d, 6, 10, L * .27, 10, mezcla(color, '#ffffff', .3))
    for wx in (L * .2, L * .8):
        d.ellipse((wx - 5, 13, wx + 5, 23), fill=(*rgb(TINTA), 255))
        d.ellipse((wx - 2, 16, wx + 2, 20), fill=(*rgb('#5b6478'), 255))
    if luz:
        caja(d, L - 2, 12, L, 14, luz, BOMBILLA)
    if al_reves:
        c = c.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    im.alpha_composite(c, (round(x), round(base - 23)))


# ---------- Los escenarios ----------

def no_mercy():
    """La azotea del Mercy Hospital: tormenta azul verdosa, ciudad apagada y el hospital encendido."""
    c = cielo([(0, '#0a0f24'), (45, '#122346'), (90, '#1c4163'), (130, '#2f6a80'), (165, '#5b9c9a'), (190, '#a3cbb0')])
    nubes(c, -30, 110, .62, '#0f1a38', '#2c5673', 3, 130, 20, '#0b1330')
    astro(c, 178, 50, 20, '#e9f3dc', '#b5d3c4', '#8fd0c8', [(-6, -4, 3), (5, 6, 4), (7, -7, 2)])
    nubes(c, 40, 140, .56, '#1a3858', '#5a9aa2', 11, 110, 12, '#142c4b')
    nubes(c, 110, 180, .5, '#3a7486', '#a8d6bf', 19, 120, 8)
    silueta(c, lomas(172, 34, 74, 5), '#29566c')
    ciudad(c, SUELO, 62, '#1c3a55', ['#f0cf7a', '#9fd8d0'], 4, (11, 24), .08)

    f = capa()
    ciudad(f, SUELO, 74, '#152744', ['#ffcf6b', '#ffe6a6', '#8fd8e0'], 8, (18, 34), .13)
    d = pincel(f)
    # El hospital: bloque alto con su cruz, el nombre en la azotea y el helipuerto
    x0, x1, y0 = 214, 320, 66
    caja(d, x0, y0, x1, SUELO, '#33365e')
    caja(d, x0, y0, x0 + 7, SUELO, '#454a78')
    caja(d, x1 - 14, y0, x1, SUELO, '#262848')
    caja(d, x0 - 26, 112, x0 - 1, SUELO, '#2b2e54')
    caja(d, x1 + 1, 124, x1 + 34, SUELO, '#22243f')
    ventanas(d, x0 + 12, 96, x1 - 16, 192, 6, 7, 10, 13, '#1b1d3a', ['#ffd37a', '#fff0b8', '#9fe6ea'], .5, 2, '#50568a')
    ventanas(d, x0 - 22, 122, x0 - 2, 192, 5, 6, 9, 13, '#1b1d3a', ['#ffd37a', '#9fe6ea'], .4, 5)
    ventanas(d, x1 + 5, 134, x1 + 33, 192, 5, 6, 9, 13, '#171831', ['#ffd37a'], .3, 6)
    caja(d, x0 - 3, y0 - 3, x1 + 3, y0, '#5a6098')
    caja(d, x0 + 10, y0 + 5, x0 + 31, y0 + 26, '#e8edf5', NEON)
    caja(d, x0 + 18, y0 + 8, x0 + 23, y0 + 23, '#e4344a', NEON)
    caja(d, x0 + 13, y0 + 13, x0 + 28, y0 + 18, '#e4344a', NEON)
    texto(f, x0 + 36, y0 + 5, 'MERCY', '#f4f7fd', 16, NEON)
    poli(d, [(x0 + 58, y0 - 12), (x1 - 4, y0 - 12), (x1 - 8, y0 - 8), (x0 + 62, y0 - 8)], '#454a78')
    for hx in (x0 + 64, x0 + 84, x1 - 12):
        linea(d, hx, y0 - 8, hx, y0 - 3, '#454a78')
    for hx in range(x0 + 60, x1 - 4, 9):
        caja(d, hx, y0 - 13, hx, y0 - 13, '#7dff9a', BOMBILLA)
    linea(d, x0 + 12, y0 - 40, x0 + 12, y0 - 3, '#454a78')
    linea(d, x0 + 7, y0 - 28, x0 + 17, y0 - 28, '#454a78')
    linea(d, x0 + 9, y0 - 34, x0 + 15, y0 - 34, '#454a78')
    caja(d, x0 + 12, y0 - 42, x0 + 12, y0 - 41, '#ff4d5e', BOMBILLA)
    # Edificio de ladrillo con escalera de incendios
    ladrillos(f, 392, 34, 479, SUELO, '#4b2b3c', '#3a2032', '#643a47', 4)
    d = pincel(f)
    caja(d, 388, 30, 479, 35, '#7a4a52')
    caja(d, 388, 36, 479, 37, '#2a1728')
    ventanas(d, 402, 48, 479, 192, 11, 16, 24, 30, '#1a1730', ['#ffcf6b', '#ffe6a6'], .35, 9, '#c9c2c4', '#2a1728')
    for y in (72, 102, 132, 162):
        caja(d, 396, y, 446, y + 1, '#1a1428')
        for x in range(396, 447, 5):
            linea(d, x, y - 9, x, y, '#1a1428')
        linea(d, 396, y - 9, 446, y - 9, '#1a1428')
        linea(d, 402, y + 1, 440, y + 29, '#1a1428', 2)
    # Deposito de agua sobre un edificio bajo
    ladrillos(f, 60, 128, 150, SUELO, '#3b2a48', '#2c1f39', '#4e3a5a', 6)
    d = pincel(f)
    caja(d, 56, 124, 154, 128, '#5a4668')
    ventanas(d, 68, 140, 150, 192, 9, 12, 20, 24, '#17142b', ['#ffcf6b'], .3, 14, '#8c86a0', '#231a33')
    for x in (84, 94, 114, 124):
        linea(d, x, 96, x + (2 if x < 100 else -2), 124, '#1b1730', 2)
    linea(d, 85, 122, 123, 98, '#1b1730')
    linea(d, 85, 98, 123, 122, '#1b1730')
    caja(d, 80, 62, 128, 96, '#6a4a4e')
    for x in range(80, 129, 5):
        linea(d, x, 62, x, 96, '#4b3340')
    caja(d, 80, 62, 84, 96, '#8d6660')
    for y in (68, 80, 91):
        linea(d, 79, y, 129, y, '#2c2036')
    poli(d, [(76, 62), (104, 44), (132, 62)], '#3a2a40')
    poli(d, [(76, 62), (104, 44), (98, 62)], '#54404f')

    g = capa()
    d = pincel(g)
    # La azotea: murete, salidas de aire, claraboya y charcos
    suelo(g, '#2b2d4b', '#383b5f', '#20213a', '#6d7aa6', 21)
    d = pincel(g)
    for x in range(-20, ANCHO, 44):
        linea(d, x + 14, SUELO + 1, x - 8, ALTO, '#232440')
    linea(d, 0, SUELO + 22, ANCHO, SUELO + 22, '#232440')
    linea(d, 0, SUELO + 50, ANCHO, SUELO + 50, '#232440')
    caja(d, 0, 183, ANCHO, SUELO - 1, '#3a3e66')
    caja(d, 0, 180, ANCHO, 183, '#646fa0')
    caja(d, 0, 184, ANCHO, 185, '#272a48')
    for x in range(8, ANCHO, 32):
        linea(d, x, 186, x, SUELO - 1, '#2f3256')
    for cx, cy, rx, ry in ((120, 236, 46, 5), (356, 224, 38, 4), (250, 258, 60, 5)):
        xx, yy = malla()
        m = ((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2 + (ruido(14, 4, cx) - .5) * .9 < 1
        pintar(g, m, '#3c6a86')
        pintar(g, m & ~np.roll(m, 1, 0), '#7fb8bd')
    d = pincel(g)
    for x, w, h in ((14, 34, 30), (166, 24, 20), (430, 38, 34)):
        caja(d, x, SUELO - h, x + w, SUELO + 3, '#50567e')
        caja(d, x, SUELO - h, x + w, SUELO - h + 2, '#8b95bd')
        caja(d, x + w - 5, SUELO - h + 3, x + w, SUELO + 3, '#3a3f64')
        for y in range(SUELO - h + 7, SUELO - 3, 4):
            linea(d, x + 4, y, x + w - 9, y, '#2a2d4c')
    for x in (62, 392):
        caja(d, x, 160, x + 5, SUELO + 1, '#5b6188')
        poli(d, [(x - 4, 160), (x + 9, 160), (x + 5, 153), (x, 153)], '#7a83ad')
    cable(d, 0, 26, 230, 0, 26, '#0c0c1c')
    cable(d, 0, 58, 392, 44, 46, '#0c0c1c')
    cable(d, 0, 64, 392, 62, 50, '#0c0c1c')
    halo(g, 356, 200, 60, '#5b9c9a', .35, .4)
    return dict(cielo=c, fondo=f, frente=g)


def dark_carnival():
    """La entrada de la feria: el arco de bombillas, la montana rusa de madera, las carpas y la noria (la gira la aplicacion)."""
    c = cielo([(0, '#160f36'), (40, '#2b1a55'), (80, '#5a2670'), (115, '#a2376f'), (145, '#e25f62'), (170, '#ff9c57'), (192, '#ffd27a')])
    nubes(c, 20, 110, .5, '#3a1f60', '#8b3b86', 7, 120, 10)
    nubes(c, 95, 175, .5, '#c9506c', '#ffb469', 15, 110, 7)
    astro(c, 392, 118, 30, '#ffe08a', '#ffb95e', '#ff9c57')
    nubes(c, 104, 150, .5, '#b7446e', '#ffcf7a', 31, 70, 6)
    silueta(c, lomas(180, 26, 40, 9), '#6d2a62')

    f = capa()
    d = pincel(f)
    # Montana rusa de madera: la via la recorre un tren (los puntos salen de aqui a la aplicacion)
    via = montana()
    for i, (x, y) in enumerate(via):
        if x % 7 == 0:
            linea(d, x, y, x, SUELO, '#4a1d52')
            if x + 7 < ANCHO and i + 7 < len(via):
                for yy in range(int(max(y, via[i + 7][1])) + 6, SUELO, 17):
                    linea(d, x, yy, x + 7, yy, '#4a1d52')
                    linea(d, x, yy + 17, x + 7, yy, '#3f1848')
    for (xa, ya), (xb, yb) in zip(via, via[1:]):
        linea(d, xa, ya, xb, yb, '#2a1036', 2)
        linea(d, xa, ya - 2, xb, yb - 2, '#ff8a6a')
    for x, y in via[::14]:
        caja(d, x, y - 4, x, y - 4, '#ffe9a8', BOMBILLA)
    # Arboles lejanos y carpas
    for i, x in enumerate(range(-10, ANCHO, 38)):
        copa(f, x, 184, 26, 15, ['#3a1a4a', '#542458'], 40 + i)
    for x, w, alto, a, b in ((8, 86, 66, '#ffcf6b', '#d23a56'), (410, 92, 74, '#ffe6b0', '#3d62c9'), (330, 64, 50, '#ffcf6b', '#d23a56')):
        carpa(f, x, SUELO, w, alto, a, b)
    d = pincel(f)
    # Caseta de boletos
    caja(d, 296, 160, 330, SUELO, '#7c2b4f')
    caja(d, 296, 160, 330, 163, '#ffcf6b')
    caja(d, 302, 170, 324, 183, '#ffe39a', VENTANA)
    linea(d, 313, 170, 313, 183, '#4a1838')
    poli(d, [(292, 160), (334, 160), (326, 150), (300, 150)], '#e4344a')
    texto(f, 313, 151, 'TICKETS', '#fff3cf', 8, 255, True)

    g = capa()
    # El arco con las letras de bombillas, como la entrada real
    d = pincel(g)
    for x in (122, 352):
        caja(d, x, 74, x + 9, SUELO, '#3b1744')
        caja(d, x, 74, x + 2, SUELO, '#7a3164')
        for y in range(80, SUELO - 6, 12):
            linea(d, x + 3, y, x + 9, y + 11, '#5d2454')
            linea(d, x + 9, y, x + 3, y + 11, '#5d2454')
        caja(d, x - 3, SUELO - 8, x + 12, SUELO, '#2a1036')
        poli(d, [(x - 3, 74), (x + 12, 74), (x + 5, 60), (x + 4, 60)], '#e4344a')
    caja(d, 116, 78, 367, 80, '#ffcf6b')
    caja(d, 116, 81, 367, 111, '#2a1036')
    caja(d, 116, 112, 367, 114, '#ffcf6b')
    for x in range(118, 367, 6):
        caja(d, x, 79, x + 1, 80, '#fff3c0', BOMBILLA)
        caja(d, x, 113, x + 1, 114, '#fff3c0', BOMBILLA)
    letras(g, 242, 88, 'WHISPERING OAKS')
    d = pincel(g)
    for a, b in (((0, 70), (122, 62)), ((361, 62), (480, 54)), ((0, 96), (60, 128))):
        cable(d, *a, *b, 16, '#2a1036', 9, ('#ffd76b', '#ff6b7a', '#7de8ff', '#9dff9a'))
    suelo(g, '#4d2750', '#61335c', '#381b42', '#ff9c6b', 12)
    d = pincel(g)
    for x in range(0, ANCHO, 12):
        if not 132 < x < 346:
            linea(d, x, 178, x, SUELO, '#231032')
    for a, b in ((0, 128), (356, 480)):
        linea(d, a, 180, b, 180, '#231032', 2)
        linea(d, a, 189, b, 189, '#231032')
    r = random.Random(5)
    for _ in range(26):                       # confeti y boletos por el suelo
        x, y = r.randint(0, ANCHO), r.randint(SUELO + 5, ALTO - 4)
        caja(d, x, y, x + 1, y, r.choice(('#ffcf6b', '#e4607a', '#7bb8d8', '#d9a3c8')))
    halo(g, 242, 200, 150, '#ff9c57', .38, .3)
    return dict(cielo=c, fondo=f, frente=g)


def letras(im, cx, y, s):
    """Letras de 9x17 hechas de bombillas."""
    f = ImageFont.truetype(str(FUENTE), 8)
    prueba = Image.new('L', (200, 12), 0)
    d = ImageDraw.Draw(prueba)
    d.fontmode = '1'
    d.text((0, 0), s, font=f, fill=255)
    zona = prueba.getbbox()
    t = prueba.crop(zona)
    escala = 2
    x0 = cx - t.width * escala // 2
    d = pincel(im)
    for yy in range(t.height):
        for xx in range(t.width):
            if t.getpixel((xx, yy)):
                px, py = x0 + xx * escala, y + yy * 3
                caja(d, px, py, px + 1, py + 2, '#e8743a')
                caja(d, px, py, px + 1, py + 1, '#ffe08a', BOMBILLA)


def montana():
    """La via de la montana rusa, un punto por columna."""
    pts = []
    for x in range(ANCHO):
        t = x / ANCHO
        y = 128 - 42 * math.exp(-((t - .16) / .11) ** 2) - 60 * math.exp(-((t - .74) / .1) ** 2) + 26 * math.exp(-((t - .4) / .1) ** 2) + 12 * math.sin(t * 9)
        pts.append((x, round(y)))
    return pts


def carpa(im, x, base, w, alto, a, b):
    d = pincel(im)
    techo = base - round(alto * .52)
    punta = (x + w // 2, base - alto)
    n = 8
    for i in range(n):
        poli(d, [punta, (x - 5 + (w + 10) * i / n, techo), (x - 5 + (w + 10) * (i + 1) / n, techo)], a if i % 2 else b)
    for i in range(n):
        x0, x1 = x + w * i / n, x + w * (i + 1) / n - 1
        tono = mezcla(a if i % 2 else b, '#3a1346', .5 + .12 * (i > n / 2))
        caja(d, x0, techo, x1, base, tono)
        cx = x - 5 + (w + 10) * (i + .5) / n
        d.ellipse((cx - 6, techo - 4, cx + 6, techo + 5), fill=(*rgb(a if i % 2 else b), 255))
    poli(d, [(x + w * .4, base), (x + w * .5, techo + 7), (x + w * .6, base)], '#1f0d2c')
    linea(d, punta[0], punta[1] - 11, *punta, '#2a1036')
    poli(d, [(punta[0] + 1, punta[1] - 11), (punta[0] + 11, punta[1] - 8), (punta[0] + 1, punta[1] - 5)], '#ffcf6b')


def the_parish():
    """El rio y el puente al atardecer, con los balcones del barrio frances a los lados."""
    c = cielo([(0, '#30376e'), (38, '#56568f'), (76, '#a4658d'), (108, '#ec8a68'), (134, '#ffb765'), (158, '#ffe19a')])
    nubes(c, 6, 90, .5, '#6e5a93', '#e89a9a', 23, 130, 9)
    nubes(c, 74, 146, .5, '#d97a6c', '#ffe0a0', 5, 120, 6)
    astro(c, 262, 122, 25, '#fff6c8', '#ffd98a', '#ffc46b')
    ciudad(c, 160, 46, '#c07a72', ['#ffe9b0'], 12, (10, 20), .05)
    ciudad(c, 160, 28, '#96596b', ['#ffe9b0'], 3, (14, 30), .07)
    d = pincel(c)
    caja(d, 0, 160, ANCHO, SUELO, '#c9786a')      # el rio: la aplicacion lo refleja y lo mueve

    f = capa()
    d = pincel(f)
    # Puente de acero: tablero, torres y celosia (con el tramo levadizo en medio, como en el final)
    y = 148
    acero, claro = '#4a2f55', '#8a5068'
    caja(d, 0, y, ANCHO, y + 4, acero)
    linea(d, 0, y, ANCHO, y, claro)
    linea(d, 210, 92, 308, 92, acero, 2)
    for x in range(213, 304, 15):                    # tramo levadizo, ya bajado
        linea(d, x, 93, x, y, '#6b4060')
    for x0, x1 in ((0, 206), (308, 480)):
        for x in range(x0, x1, 18):
            sube = 26 + round(8 * math.sin((x - x0) / (x1 - x0) * math.pi))
            linea(d, x, y - sube, x, y, acero)
            linea(d, x, y - sube, min(x1, x + 18), y, acero)
            linea(d, x + 18, y - sube, x, y, acero)
            linea(d, x, y - sube, x + 18, y - sube, acero, 2)
    for x in (206, 304):
        caja(d, x, 76, x + 7, 168, acero)
        caja(d, x, 76, x + 1, 168, claro)
        for yy in range(82, 146, 10):
            linea(d, x, yy, x + 7, yy + 9, '#6b4060')
        caja(d, x - 3, 72, x + 10, 76, acero)
        caja(d, x + 3, 68, x + 3, 69, '#ff5a4a', BOMBILLA)
        caja(d, x - 3, 160, x + 10, 170, '#3a2446')
    for x in (60, 140, 380, 440):
        caja(d, x, y + 4, x + 6, 166, acero)
    for x, col in ((18, '#7a4458'), (52, '#5d3a5c'), (92, '#8f5a55'), (120, '#5d3a5c'), (166, '#7a4458'), (336, '#5d3a5c'), (362, '#8f5a55')):
        caja(d, x, y - 4, x + 9, y - 1, col)
        caja(d, x + 2, y - 6, x + 7, y - 4, col)

    g = capa()
    for espejo, x0 in ((False, 0), (True, 352)):
        g.alpha_composite(casa_francesa(espejo), (x0, 0))
    d = pincel(g)
    # El muelle: baranda, bolardos y la farola
    adoquines(g, '#6a4350', '#8a5a5c', '#523245', '#ffc27a', 8)
    d = pincel(g)
    for x in range(132, 350, 24):
        caja(d, x, 176, x + 2, SUELO, '#2e1c38')
        caja(d, x, 174, x + 2, 175, '#e0935f')
    linea(d, 130, 178, 350, 178, '#2e1c38', 2)
    linea(d, 130, 187, 350, 187, '#2e1c38')
    linea(d, 130, 177, 350, 177, '#d98a5e')
    farola(d, 150, SUELO + 2, 78, '#251731', '#fff0b0')
    farola(d, 330, SUELO + 2, 78, '#251731', '#fff0b0')
    cable(d, 126, 60, 354, 60, 16, '#3a2340')
    r = random.Random(2)
    for i in range(1, 24):                          # banderines de carnaval
        t = i / 24
        x, yy = 126 + 228 * t, 60 + 16 * 4 * t * (1 - t)
        poli(d, [(x - 4, yy), (x + 4, yy), (x, yy + 8)], ('#7d3f96', '#e6b43c', '#3f8f63')[i % 3])
    halo(g, 240, 204, 130, '#ffb765', .5, .28)
    return dict(cielo=c, fondo=f, frente=g)


def casa_francesa(espejo):
    w = 128
    im = Image.new('RGBA', (w, ALTO), (0, 0, 0, 0))
    d = pincel(im)
    muro, claro, oscuro, hierro = ('#a4564e', '#d07f5c', '#743a48', '#241530') if not espejo else ('#5f6f8a', '#8f9aa0', '#434c6b', '#241530')
    caja(d, 0, 34, w - 10, SUELO, muro)
    for y in range(40, SUELO, 5):
        linea(d, 0, y, w - 10, y, mezcla(muro, oscuro, .35))
    caja(d, w - 13, 34, w - 10, SUELO, claro)
    caja(d, 0, 26, w - 5, 34, oscuro)
    caja(d, 0, 26, w - 5, 27, claro)
    for x in range(4, w - 8, 8):
        caja(d, x, 30, x + 3, 33, claro)
    r = random.Random(3 + espejo)
    for piso, (y, h) in enumerate(((46, 38), (104, 40), (158, 38))):
        for x in range(12, w - 28, 34):
            on = r.random() < .5
            caja(d, x - 5, y, x + 20, y + h, '#2f5f5a' if not espejo else '#7a3a48')
            for yy in range(y + 2, y + h, 3):
                linea(d, x - 4, yy, x, yy, '#234846' if not espejo else '#5c2a3c')
                linea(d, x + 15, yy, x + 19, yy, '#234846' if not espejo else '#5c2a3c')
            caja(d, x + 1, y + 1, x + 14, y + h, '#ffce72' if on else '#2a1c3a', VENTANA if on else 255)
            linea(d, x + 8, y + 1, x + 8, y + h, '#3a2440')
            linea(d, x + 1, y + h // 2, x + 14, y + h // 2, '#3a2440')
            caja(d, x - 6, y - 3, x + 21, y - 1, claro)
    for y in (92, 150):                              # balcones de hierro
        caja(d, 0, y, w - 1, y + 3, hierro)
        linea(d, 0, y, w - 1, y, '#c97a5a')
        linea(d, 0, y - 15, w - 1, y - 15, hierro, 2)
        linea(d, 0, y - 11, w - 1, y - 11, hierro)
        for x in range(1, w, 5):
            linea(d, x, y - 14, x, y, hierro)
            if x % 10 == 1:
                d.ellipse((x + 1, y - 8, x + 4, y - 5), outline=(*rgb(hierro), 255))
        for x in (2, 44, 86, w - 3):
            linea(d, x, y - 56 if y > 100 else y - 58, x, y, hierro)
    im2 = capa()
    im2.paste(im, (0, 0))
    for i, (x, y) in enumerate(((18, 84), (60, 82), (102, 85), (34, 142), (80, 141), (112, 143))):   # helechos colgando
        copa(im2, x, y, 9, 7, ['#2f4a3a', '#4f7a4a', '#8fae5a'], 60 + i)
    im = im2.crop((0, 0, w, ALTO))
    return im.transpose(Image.Transpose.FLIP_LEFT_RIGHT) if espejo else im


def blood_harvest():
    """La granja al final del bosque: cielo rojo, el puente del tren, el maizal y el molino (las aspas las gira la aplicacion)."""
    c = cielo([(0, '#1d1233'), (40, '#43204f'), (80, '#8a2c50'), (112, '#d24a4a'), (140, '#ff8a4c'), (165, '#ffc56b')])
    nubes(c, 0, 90, .55, '#33183f', '#a0385a', 13, 140, 14, '#28123a')
    nubes(c, 70, 150, .5, '#a93a4e', '#ff9d5c', 29, 120, 7)
    astro(c, 176, 134, 28, '#ffe9a0', '#ffbf66', '#ff8a4c')
    silueta(c, lomas(168, 34, 60, 17), '#8a3350')
    for i in range(34):
        pino(c, i * 15 + (i * 7) % 11, 188, 26 + (i * 13) % 22, ['#6a2648'], i)
    # puente del tren a lo lejos
    d = pincel(c)
    linea(d, 300, 148, 480, 140, '#4a1c3e', 3)
    for x in range(306, 480, 16):
        linea(d, x, 147 - (x - 300) * .045, x - 4, 190, '#4a1c3e', 2)
        linea(d, x, 150, x + 12, 186, '#4a1c3e')

    f = capa()
    for i, (x, h, inc) in enumerate(((36, 150, .05), (92, 118, -.1), (452, 160, -.06), (404, 112, .12))):
        arbol_seco(f, x, SUELO, h, '#321338', 70 + i, 5 if h > 130 else 3, inc, .55)
    d = pincel(f)
    # Granero rojo
    x0, x1, y0 = 236, 330, 128
    caja(d, x0, y0, x1, SUELO, '#a5323f')
    for x in range(x0, x1, 5):
        linea(d, x, y0, x, SUELO, '#84253a')
    poli(d, [(x0 - 8, y0 + 2), (x0 + 12, 100), (283, 82), (x1 - 12, 100), (x1 + 8, y0 + 2)], '#a5323f')
    poli(d, [(x0 - 8, y0 + 2), (x0 + 12, 100), (283, 82), (283, 87), (x0 + 15, 104), (x0 - 2, y0 + 2)], '#e8886a')
    poli(d, [(x1 + 8, y0 + 2), (x1 - 12, 100), (283, 82), (283, 87), (x1 - 15, 104), (x1 + 2, y0 + 2)], '#5b1b36')
    caja(d, 273, 98, 293, 114, '#1a0c20')
    caja(d, 271, 96, 295, 98, '#f0d9c0')
    caja(d, 262, 146, 304, SUELO, '#1a0c20')
    for x in (260, 305):
        caja(d, x, 144, x + 2, SUELO, '#f0d9c0')
    caja(d, 260, 143, 307, 145, '#f0d9c0')
    linea(d, 242, 146, 256, SUELO - 2, '#f0d9c0')
    linea(d, 256, 146, 242, SUELO - 2, '#f0d9c0')
    linea(d, 312, 146, 326, SUELO - 2, '#f0d9c0')
    linea(d, 326, 146, 312, SUELO - 2, '#f0d9c0')
    # Silo y casa de campo
    caja(d, 334, 104, 356, SUELO, '#7d5a6a')
    caja(d, 334, 104, 339, SUELO, '#b08088')
    for y in range(110, SUELO, 9):
        linea(d, 334, y, 356, y, '#5e4158')
    d.pieslice((334, 92, 356, 116), 180, 360, fill=(*rgb('#93707c'), 255))
    caja(d, 112, 150, 164, SUELO, '#5c3a58')
    for y in range(152, SUELO, 4):
        linea(d, 112, y, 164, y, '#4a2c4c')
    poli(d, [(106, 151), (138, 122), (170, 151)], '#35183a')
    poli(d, [(118, 150), (138, 131), (158, 150)], '#6d4766')
    ventanas(d, 119, 157, 160, 176, 9, 11, 15, 20, '#1f0f26', ['#ffd070'], .7, 3, '#8a6480', '#2b1430')
    caja(d, 106, 180, 170, 182, '#35183a')
    for x in range(108, 171, 12):
        linea(d, x, 182, x, SUELO, '#35183a')
    # Torre del molino
    for dx in (-9, 9):
        linea(d, 204 + dx, SUELO, 204 + dx // 4, 92, '#2b1032', 2)
    for y in range(100, SUELO, 16):
        s = 3 + (y - 92) * .058
        linea(d, 204 - s, y, 204 + s, y, '#2b1032')
        linea(d, 204 - s, y, 204 + s + 1, y + 16, '#2b1032')

    g = capa()
    suelo(g, '#5a2f3e', '#744048', '#3f2036', '#c9604e', 33)
    d = pincel(g)
    r = random.Random(9)
    for x in range(0, ANCHO, 26):                    # cerca
        caja(d, x, 170, x + 3, SUELO + 2, '#2a1230')
        caja(d, x, 170, x, SUELO + 2, '#c0583f')
    for y in (175, 185):
        for x in range(0, ANCHO, 26):
            linea(d, x, y + r.randint(-1, 1), x + 26, y + r.randint(-1, 1), '#2a1230', 2)
    for _ in range(90):                              # hojas secas
        x, y = r.randint(0, ANCHO), r.randint(SUELO + 3, ALTO - 2)
        caja(d, x, y, x + 1, y, r.choice(('#b5523a', '#d98a3f', '#7d3038')))
    hierba(g, SUELO + 1, '#7d3038', 4, (2, 7), 3)
    halo(g, 176, 202, 130, '#ff8a4c', .42, .28)
    return dict(cielo=c, fondo=f, frente=g)


def swamp_fever():
    """El pantano: cipreses con musgo, la cabana sobre pilotes y el agua quieta (los reflejos los hace la aplicacion)."""
    c = cielo([(0, '#0d2a33'), (40, '#17474c'), (80, '#2b6f66'), (115, '#5fa077'), (142, '#b9cf86'), (160, '#f0eaa6')])
    nubes(c, 10, 110, .48, '#1f5a58', '#5fa585', 37, 130, 10)
    astro(c, 300, 100, 24, '#fdf6c0', '#e3e39a', '#d5e094')
    for i in range(30):                               # bosque en la niebla
        cipres(c, i * 17 + (i * 5) % 9, 170, 78 + (i * 23) % 50, 2, ['#7fb28a' if i % 2 else '#6aa282'], i)
    for i in range(17):
        cipres(c, i * 30 + (i * 11) % 17, 172, 100 + (i * 31) % 50, 3, ['#3f7d6e'], 50 + i, '#4c8a75')
    d = pincel(c)
    caja(d, 0, 168, ANCHO, ALTO, '#2b6f66')
    caja(d, 0, 168, ANCHO, 168, '#c9d890')

    f = capa()
    for i, (x, h, w) in enumerate(((24, 176, 9), (74, 150, 5), (398, 160, 6), (452, 186, 10), (128, 124, 4), (356, 128, 4))):
        cipres(f, x, 180 if w > 5 else 174, h, w, ['#173a40', '#2f6560'], 80 + i, '#2a5a52')
    d = pincel(f)
    # La cola de la avioneta caida
    poli(d, [(142, 172), (176, 146), (184, 148), (166, 174)], '#8fa3a0')
    poli(d, [(172, 149), (180, 122), (191, 124), (186, 149)], '#c2cdbf')
    poli(d, [(174, 143), (177, 132), (188, 133), (187, 143)], '#c4483f')
    poli(d, [(160, 158), (150, 146), (158, 144), (178, 152)], '#a9b8b0')
    linea(d, 142, 172, 176, 146, '#dfe8d4')
    # La cabana
    x0, x1, y0 = 212, 292, 122
    for x in (216, 238, 264, 286):
        caja(d, x, 158, x + 3, 184, '#16282f')
    linea(d, 218, 160, 240, 182, '#16282f')
    linea(d, 287, 160, 266, 182, '#16282f')
    caja(d, x0, y0, x1, 158, '#4d4a45')
    for x in range(x0, x1, 4):
        linea(d, x, y0, x, 158, '#38393a')
    caja(d, x0, y0, x0 + 3, 158, '#7a7560')
    poli(d, [(x0 - 10, y0 + 3), (x0 + 12, 98), (x1 - 12, 98), (x1 + 10, y0 + 3)], '#6b4a3a')
    for i in range(0, 6):
        linea(d, x0 - 9 + i * 4, y0 + 1 - i * 4, x1 + 9 - i * 4, y0 + 1 - i * 4, '#4f3630')
    linea(d, x0 + 12, 98, x1 - 12, 98, '#c79a68')
    caja(d, x0 + 10, 132, x0 + 27, 146, '#ffd878', VENTANA)
    linea(d, x0 + 18, 132, x0 + 18, 146, '#38281f')
    linea(d, x0 + 10, 139, x0 + 27, 139, '#38281f')
    caja(d, x0 + 44, 130, x0 + 59, 158, '#1b1f22')
    caja(d, x0 - 14, 158, x1 + 16, 161, '#7d5b40')
    linea(d, x0 - 14, 158, x1 + 16, 158, '#c9a06c')
    for x in (x0 - 13, x0 - 3, x1 + 4, x1 + 14):
        caja(d, x, 146, x + 1, 158, '#5a4232')
    linea(d, x0 - 13, 147, x0 - 2, 147, '#5a4232')
    linea(d, x1 + 4, 147, x1 + 15, 147, '#5a4232')
    caja(d, x1 - 13, 76, x1 - 11, 98, '#33363a')
    caja(d, x0 + 34, 126, x0 + 36, 129, '#ffe79a', BOMBILLA)
    # Pasarela de tablas que se pierde
    for x in range(306, 480, 22):
        caja(d, x, 160, x + 2, 180, '#1b3236')
    caja(d, 304, 160, 480, 163, '#5f4a38')
    linea(d, 304, 160, 480, 160, '#a98a5c')

    g = capa()
    tablas(g, '#4b4034', '#63533f', '#352e2b', '#b99a62', 6)
    for i, (x, h) in enumerate(((-6, 216), (486, 220))):
        cipres(g, x, SUELO + 10, h, 17, ['#0d2229', '#1f454a'], 100 + i, '#1b3f40')
    d = pincel(g)
    for x in range(8, 474, 58):                        # postes del muelle con cuerda
        caja(d, x, 176, x + 5, SUELO + 6, '#2a221f')
        caja(d, x, 176, x + 1, SUELO + 6, '#8f744c')
        caja(d, x - 1, 173, x + 6, 175, '#a98a5c')
        cable(d, x + 5, 181, x + 58, 181, 7, '#8c7650')
    r = random.Random(4)
    for x in list(range(0, 470, 9)):                   # juncos
        if r.random() < .55 and not 180 < x < 330:
            h = r.randint(10, 26)
            linea(d, x, SUELO, x + r.randint(-3, 3), SUELO - h, '#1d4a44')
            if r.random() < .3:
                caja(d, x, SUELO - h - 5, x + 1, SUELO - h, '#5a3c2a')
    halo(g, 300, 202, 130, '#d5e094', .28, .28)
    return dict(cielo=c, fondo=f, frente=g)


def hard_rain():
    """Ducatel bajo la tormenta: el anuncio de la hamburgueseria, el ingenio azucarero y la calle inundada."""
    c = cielo([(0, '#0b1418'), (45, '#152a2d'), (90, '#22464a'), (130, '#386a66'), (165, '#6a9a86'), (190, '#a5c2a0')])
    nubes(c, -40, 90, .7, '#0f1f24', '#2d5557', 41, 150, 22, '#0a161a')
    nubes(c, 50, 150, .58, '#1c3a3e', '#4f807a', 43, 120, 14, '#152e33')
    silueta(c, lomas(182, 30, 30, 19), '#234b4c')
    d = pincel(c)
    for x in range(-6, 480, 62):                       # postes de luz lejanos
        linea(d, x, 118, x, 190, '#1f4144')
        linea(d, x - 7, 124, x + 7, 124, '#1f4144')
        cable(d, x, 124, x + 62, 124, 8, '#1f4144')

    f = capa()
    d = pincel(f)
    # El ingenio: naves de ladrillo, chimenea, tolva y cinta
    ladrillos(f, 34, 108, 150, SUELO, '#5d3a38', '#48292e', '#77504a', 11)
    d = pincel(f)
    poli(d, [(28, 110), (92, 80), (156, 110)], '#33262e')
    linea(d, 28, 110, 92, 80, '#7d9a8c')
    ladrillos(f, 104, 22, 120, 96, '#6b4540', '#523034', '#86605a', 12)
    d = pincel(f)
    caja(d, 101, 18, 123, 23, '#8a6058')
    caja(d, 112, 14, 113, 17, '#ff5a4a', BOMBILLA)
    ventanas(d, 44, 122, 146, 192, 14, 18, 24, 30, '#1b252b', ['#ffcf6b'], .25, 7, '#8d8478', '#2c1e26')
    caja(d, 0, 90, 30, SUELO, '#3a4a4c')
    for x in range(0, 31, 4):
        linea(d, x, 90, x, SUELO, '#2c393c')
    poli(d, [(-2, 90), (15, 72), (32, 90)], '#4f6463')
    ladrillos(f, 74, 52, 100, 88, '#5d3a38', '#48292e', '#77504a', 13)
    d = pincel(f)
    poli(d, [(70, 53), (87, 42), (104, 53)], '#33262e')
    caja(d, 80, 60, 93, 72, '#ffcf6b', VENTANA)
    linea(d, 87, 60, 87, 72, '#2c1e26')
    poli(d, [(12, 78), (76, 58), (76, 66), (12, 87)], '#6a5a4c')
    linea(d, 12, 78, 76, 58, '#a08a6c')
    for x in range(34, 72, 12):
        linea(d, x, 81 - (x - 12) * .31, x, 108, '#3a2f30')
    # Hamburgueseria: local bajo con luz dentro y toldo
    caja(d, 298, 138, 436, SUELO, '#8c8a78')
    caja(d, 298, 138, 436, 141, '#c9c6a8')
    caja(d, 292, 128, 442, 138, '#c4412f')
    caja(d, 292, 128, 442, 129, '#ef7a55')
    for x in range(292, 442, 10):
        caja(d, x, 135, x + 4, 141, '#e9dfc0')
        caja(d, x + 5, 135, x + 9, 141, '#c4412f')
    for x in range(306, 400, 24):
        caja(d, x, 148, x + 19, 178, '#ffd98a', VENTANA)
        linea(d, x + 9, 148, x + 9, 178, '#6d5b3e')
        linea(d, x, 166, x + 19, 166, '#b57a3e')
    caja(d, 406, 148, 424, SUELO, '#233036')
    caja(d, 409, 151, 421, 172, '#ffe7a6', VENTANA)
    texto(f, 367, 127, 'BURGERS & SHAKES', '#fff0c8', 8, 255, True)

    g = capa()
    d = pincel(g)
    # El poste del anuncio, bien alto, como se ve llegando
    caja(d, 246, 40, 251, SUELO, '#c9c2a4')
    caja(d, 246, 40, 247, SUELO, '#f0e8c4')
    caja(d, 251, 40, 251, SUELO, '#7d7a68')
    d.rounded_rectangle((196, 32, 302, 76), 12, fill=(*rgb('#7a1f22'), 255))
    d.rounded_rectangle((199, 35, 299, 73), 10, fill=(*rgb('#e2542f'), 255))
    d.rounded_rectangle((203, 38, 295, 70), 8, fill=(*rgb('#f2dfae'), 255))
    d.pieslice((236, 39, 264, 61), 180, 360, fill=(*rgb('#d08a3c'), 255))       # hamburguesa
    for x, y in ((242, 44), (248, 42), (255, 44), (259, 47)):
        caja(d, x, y, x + 1, y, '#fff3c8')
    caja(d, 235, 50, 265, 51, '#5fa04a')
    caja(d, 236, 52, 264, 53, '#7a3a24')
    caja(d, 236, 54, 264, 55, '#d08a3c')
    texto(g, 249, 57, 'BURGER TANK', '#b8261f', 8, NEON, True)
    for x in range(204, 296, 7):
        caja(d, x, 36, x + 1, 36, '#fff0a8', BOMBILLA)
        caja(d, x, 71, x + 1, 72, '#fff0a8', BOMBILLA)
    caja(d, 224, 80, 274, 94, '#7a1f22')
    caja(d, 226, 82, 272, 92, '#c4412f')
    texto(g, 249, 82, 'OPEN 24H', '#fff0c8', 8, NEON, True)
    carretera(g, '#2a4347', '#3a5a5c', '#1d3137', '#9fc4b0', '#8c8f62', 27)
    d = pincel(g)
    farola(d, 172, SUELO + 1, 104, '#16262b', '#fff2b8', 16)
    farola(d, 460, SUELO + 1, 110, '#16262b', '#fff2b8', -16)
    coche(g, 92, SUELO + 6, '#6d7f86', '#4a5960', '#1c2b31', '#fff2b8')
    return dict(cielo=c, fondo=f, frente=g)


def el_metro():
    """La estacion de No Mercy: azulejos, arcos con luz de la calle, anuncios y el anden (el tren lo mueve la aplicacion)."""
    c = Image.new('RGBA', (ANCHO, ALTO), (*rgb('#20283a'), 255))
    d = pincel(c)
    caja(d, 0, 0, ANCHO, 40, '#171c2c')
    for x in range(-20, ANCHO, 60):                      # vigas
        poli(d, [(x, 0), (x + 12, 0), (x + 20, 40), (x + 8, 40)], '#222a3e')
        linea(d, x + 12, 0, x + 20, 40, '#33405a')
    for x in range(18, ANCHO, 74):                        # ventanales en arco
        d.pieslice((x, 6, x + 46, 52), 180, 360, fill=(*rgb('#5fa6a4'), 255))
        caja(d, x, 29, x + 46, 38, '#5fa6a4')
        d.arc((x, 6, x + 46, 52), 180, 360, fill=(*rgb('#0f1322'), 255), width=2)
        for k in (11, 23, 35):
            linea(d, x + k, 6, x + k, 38, '#0f1322')
        linea(d, x, 24, x + 46, 24, '#0f1322')
    caja(d, 0, 40, ANCHO, 44, '#4b5c74')
    caja(d, 0, 45, ANCHO, 46, '#10141f')
    muro, junta = '#5d7480', '#4a5e6c'
    caja(d, 0, 47, ANCHO, 176, muro)                       # azulejo
    for y in range(47, 176, 6):
        linea(d, 0, y, ANCHO, y, junta)
        for x in range((y // 6 % 2) * 5, ANCHO, 10):
            linea(d, x, y, x, y + 5, junta)
    caja(d, 0, 62, ANCHO, 76, '#2c6d78')
    caja(d, 0, 62, ANCHO, 63, '#8fd0c4')
    caja(d, 0, 75, ANCHO, 76, '#1d4a56')
    for x in (102, 244, 383):
        caja(d, x, 64, x + 62, 74, '#e9efe6')
        texto(c, x + 31, 63, 'MERCY ST', '#1d3a48', 8, 255, True)
    r = random.Random(8)
    m = ruido(34, 26, 3) > .66                              # humedad y mugre
    y, x = np.arange(ALTO)[:, None], np.arange(ANCHO)[None, :]
    pintar(c, m & (y > 78) & (y < 176) & (trama() > .35), '#46586a')
    d = pincel(c)
    for x, t1, t2, col, tinta in ((79, 'EVAC', 'NOW', '#e6b43c', '#2a1c20'), (140, 'WASH', 'HANDS', '#cfe3df', '#285a6a'), (222, 'CEDA', 'INFO', '#d95a3f', '#fff0d8'),
                                  (284, 'CURFEW', '9 PM', '#e6b43c', '#2a1c20'), (364, 'SAFE', 'ROOM', '#c43a4a', '#ffffff'), (424, 'MISS', 'YOU', '#cfe3df', '#7a3a4a')):
        caja(d, x - 1, 91, x + 47, 137, '#1d2534')
        caja(d, x, 92, x + 46, 136, col)
        texto(c, x + 23, 96, t1, tinta, 8, 255, True)
        texto(c, x + 23, 106, t2, tinta, 8, 255, True)
        caja(d, x + 6, 119, x + 40, 120, tinta)
        caja(d, x + 6, 124, x + 32, 125, tinta)
        caja(d, x + 6, 129, x + 36, 130, tinta)
        poli(d, [(x + 47, 136), (x + 36, 136), (x + 47, 126)], muro)
    caja(d, 0, 140, ANCHO, 176, '#33414f')
    caja(d, 0, 176, ANCHO, SUELO, '#0e121c')                 # foso de las vias
    linea(d, 0, 184, ANCHO, 184, '#6d7a8c')
    linea(d, 0, 185, ANCHO, 185, '#2a3342')
    linea(d, 0, 191, ANCHO, 191, '#8c9ab0')
    for x in range(0, ANCHO, 11):
        caja(d, x, 187, x + 5, 189, '#2a2430')

    f = capa()                                              # delante del tren: columnas
    d = pincel(f)
    for x in (54, 196, 338, 474):
        caja(d, x, 40, x + 15, SUELO, '#2a4e5c')
        caja(d, x, 40, x + 4, SUELO, '#4f8a8f')
        caja(d, x + 12, 40, x + 15, SUELO, '#1a3340')
        caja(d, x - 3, 40, x + 18, 47, '#3a6a76')
        caja(d, x - 3, 47, x + 18, 48, '#142530')
        for y in range(56, SUELO, 14):
            caja(d, x + 6, y, x + 7, y + 1, '#1a3340')
        caja(d, x - 2, SUELO - 6, x + 17, SUELO, '#1a3340')
    for x in (100, 246, 392):                                # lamparas del anden
        linea(d, x + 16, 40, x + 16, 52, '#10141f')
        poli(d, [(x, 57), (x + 32, 57), (x + 26, 52), (x + 6, 52)], '#3a4a5c')
        caja(d, x + 3, 58, x + 29, 59, '#f4ffd8', NEON)

    g = capa()
    suelo(g, '#3f4c5c', '#516174', '#2c3646', '#e6b43c', 14)
    d = pincel(g)
    caja(d, 0, SUELO, ANCHO, SUELO + 1, '#f0c23c')
    caja(d, 0, SUELO + 2, ANCHO, SUELO + 6, '#c79a2c')
    for x in range(0, ANCHO, 6):
        caja(d, x, SUELO + 3, x + 2, SUELO + 4, '#f0d47a')
    caja(d, 0, SUELO + 7, ANCHO, SUELO + 7, '#1d2432')
    for i, y in enumerate((212, 226, 246)):
        linea(d, 0, y, ANCHO, y, '#323e4e')
    for k in range(-14, 15):
        linea(d, 240 + k * 26, SUELO + 8, 240 + k * 52, ALTO, '#323e4e')
    for x in (112, 372):                                      # bancas y bote
        caja(d, x, 186, x + 48, 189, '#8a5a3c')
        linea(d, x, 186, x + 48, 186, '#c98a55')
        caja(d, x + 4, 190, x + 6, SUELO + 6, '#1a2230')
        caja(d, x + 42, 190, x + 44, SUELO + 6, '#1a2230')
    caja(d, 296, 180, 310, SUELO + 5, '#2f5a4a')
    caja(d, 294, 177, 312, 180, '#5a9478')
    caja(d, 296, 180, 298, SUELO + 5, '#4a8068')
    for x in (116, 262, 408):
        halo(g, x, 208, 58, '#cfe8c8', .34, .3)
    return dict(cielo=c, fondo=f, frente=g)


def dead_air():
    """El aeropuerto en llamas: cielo naranja, la torre de control, el avion partido y la pista encendida."""
    c = cielo([(0, '#1a0d1c'), (38, '#3d1626'), (76, '#7d2a26'), (108, '#c94f26'), (138, '#f58a30'), (164, '#ffc65c'), (184, '#ffe79a')])
    nubes(c, -20, 100, .62, '#241022', '#8a3426', 53, 130, 18, '#1b0b1c')
    nubes(c, 60, 150, .54, '#8a3224', '#ffa544', 57, 120, 9)
    silueta(c, lomas(176, 22, 54, 3), '#7a2e2c')
    ciudad(c, SUELO, 44, '#5a2230', ['#ffd070'], 21, (12, 26), .06)

    f = capa()
    d = pincel(f)
    # Terminal y hangar
    caja(d, 0, 146, 128, SUELO, '#43202f')
    caja(d, 0, 143, 132, 147, '#8f4238')
    for x in range(4, 126, 12):
        caja(d, x, 154, x + 8, 168, '#ffb84c' if x % 5 else '#2a1424', VENTANA if x % 5 else 255)
    texto(f, 62, 133, 'METRO INTL', '#ffe0a0', 8, NEON, True)
    d.pieslice((388, 112, 500, 232), 180, 360, fill=(*rgb('#4d2632'), 255))
    d.arc((388, 112, 500, 232), 180, 360, fill=(*rgb('#c4603c'), 255), width=2)
    caja(d, 404, 152, 480, SUELO, '#1c0e1a')
    for x in range(404, 480, 13):
        linea(d, x, 152, x, SUELO, '#3a1c2a')
    # Torre de control
    poli(d, [(150, SUELO), (156, 84), (172, 84), (178, SUELO)], '#54293a')
    poli(d, [(150, SUELO), (156, 84), (160, 84), (157, SUELO)], '#a14f40')
    for y in range(96, SUELO, 14):
        caja(d, 162, y, 165, y + 4, '#ffcf6b' if y % 4 else '#2a1424', VENTANA if y % 4 else 255)
    poli(d, [(142, 66), (186, 66), (178, 84), (150, 84)], '#2a1424')
    poli(d, [(145, 68), (183, 68), (177, 80), (152, 80)], '#ffd98a', VENTANA)
    for x in (153, 164, 174):
        linea(d, x, 68, x, 80, '#2a1424')
    caja(d, 140, 62, 188, 66, '#8f4238')
    caja(d, 150, 56, 178, 62, '#54293a')
    linea(d, 164, 38, 164, 56, '#2a1424')
    linea(d, 156, 46, 156, 56, '#2a1424')
    caja(d, 164, 36, 164, 37, '#ff4d3a', BOMBILLA)

    g = capa()
    # El avion partido: cabina a la derecha, cola detras
    d = pincel(g)
    poli(d, [(300, 92), (322, 92), (346, 150), (314, 150)], '#d8dce0')
    poli(d, [(304, 100), (322, 100), (331, 122), (311, 122)], '#c4412f')
    poli(d, [(290, 146), (400, 146), (400, 182), (300, 182)], '#c9ced6')
    poli(d, [(214, 162), (240, 146), (292, 143), (300, 148), (296, 186), (232, 188), (214, 178)], '#e6e9ee')
    poli(d, [(214, 172), (300, 172), (296, 188), (232, 190), (214, 180)], '#9aa3b4')
    poli(d, [(224, 157), (240, 148), (250, 148), (246, 158)], '#26304a')
    linea(d, 236, 150, 233, 158, '#e6e9ee')
    caja(d, 214, 166, 400, 168, '#c4412f')
    for x in range(256, 396, 9):
        if not 286 < x < 304:
            caja(d, x, 156, x + 3, 160, '#26304a')
    poli(d, [(292, 142), (304, 146), (298, 156), (306, 164), (298, 174), (304, 184), (292, 188)], '#24131f')
    poli(d, [(316, 176), (384, 176), (430, 196), (352, 196)], '#8a93a6')
    linea(d, 316, 176, 384, 176, '#dfe4ea')
    poli(d, [(290, 146), (400, 146), (400, 149), (290, 149)], '#f4f6f8')
    carretera(g, '#4a2a36', '#5f3840', '#331c2a', '#ff9a48', '#c98a5a', 44)
    d = pincel(g)
    r = random.Random(3)
    for _ in range(22):                                        # restos
        x, y = r.randint(190, 420), r.randint(SUELO - 2, SUELO + 9)
        poli(d, [(x, y), (x + r.randint(3, 8), y - r.randint(2, 5)), (x + r.randint(5, 11), y + 1)], r.choice(('#9aa3b4', '#5f3840', '#c9ced6')))
    for x in range(10, ANCHO, 47):                              # luces de pista
        caja(d, x, SUELO + 12, x + 3, SUELO + 14, '#2a1420')
        caja(d, x + 1, SUELO + 10, x + 2, SUELO + 11, '#9fe8ff', BOMBILLA)
    caja(d, 96, 176, 128, SUELO + 4, '#d9a62c')                  # carrito de equipaje
    caja(d, 96, 176, 128, 178, '#ffd76b')
    caja(d, 132, 186, 172, SUELO + 2, '#7a5a3a')
    for x, col in ((134, '#4a6a9a'), (147, '#a33a4a'), (159, '#5a7a4a')):
        caja(d, x, 176, x + 11, 185, col)
    for x in (102, 122, 138, 166):
        d.ellipse((x - 3, SUELO, x + 3, SUELO + 6), fill=(*rgb('#1a0d18'), 255))
    halo(g, 300, 204, 150, '#ff9a48', .45, .28)
    return dict(cielo=c, fondo=f, frente=g)


def dead_center():
    """El atrio del Liberty Mall: tragaluz, estandartes, tiendas encendidas y el auto azul en su tarima."""
    c = Image.new('RGBA', (ANCHO, ALTO), (*rgb('#e8c79a'), 255))
    d = pincel(c)
    caja(d, 0, 0, ANCHO, 64, '#5a4a66')
    poli(d, [(96, 0), (384, 0), (352, 52), (128, 52)], '#ffe9b8')                # tragaluz
    poli(d, [(110, 0), (370, 0), (340, 46), (140, 46)], '#a8d8e8')
    nub = capa()
    pintar(nub, (ruido(60, 12, 4, 3) > .55), '#e4f4f4')
    m = np.zeros((ALTO, ANCHO), bool)
    for y in range(0, 46):
        m[y, 110 + round(y * .65):370 - round(y * .65)] = True
    pintar(c, m & hecha(nub), '#e4f4f4')
    d = pincel(c)
    for k in range(-5, 6):
        linea(d, 240 + k * 26, 0, 240 + k * 20, 48, '#6d5a70', 2)
    for y in (14, 31, 47):
        linea(d, 110 + y * .65, y, 370 - y * .65, y, '#6d5a70', 2)
    caja(d, 0, 52, ANCHO, 60, '#8a7088')
    caja(d, 0, 60, ANCHO, 62, '#3f3350')
    # Piso de arriba con tiendas
    muro = '#d9ac84'
    caja(d, 0, 62, ANCHO, 118, muro)
    tiendas = ((4, 'SHOES', '#d6455a'), (86, 'GUN SHOP', '#3b6fb0'), (170, 'LIBERTY', '#ffffff'), (314, 'CINEMA', '#e0a030'), (398, 'TOYS', '#4aa06a'))
    for x, nombre, col in tiendas:
        if nombre == 'LIBERTY':
            continue
        caja(d, x, 66, x + 72, 117, '#7a5a62')
        caja(d, x + 3, 80, x + 69, 116, '#fff0c0', VENTANA)
        for k in range(x + 3, x + 70, 16):
            linea(d, k, 80, k, 116, '#7a5a62')
        for k in range(x + 8, x + 66, 16):
            caja(d, k, 102, k + 6, 116, mezcla(col, '#4a3a4c', .35))
            caja(d, k + 1, 97, k + 5, 101, mezcla(col, '#ffffff', .25))
        caja(d, x + 1, 67, x + 71, 78, col)
        texto(c, x + 36, 67, nombre, '#fff6e0', 8, NEON, True)
    caja(d, 164, 64, 306, 117, '#f0d2a4')
    for x in (164, 302):
        caja(d, x, 62, x + 5, 118, '#b98a70')
    texto(c, 236, 68, 'LIBERTY', '#2f5fa8', 16, 255, True)
    texto(c, 236, 86, 'MALL', '#c8394a', 16, 255, True)
    for x, y in ((176, 76), (296, 76), (186, 96), (286, 96)):
        poli(d, [(x, y - 4), (x + 1, y - 1), (x + 4, y - 1), (x + 2, y + 1), (x + 3, y + 4), (x, y + 2), (x - 3, y + 4), (x - 2, y + 1), (x - 4, y - 1), (x - 1, y - 1)], '#c8394a')
    caja(d, 0, 118, ANCHO, 127, '#8a6474')                                       # forjado y barandal
    caja(d, 0, 118, ANCHO, 119, '#ffe2b0')
    # Planta baja
    caja(d, 0, 128, ANCHO, SUELO, '#a87a70')
    for x, nombre, col in ((0, 'BOOKS', '#8a4aa0'), (96, 'PIZZA', '#d6553a'), (312, 'MUSIC', '#2f8a9a'), (402, 'SPORTS', '#d08a2c')):
        caja(d, x, 132, x + 76, SUELO, '#5a4054')
        caja(d, x + 4, 148, x + 72, SUELO, '#ffdf9a', VENTANA)
        for k in range(x + 4, x + 73, 17):
            linea(d, k, 148, k, SUELO, '#5a4054', 2)
        for k in range(x + 10, x + 70, 17):
            caja(d, k, 176, k + 8, SUELO, mezcla(col, '#4a3a4c', .3))
            caja(d, k + 1, 166, k + 6, 175, mezcla(col, '#ffffff', .2))
        caja(d, x + 2, 134, x + 74, 146, col)
        texto(c, x + 38, 134, nombre, '#fff6e0', 8, NEON, True)

    f = capa()
    d = pincel(f)
    for x in range(0, ANCHO, 6):                                                # barandal de cristal
        linea(d, x, 106, x, 118, '#6a4a60')
    linea(d, 0, 105, ANCHO, 105, '#fff0c8', 2)
    for x, col, alto in ((150, '#c8394a', 52), (304, '#c8394a', 52)):    # estandartes
        caja(d, x, 50, x + 17, 50 + alto, col)
        caja(d, x, 50, x + 3, 50 + alto, mezcla(col, '#ffffff', .25))
        poli(d, [(x, 50 + alto), (x + 17, 50 + alto), (x + 17, 58 + alto), (x + 9, 52 + alto), (x, 58 + alto)], col)
        texto(f, x + 9, 56, 'S', '#fff6e0', 16, 255, True)
        texto(f, x + 9, 70, 'A', '#fff6e0', 8, 255, True)
        texto(f, x + 9, 78, 'L', '#fff6e0', 8, 255, True)
        if alto > 50:
            texto(f, x + 9, 86, 'E', '#fff6e0', 8, 255, True)
    for x in (72, 392):                                                         # columnas
        caja(d, x, 56, x + 15, SUELO, '#c99a7c')
        caja(d, x, 56, x + 4, SUELO, '#f4d2a4')
        caja(d, x + 12, 56, x + 15, SUELO, '#8f6664')
        caja(d, x - 3, 118, x + 18, 127, '#a87a70')
    # Escaleras electricas (los peldanos los mueve la aplicacion)
    for signo, x in ((1, 104), (-1, 375)):
        poli(d, [(x, SUELO), (x + signo * 22, SUELO), (x + signo * 82, 128), (x + signo * 82, 119), (x + signo * 70, 119)], '#6a5876')
        poli(d, [(x + signo * 6, SUELO), (x + signo * 22, SUELO), (x + signo * 82, 128), (x + signo * 82, 123)], '#4a3a50')
        linea(d, x - signo * 4, SUELO - 12, x + signo * 66, 106, '#2a2036', 3)
        linea(d, x - signo * 4, SUELO - 14, x + signo * 66, 104, '#c9b8cc')
        for k in range(0, 66, 9):
            linea(d, x + signo * k, SUELO - 14 - k * 1.28, x + signo * k, SUELO - 1 - k * 1.1, '#8a7a94')

    g = capa()
    suelo(g, '#96706c', '#a27a74', '#745660', '#ffe2b0', 15)
    d = pincel(g)
    for k in range(-16, 17):
        linea(d, 240 + k * 26, SUELO + 1, 240 + k * 50, ALTO, '#7f5f64')
    for y in (204, 215, 230, 250):
        linea(d, 0, y, ANCHO, y, '#7f5f64')
    # Tarima con cuerda y el auto de carreras
    d.ellipse((160, 184, 320, 212), fill=(*rgb('#3a2c44'), 255))
    d.ellipse((160, 180, 320, 206), fill=(*rgb('#c8394a'), 255))
    d.ellipse((164, 180, 316, 203), fill=(*rgb('#5a4660'), 255))
    for a in range(0, 180, 9):
        x, y = 240 + 78 * math.cos(math.radians(a)), 194 + 13 * math.sin(math.radians(a))
        caja(d, x, y, x + 1, y + 1, '#ffe9a0', BOMBILLA)
    auto(g, 184, 194)
    d = pincel(g)
    for x in (160, 316):
        caja(d, x, 176, x + 2, SUELO + 4, '#d9b04a')
        caja(d, x - 1, 173, x + 3, 175, '#ffe08a')
    for x in (34, 426):                                                        # macetas
        caja(d, x, 184, x + 22, SUELO + 5, '#7a4a44')
        caja(d, x - 1, 182, x + 23, 185, '#b0705c')
        copa(g, x + 11, 168, 19, 18, ['#2f5a3e', '#4f8a4a', '#8fbf5a'], x)
    halo(g, 240, 214, 150, '#fff0c0', .34, .3)
    return dict(cielo=c, fondo=f, frente=g)


def auto(im, x, base):
    """Auto de carreras azul, de costado, con el numero y las franjas."""
    d = pincel(im)
    poli(d, [(x, base - 6), (x + 2, base - 17), (x + 28, base - 20), (x + 44, base - 32), (x + 74, base - 32), (x + 90, base - 20), (x + 108, base - 18), (x + 112, base - 6)], '#3a63c8')
    poli(d, [(x, base - 6), (x + 1, base - 12), (x + 112, base - 11), (x + 112, base - 5)], '#26408c')
    linea(d, x + 3, base - 17, x + 28, base - 20, '#9ab8f4')
    linea(d, x + 44, base - 32, x + 74, base - 32, '#9ab8f4')
    linea(d, x + 90, base - 20, x + 107, base - 18, '#9ab8f4')
    poli(d, [(x + 34, base - 20), (x + 46, base - 30), (x + 57, base - 30), (x + 57, base - 20)], '#1c2540')
    poli(d, [(x + 60, base - 30), (x + 73, base - 30), (x + 84, base - 20), (x + 60, base - 20)], '#1c2540')
    linea(d, x + 38, base - 21, x + 47, base - 29, '#6d86c8')
    d.ellipse((x + 53, base - 20, x + 69, base - 6), fill=(*rgb('#fff3d8'), 255))
    texto(im, x + 61, base - 19, '4', '#c8394a', 8, 255, True)
    caja(d, x + 1, base - 14, x + 36, base - 13, '#ffffff')
    caja(d, x + 80, base - 14, x + 111, base - 13, '#ffffff')
    for wx in (x + 22, x + 92):
        d.ellipse((wx - 9, base - 15, wx + 9, base + 3), fill=(*rgb('#16121f'), 255))
        d.ellipse((wx - 5, base - 11, wx + 5, base - 1), fill=(*rgb('#c9ced6'), 255))
        d.ellipse((wx - 2, base - 8, wx + 2, base - 4), fill=(*rgb('#c8394a'), 255))
    caja(d, x + 109, base - 16, x + 111, base - 14, '#fff3b0', BOMBILLA)


def last_stand():
    """El faro: mar de noche, luna, pinos y el haz que gira (lo dibuja la aplicacion)."""
    c = cielo([(0, '#071326'), (40, '#0d2440'), (80, '#173f5c'), (112, '#2f6a74'), (138, '#6f9f7c'), (158, '#c9cf84')])
    nubes(c, 0, 100, .52, '#10294a', '#3a6a84', 61, 130, 12, '#0c1f3a')
    nubes(c, 80, 156, .5, '#3a7274', '#c0d090', 63, 120, 7)
    astro(c, 128, 58, 18, '#f6f3d0', '#cfd8b0', '#8fc0b0', [(-5, -3, 3), (5, 5, 3)])
    silueta(c, lomas(156, 26, 80, 27), '#2a5666', 160)
    d = pincel(c)
    caja(d, 0, 158, ANCHO, ALTO, '#1d4a60')
    caja(d, 0, 158, ANCHO, 158, '#c9d8a0')

    f = capa()
    # El penasco con el faro
    alt = np.full(ANCHO, 999.0)
    x = np.arange(ANCHO)
    roca = 150 + np.abs(x - 330) ** 1.5 * .06 + (ruido(16, 1, 5, 3)[0] - .5) * 12
    alt[250:420] = roca[250:420]
    silueta(f, alt, '#1a2c3c', SUELO)
    textura(f, (250, 140, 420, SUELO), '#2c4656', 6, 14, 6, .56)
    textura(f, (250, 140, 420, SUELO), '#48707a', 9, 10, 4, .74)
    d = pincel(f)
    poli(d, [(316, 156), (321, 66), (341, 66), (346, 156)], '#e4e2cc')
    for k, y in enumerate(range(66, 156, 18)):
        if k % 2:
            a = (y - 66) / 90 * 5
            b = (y + 18 - 66) / 90 * 5
            poli(d, [(321 - a, y), (341 + a, y), (341 + b, y + 18), (321 - b, y + 18)], '#c23b3f')
    poli(d, [(336, 66), (341, 66), (346, 156), (339, 156)], mezcla('#e4e2cc', '#1a2c3c', .5))
    for y in (84, 108, 134):
        caja(d, 329, y, 332, y + 5, '#ffe08a', VENTANA)
    caja(d, 316, 62, 346, 66, '#27343f')
    linea(d, 316, 56, 346, 56, '#27343f')
    for xx in range(316, 347, 5):
        linea(d, xx, 56, xx, 62, '#27343f')
    caja(d, 322, 46, 340, 61, '#fff6c0', NEON)
    for xx in (322, 328, 334, 340):
        linea(d, xx, 46, xx, 61, '#27343f')
    poli(d, [(318, 46), (344, 46), (333, 36), (329, 36)], '#c23b3f')
    linea(d, 331, 30, 331, 36, '#27343f')
    # Casa del farero
    caja(d, 350, 138, 386, 160, '#5b6a6c')
    poli(d, [(345, 139), (368, 122), (391, 139)], '#3a2c38')
    ventanas(d, 355, 143, 386, 156, 7, 9, 12, 14, '#1a222c', ['#ffd878'], .8, 5, None, '#2c3840')
    for i, (xx, h) in enumerate(((262, 42), (276, 54), (292, 46), (400, 50), (412, 38))):
        pino(f, xx, 172, h, ['#0f2a34', '#24505a'], i)

    g = capa()
    for i, (xx, h) in enumerate(((-4, 150), (24, 128), (52, 104), (78, 84), (424, 110), (448, 138), (476, 156), (104, 62))):
        pino(g, xx, SUELO + 2, h, ['#08161f', '#16343c'], 20 + i)
    suelo(g, '#27404a', '#38565c', '#1a2c36', '#9fb48a', 51)
    d = pincel(g)
    hierba(g, SUELO, '#24505a', 6, (2, 7), 2)
    hierba(g, SUELO, '#4f7a6c', 8, (1, 4), 5)
    d = pincel(g)
    for x0 in range(130, 420, 30):                                             # cerca de madera y cuerda
        caja(d, x0, 178, x0 + 3, SUELO + 2, '#12232c')
        caja(d, x0, 178, x0, SUELO + 2, '#8fa888')
        cable(d, x0 + 3, 182, x0 + 30, 182, 4, '#6d7f6c')
    for i, (xx, yy) in enumerate(((60, 226), (190, 250), (404, 236), (300, 222))):     # piedras
        copa(g, xx, yy, 13, 5, ['#1a2c36', '#3a5660', '#6d8a88'], 90 + i, hueco=.1)
    return dict(cielo=c, fondo=f, frente=g)


# ---------- El refugio de la entrada ----------

PUERTA = (194, 52, 286, 213)   # el hueco de la puerta: SafeRoom.cs usa las mismas medidas


# Letras de la pared en una caja de 28 de alto: (ancho, contorno, hueco). Dibujadas a mano: gruesas y estrechas, como las del titulo del juego.
PINTADA = {
    'L': (13, [(0, 0), (6.5, 0), (6.5, 21.5), (13, 21.5), (13, 28), (0, 28)], []),
    'E': (13, [(0, 0), (13, 0), (13, 6), (6.5, 6), (6.5, 11), (12, 11), (12, 16.6), (6.5, 16.6), (6.5, 22), (13, 22), (13, 28), (0, 28)], []),
    'F': (13, [(0, 0), (13, 0), (13, 6), (6.5, 6), (6.5, 11.4), (12, 11.4), (12, 17), (6.5, 17), (6.5, 28), (0, 28)], []),
    'T': (15, [(0, 0), (15, 0), (15, 6.4), (10.8, 6.4), (10.8, 28), (4.2, 28), (4.2, 6.4), (0, 6.4)], []),
    'D': (17, [(0, 0), (9, 0), (14, 2), (17, 7), (17, 21), (14, 26), (9, 28), (0, 28)], [(6.3, 6), (8.4, 6), (10.8, 8.6), (10.8, 19.4), (8.4, 22), (6.3, 22)]),
    'A': (18, [(5.6, 0), (12.4, 0), (18, 28), (11.6, 28), (10.9, 23.4), (7.1, 23.4), (6.4, 28), (0, 28)], [(8.4, 7), (9.6, 7), (10.9, 18), (7.1, 18)]),
    '4': (19, [(8.6, 0), (15.6, 0), (15.6, 16), (19, 16), (19, 22), (15.6, 22), (15.6, 28), (9.2, 28), (9.2, 22), (0, 22), (0, 16)], [(9.4, 7.4), (9.4, 16), (5, 16)]),
    '2': (17, [(0, 10), (0, 6), (2.4, 2), (6.4, 0), (10.6, 0), (14.6, 2), (17, 6), (17, 11), (15, 15), (9.6, 21.6), (17, 21.6), (17, 28), (0, 28), (0, 22.4),
               (9, 12.4), (10.6, 9.6), (10.6, 7.6), (9.4, 6), (7.6, 6), (6.4, 7.6), (6.4, 10)], []),
}


def pintada(im, x, y, frase, color, semilla, escala=1.12, cae=.035, largos=(5, 20)):
    """Una frase con spray en la pared: letras gruesas y carcomidas, la nube de pintura alrededor y los chorros que escurren."""
    r = random.Random(semilla)
    k = 4                                                              # se dibuja al cuadruple y se decide pixel a pixel
    grande = Image.new('L', (im.width * k, im.height * k), 0)
    m = ImageDraw.Draw(grande)
    px, cajas = x, []
    for letra in frase:
        if letra == ' ':
            px += 8 * escala
            continue
        ancho, contorno, hueco = PINTADA[letra]
        sube, gira = r.uniform(-.8, .8) - (px - x) * cae, r.uniform(-.02, .02)
        for forma, tinta in ((contorno, 255), (hueco, 0)):
            if forma:
                m.polygon([((px + a * escala - (b - 14) * gira * escala) * k, (y + sube + b * escala + (a - ancho / 2) * gira * escala) * k) for a, b in forma], fill=tinta)
        cajas.append((px, px + ancho * escala, y + sube + 28 * escala))
        px += (ancho + 2.4) * escala
    suave = np.array(grande.filter(ImageFilter.GaussianBlur(k * .7)).resize(im.size, Image.Resampling.BOX)) / 255
    lleno = suave + (ruido(3, 3, semilla, 2) - .5) * .5 > .5          # el canto, mordido
    podrido = (ruido(4, 5, semilla + 3, 2) > .775) | (ruido(12, 1.6, semilla + 5, 2) > .83)
    lleno &= ~podrido
    # La nube del spray: mas densa junto a la letra
    nube = np.array(grande.filter(ImageFilter.GaussianBlur(k * 3)).resize(im.size, Image.Resampling.BOX)) / 255
    pared = np.array(im.convert('L')).astype(float)
    pintar(im, ~lleno & (nube > .1) & (nube * .75 > trama() + .06), mezcla(color, '#6d594b', .62))
    pintar(im, lleno, color)
    junta = lleno & (pared < 84)                                       # se notan los ladrillos de debajo
    pintar(im, junta, mezcla(color, '#4a3a36', .3))
    pintar(im, lleno & (ruido(9, 12, semilla + 7, 3) > .6), mezcla(color, '#5d4b45', .2))
    pintar(im, lleno & ~np.roll(lleno, 1, 0) & (ruido(6, 3, semilla + 9, 2) > .4), mezcla(color, '#ffffff', .3))
    # Chorros: nacen en los cantos de abajo, se afinan y acaban en gota
    d = pincel(im)
    oscuro = mezcla(color, '#5d2a2a' if color[1:3] > 'c0' and color[3:5] < '80' else '#8a7a66', .3)
    for izq, der, pie in cajas:
        sitios = [(c, f) for c in range(round(izq) + 1, round(der) - 1) for f in range(int(pie) - 34, min(im.height - 1, int(pie) + 1))
                  if lleno[f, c] and not lleno[f + 1:f + 4, c].any()]
        bajos = [s for s in sitios if s[1] > pie - 5] or sitios
        usados = []
        for _ in range(r.choice((2, 3, 3))):
            libres = [s for s in (bajos if r.random() < .8 else sitios) if all(abs(s[0] - u) > 2 for u in usados)]
            if not libres:
                break
            c, f = r.choice(libres)
            usados.append(c)
            largo = r.randint(*largos)
            caja(d, c, f, c + 1, f + max(2, largo // 3), color)
            linea(d, c, f, c, f + largo, color)
            linea(d, c + 1, f + max(2, largo // 3) + 1, c + 1, f + largo // 2, oscuro)
            caja(d, c, f + largo - 2, c + 1, f + largo, color)
            d.point((c + 1, f + largo), fill=(*rgb(oscuro), 255))
    for _ in range(len(frase) * 7):                                    # salpicaduras
        a, b = r.randint(round(x) - 5, round(px) + 4), r.randint(round(y) - 6, round(y + 28 * escala) + 7)
        if not lleno[b, a]:
            d.point((a, b), fill=(*rgb(mezcla(color, '#5d4b45', .3)), 255))


def botiquin(d, x, y):
    caja(d, x, y, x + 17, y + 11, '#b5303a')
    caja(d, x, y, x + 17, y, '#e8605c')
    caja(d, x, y + 11, x + 17, y + 11, '#6e1c2a')
    caja(d, x + 6, y - 2, x + 11, y - 1, '#6e1c2a')
    caja(d, x + 4, y + 2, x + 13, y + 9, '#f0e8dc')
    caja(d, x + 8, y + 3, x + 9, y + 8, '#d8303a')
    caja(d, x + 6, y + 5, x + 11, y + 6, '#d8303a')


def refugio():
    """El cuarto seguro por dentro, mirando a la puerta. El hueco de la puerta queda vacio: detras se ve el inicio."""
    im = capa()
    d = pincel(im)
    r = random.Random(41)
    x, y = malla()
    alto_muro, zocalo = 150, 214
    # Pared: bloques pintados en dos colores, con humedad y pintura caida
    caja(d, 0, 0, ANCHO - 1, zocalo, '#7a6656')
    caja(d, 0, alto_muro, ANCHO - 1, zocalo, '#35585a')
    for f, y0 in enumerate(range(14, zocalo, 13)):
        for x0 in range(-(f % 2) * 14, ANCHO, 28):
            arriba = y0 < alto_muro - 6
            t = r.random()
            c = ('#85705d' if arriba else '#3c6263') if t < .2 else ('#705c4f' if arriba else '#2f5052') if t < .42 else None
            if c:
                caja(d, x0 + 1, y0 + 1, x0 + 27, min(zocalo, y0 + 12), c)
            linea(d, x0, y0, x0 + 28, y0, '#5f4d45' if arriba else '#284547')
            linea(d, x0, y0, x0, min(zocalo, y0 + 12), '#5f4d45' if arriba else '#284547')
            linea(d, x0 + 1, y0 + 1, x0 + 27, y0 + 1, '#927c66' if arriba else '#467071')
    n = ruido(34, 22, 7, 4)
    pared = y < zocalo
    pintar(im, pared & (n > .66) & (trama() > .45), '#5c4a43')
    pintar(im, pared & (y > alto_muro) & (ruido(26, 10, 9, 3) > .62), '#6b5a4e')
    franja = (np.abs(y - alto_muro) < 2) & (ruido(18, 4, 3, 2) < .62)
    pintar(im, franja, '#c9b48a')
    chorreo = (ruido(5, 90, 12, 2) > .7) & pared & (y > 26) & (y < 120) & (trama() > .3)
    pintar(im, chorreo, '#5a4841')
    for sx, sy, largo in ((60, 30, 26), (422, 60, 34), (300, 152, 18), (30, 160, 22)):   # grietas
        a, b = sx, sy
        for _ in range(largo):
            d.point((a, b), fill=(*rgb('#3d302f'), 255))
            d.point((a + 1, b), fill=(*rgb('#927c66'), 255))
            a, b = a + r.choice((-1, 0, 1)), b + r.choice((1, 1, 0))
    # Techo, tubos y cables
    caja(d, 0, 0, ANCHO - 1, 11, '#2b2430')
    caja(d, 0, 12, ANCHO - 1, 13, '#46393f')
    for ty, c, luz in ((17, '#8a4d38', '#c97a50'), (23, '#4d5a66', '#8395a3')):
        caja(d, 0, ty, ANCHO - 1, ty + 3, c)
        linea(d, 0, ty, ANCHO - 1, ty, luz)
        linea(d, 0, ty + 3, ANCHO - 1, ty + 3, mezcla(c, TINTA, .5))
        for jx in range(26 + ty, ANCHO, 96):
            caja(d, jx, ty - 1, jx + 5, ty + 4, mezcla(c, luz, .4))
            linea(d, jx, ty + 4, jx + 5, ty + 4, mezcla(c, TINTA, .5))
    cable(d, 0, 30, 186, 34, 7, '#241c26')
    cable(d, 294, 34, ANCHO - 1, 29, 8, '#241c26')
    # Suelo
    caja(d, 0, zocalo, ANCHO - 1, ALTO - 1, '#4a414b')
    caja(d, 0, zocalo, ANCHO - 1, zocalo + 1, '#241d29')
    for fx in range(-900, 1400, 58):
        linea(d, 240 + (fx - 240) * .42, zocalo + 2, fx, ALTO, '#3b333e')
    for fy in (221, 232, 249):
        linea(d, 0, fy, ANCHO, fy, '#3b333e')
        linea(d, 0, fy + 1, ANCHO, fy + 1, '#5a505a')
    pintar(im, (y > zocalo + 1) & (ruido(60, 9, 5, 4) > .62) & (trama() > .35), '#3b333e')
    pintar(im, (y > zocalo + 1) & (ruido(80, 7, 6, 4) > .7) & (trama() > .6), '#655a64')
    # Marco de la puerta
    a, b, c, e = PUERTA
    caja(d, a - 12, b - 12, c + 12, e, '#2c2733')
    caja(d, a - 11, b - 11, c + 11, b - 10, '#6d6678')
    caja(d, a - 11, b - 11, a - 10, e, '#6d6678')
    caja(d, c + 10, b - 11, c + 11, e, '#1b1722')
    caja(d, a - 4, b - 4, c + 4, e, '#191520')
    for py in range(b - 2, e - 4, 22):
        for px in (a - 8, c + 7):
            caja(d, px, py, px + 1, py + 1, '#8f889b')
            d.point((px + 1, py + 2), fill=(*rgb('#15111b'), 255))
    for k, px in enumerate(range(a - 12, c + 12, 7)):       # umbral amarillo y negro
        poli(d, [(px, e + 3), (px + 4, e), (px + 7, e), (px + 3, e + 3)], '#e2b13a' if k % 2 else '#231d26')
    # Farol de la puerta (la app pone la luz): jaula
    caja(d, 230, 28, 249, 31, '#3a3442')
    caja(d, 232, 32, 247, 40, '#120f18')
    caja(d, 230, 28, 249, 28, '#837b90')
    # Cartel de salida
    caja(d, 303, 46, 342, 59, '#12302b')
    caja(d, 304, 47, 341, 47, '#2c6a55')
    texto(im, 306, 47, 'SALIDA', '#7dffb0', alfa=NEON)
    # Pared derecha: el nombre del juego, con spray
    pintada(im, 307, 65, 'LEFT 4', '#efe6d2', 5, largos=(3, 9))
    pintada(im, 307, 105, 'DEAD 2', '#cf2f30', 14, largos=(7, 26))
    d = pincel(im)
    # Mesa con municion, botiquin y pastillas
    caja(d, 306, 182, 424, 185, '#a8703f')
    caja(d, 306, 182, 424, 182, '#d79a5c')
    caja(d, 306, 186, 424, 187, '#54311f')
    for px in (311, 414):
        caja(d, px, 188, px + 4, 218, '#7a4a2b')
        caja(d, px, 188, px, 218, '#a8703f')
    caja(d, 316, 201, 413, 203, '#6b4026')
    caja(d, 322, 188, 349, 200, '#4d5b34')                     # cajas verdes debajo
    caja(d, 322, 188, 349, 189, '#76874b')
    caja(d, 353, 191, 384, 200, '#43502e')
    caja(d, 353, 191, 384, 192, '#697a43')
    texto(im, 326, 190, '5.56', '#d8cf9a')
    d = pincel(im)
    for k in range(17):                                       # monton de balas
        for fila in range(3):
            if k + fila < 17 and (k * 7 + fila * 5) % 5:
                bx, by = 328 + k * 2 + fila * 3, 180 - fila * 3
                caja(d, bx, by - 2, bx + 1, by + 1, '#e0a63a' if (k + fila) % 3 else '#b97c26')
                d.point((bx, by - 2), fill=(*rgb('#ffe08a'), 255))
    botiquin(d, 374, 170)
    caja(d, 398, 172, 404, 181, '#e9e4da')                       # pastillas
    caja(d, 398, 170, 404, 172, '#d8303a')
    caja(d, 398, 175, 404, 178, '#e78c2f')
    caja(d, 410, 176, 416, 181, '#c9cbd2')                       # lata
    caja(d, 410, 178, 416, 179, '#3f7ec2')
    # Pared izquierda: corcho con el mapa del camino
    caja(d, 84, 58, 164, 112, '#5a3520')
    caja(d, 86, 60, 162, 110, '#a87445')
    pintar(im, (x > 86) & (x < 162) & (y > 60) & (y < 110) & (ruido(3, 3, 2, 1) > .68), '#8f5f38')
    d = pincel(im)
    caja(d, 92, 65, 136, 104, '#e8dcb8')
    caja(d, 92, 104, 136, 104, '#b9a981')
    for k in range(4):
        linea(d, 93, 72 + k * 9, 135, 69 + k * 10, '#c9bb90')
        linea(d, 100 + k * 10, 66, 97 + k * 11, 103, '#c9bb90')
    poli(d, [(93, 90), (104, 86), (116, 92), (124, 104), (93, 104)], '#9cc2bd')
    ruta = [(97, 99), (106, 92), (104, 82), (117, 79), (121, 70), (131, 70)]
    d.line(ruta, fill=(*rgb('#d63a38'), 255), width=1)
    for px, py in ruta[1:-1]:
        caja(d, px - 1, py - 1, px, py, '#d63a38')
    linea(d, 128, 67, 134, 73, '#d63a38')
    linea(d, 134, 67, 128, 73, '#d63a38')
    caja(d, 141, 64, 158, 78, '#f2e36a')
    for k in range(3):
        linea(d, 143, 68 + k * 3, 156 - k * 3, 68 + k * 3, '#a3953a')
    caja(d, 140, 84, 159, 104, '#efeae0')
    caja(d, 142, 86, 157, 98, '#4d7f94')
    poli(d, [(142, 98), (148, 90), (152, 95), (157, 92), (157, 98)], '#2f5548')
    for px, py, col in ((94, 66, '#3dc4e8'), (149, 63, '#d63a38'), (149, 83, '#5fd06a'), (134, 66, '#e8b23a')):
        caja(d, px, py, px + 1, py + 1, col)
    texto(im, 86, 117, 'NO HAGAS RUIDO', '#2b2027')
    texto(im, 85, 116, 'NO HAGAS RUIDO', '#e8dcc4')
    d = pincel(im)
    for g in range(3):                                          # dias contados
        for k in range(4):
            linea(d, 88 + g * 19 + k * 3, 129, 87 + g * 19 + k * 3, 137, '#e8dcc4')
        linea(d, 85 + g * 19, 136, 100 + g * 19, 130, '#e8dcc4')
    linea(d, 146, 129, 145, 137, '#e8dcc4')
    linea(d, 149, 129, 148, 137, '#e8dcc4')
    # Estante: botiquines, comida, la radio y la lampara
    for px in (72, 172):
        caja(d, px, 146, px + 3, 217, '#545d6c')
        caja(d, px, 146, px, 217, '#8d98aa')
    for ey in (164, 190, 211):
        caja(d, 72, ey, 175, ey + 3, '#6a7484')
        caja(d, 72, ey, 175, ey, '#a4afc0')
        caja(d, 72, ey + 4, 175, ey + 4, '#2a2d38')
    caja(d, 104, 149, 139, 163, '#33303c')                       # radio
    caja(d, 104, 149, 139, 149, '#77718a')
    caja(d, 107, 152, 118, 161, '#1b1822')
    for k in range(3):
        linea(d, 108, 154 + k * 3, 117, 154 + k * 3, '#5d576e')
    caja(d, 121, 157, 136, 161, '#14181c')
    caja(d, 133, 152, 136, 154, '#c9a23a')
    linea(d, 137, 148, 149, 134, '#b9b4c6')
    caja(d, 84, 160, 95, 163, '#3f3a46')                          # lampara de gas
    caja(d, 86, 148, 93, 159, '#ffdf8e', BOMBILLA)
    linea(d, 85, 148, 85, 159, '#2a2631')
    linea(d, 94, 148, 94, 159, '#2a2631')
    caja(d, 85, 145, 94, 147, '#3f3a46')
    d.arc((85, 138, 94, 149), 180, 360, fill=(*rgb('#6d6678'), 255))
    for k, (cx, col) in enumerate(((150, '#c84a3a'), (157, '#4f9a5a'), (164, '#d8a23a'))):
        caja(d, cx, 156, cx + 5, 163, col)
        caja(d, cx, 158, cx + 5, 160, '#efe8da')
        caja(d, cx, 156, cx + 5, 156, '#cfd3dc')
    botiquin(d, 80, 178)
    botiquin(d, 101, 178)
    for k in range(3):                                            # garrafas de agua
        caja(d, 125 + k * 15, 176, 136 + k * 15, 189, '#6fb6d8')
        caja(d, 125 + k * 15, 176, 136 + k * 15, 179, '#a9dcf0')
        caja(d, 129 + k * 15, 173, 132 + k * 15, 175, '#e8f4fa')
        caja(d, 127 + k * 15, 181, 128 + k * 15, 187, '#c9ecf8')
    caja(d, 82, 197, 112, 210, '#8f6238')                          # cajas de carton
    caja(d, 82, 197, 112, 198, '#c08a52')
    caja(d, 96, 197, 98, 204, '#d9b683')
    caja(d, 118, 200, 143, 210, '#7d5530')
    caja(d, 118, 200, 143, 201, '#ad7b48')
    caja(d, 148, 202, 170, 210, '#4d5b34')
    caja(d, 148, 202, 170, 203, '#76874b')
    # Lados: taquillas, saco de dormir; caja de luces, extintor y sacos de arena
    for k in range(2):
        tx = 6 + k * 27
        caja(d, tx, 82, tx + 25, 216, '#3f6a60')
        caja(d, tx, 82, tx + 25, 83, '#79a899')
        caja(d, tx + 25, 82, tx + 25, 216, '#21403c')
        caja(d, tx + 2, 86, tx + 22, 212, '#477469')
        for q in range(4):
            linea(d, tx + 6, 94 + q * 4, tx + 18, 94 + q * 4, '#274a44')
        caja(d, tx + 19, 146, tx + 20, 153, '#d3dcd6')
    texto(im, 13, 118, 'E', '#efe6d2')
    d = pincel(im)
    caja(d, 436, 82, 470, 126, '#5d6473')
    caja(d, 436, 82, 470, 83, '#98a1b3')
    caja(d, 470, 82, 470, 126, '#2f333e')
    caja(d, 440, 88, 466, 122, '#474d5a')
    for k in range(3):
        caja(d, 444 + k * 8, 94, 447 + k * 8, 102, '#1d2028')
        caja(d, 444 + k * 8, 94 + (k % 2) * 4, 447 + k * 8, 97 + (k % 2) * 4, '#d8d3c4')
        caja(d, 445 + k * 8, 108, 446 + k * 8, 109, ('#ff5a4d', '#7dffb0', '#7dffb0')[k], BOMBILLA)
    poli(d, [(453, 113), (449, 118), (452, 118), (450, 121), (457, 116), (453, 116)], '#e2b13a')
    linea(d, 446, 14, 446, 81, '#2c2733', 2)
    linea(d, 460, 14, 460, 81, '#2c2733', 2)
    caja(d, 429, 150, 437, 174, '#c8323a')                          # extintor
    caja(d, 429, 150, 430, 174, '#ee6a62')
    caja(d, 431, 145, 435, 149, '#2b2630')
    linea(d, 436, 147, 441, 160, '#2b2630')
    for f, (sy, n0) in enumerate(((206, 0), (196, 1), (186, 2))):   # sacos
        for sx in range(424 + n0 * 7, ANCHO, 27):
            d.rounded_rectangle((sx, sy, sx + 25, sy + 10), 4, fill=(*rgb('#9b8560'), 255), outline=(*rgb('#5d4d38'), 255))
            linea(d, sx + 4, sy + 1, sx + 20, sy + 1, '#c4ab7e')
    d.rounded_rectangle((2, 226, 74, 243), 6, fill=(*rgb('#2f6b52'), 255), outline=(*rgb('#173a2e'), 255))   # saco de dormir
    linea(d, 8, 227, 68, 227, '#58a07f')
    caja(d, 4, 222, 24, 232, '#d8cfc0')
    caja(d, 4, 222, 24, 223, '#f5efe4')
    for k in range(5):
        linea(d, 30 + k * 9, 229, 30 + k * 9, 241, '#24563f')
    # Cosas por el suelo
    for k in range(26):
        cx, cy = r.choice(((300, 440), (90, 190)))[0] + r.randint(0, 130), r.randint(222, 262)
        caja(d, cx, cy, cx + 2, cy, '#d9a23a' if k % 3 else '#8f6a24')
    for px, py in ((168, 236), (322, 246)):
        poli(d, [(px, py), (px + 14, py - 3), (px + 19, py + 3), (px + 4, py + 6)], '#d9d2c2')
        linea(d, px + 5, py + 1, px + 13, py - 1, '#9a9385')
    # Penumbra: las esquinas se apagan
    lejos = np.clip(np.hypot((x - 240) / 250, (y - 140) / 165) - .62, 0, 1)
    arr = np.array(im)
    nivel = np.floor(lejos * 7 + trama()).clip(0, 5) / 5 * .82
    marcado = (arr[..., 3] >= 252) & (arr[..., 3] <= 254)
    nivel = np.where(marcado, 0, nivel)
    arr[..., :3] = (arr[..., :3] + (np.array(rgb('#120e18')) - arr[..., :3]) * nivel[..., None]).astype(np.uint8)
    arr[b:e + 1, a:c + 1] = 0                                       # el hueco
    return dict(cuarto=Image.fromarray(arr), puerta=puerta_refugio())


def puerta_refugio():
    """La hoja de la puerta, como la de los refugios de Left 4 Dead 2 (dibujo propio): planchas de acero remachadas con la
    pintura roja gastada, franja de peligro, ventana con barrotes, refuerzos torcidos, el letrero EXIT y la tranca.
    Lo vacio de la ventana es transparente."""
    w, h = PUERTA[2] - PUERTA[0] + 1, PUERTA[3] - PUERTA[1] + 1
    im = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    claro, medio, oscuro, canto = '#cdc2ab', '#a2967f', '#8a7e69', '#332b28'   # chapa clara
    acero, acero2, acero3 = '#6c6153', '#5a4f44', '#3f362f'                    # chapa de debajo
    rojo, rojo2, rojo3 = '#b23c2b', '#cb553b', '#8f2f25'
    y, x = np.mgrid[0:h, 0:w]
    mugre, vetas = ruido(20, 30, 17, 4, w, h), ruido(16, 3, 23, 3, w, h)

    def zona(mascara, color):
        arr = np.array(im)
        arr[mascara] = (*rgb(color), 255)
        im.paste(Image.fromarray(arr))

    def remache(px, py):
        d.point((px, py), fill=(*rgb('#efe8d8'), 255))
        d.point((px, py + 1), fill=(*rgb('#5b5246'), 255))

    def plancha(x0, y0, x1, y1, semilla, orilla=3, borde=True):
        """Chapa de acero con la pintura roja a brochazos: por las orillas ya no queda."""
        caja(d, x0, y0, x1, y1, acero)
        dentro = (x >= x0) & (x <= x1) & (y >= y0) & (y <= y1)
        zona(dentro & (mugre > .62), acero2)
        borde_x = np.minimum(x - x0, x1 - x) + (ruido(60, 2, semilla, 2, w, h) - .5) * 14      # brochazos que se acaban
        borde_y = np.minimum(y - y0, y1 - y) + (ruido(9, 3, semilla + 1, 2, w, h) - .5) * 3
        pintura = dentro & (borde_x > orilla) & (borde_y > 1.4) & (vetas < .74)
        zona(pintura, rojo)
        zona(pintura & (ruido(14, 2, semilla + 2, 2, w, h) > .7), rojo3)
        zona(pintura & (ruido(12, 2, semilla + 3, 2, w, h) > .72), rojo2)
        if borde:
            caja(d, x0, y1, x1, y1, acero3)
            caja(d, x0, y0, x1, y0, '#8b7f6d')

    def tira(x0, y0, x1, y1, cada=0, desde=3):
        """Liston de chapa clara: luz arriba y a la izquierda, canto oscuro abajo y a la derecha."""
        caja(d, x0, y0, x1, y1, medio)
        dentro = (x >= x0) & (x <= x1) & (y >= y0) & (y <= y1)
        zona(dentro & (mugre > .6), oscuro)
        caja(d, x0, y0, x1, y0, claro)
        caja(d, x0, y0, x0, y1, claro)
        caja(d, x0, y1, x1, y1, '#6b6153')
        caja(d, x1, y0, x1, y1, '#6b6153')
        if cada and x1 - x0 > y1 - y0:
            for px in range(x0 + desde, x1 - 1, cada):
                remache(px, (y0 + y1) // 2)
        elif cada:
            for py in range(y0 + desde, y1 - 1, cada):
                remache((x0 + x1) // 2, py)

    def torcida(x0, y0, x1, y1, grueso):
        """Refuerzo en diagonal, con un remache en cada punta."""
        largo = math.hypot(x1 - x0, y1 - y0)
        ux, uy = (x1 - x0) / largo, (y1 - y0) / largo
        s = (x - x0) * ux + (y - y0) * uy
        lado = -(x - x0) * uy + (y - y0) * ux
        dentro = (s >= 0) & (s <= largo) & (np.abs(lado) <= grueso / 2)
        zona((s >= -1) & (s <= largo + 1) & (np.abs(lado - .6) <= grueso / 2 + 1), canto)
        zona(dentro, medio)
        zona(dentro & (mugre > .6), oscuro)
        zona(dentro & (lado < -grueso / 2 + 1.2), claro)
        for q in (2, largo - 2):
            remache(round(x0 + ux * q), round(y0 + uy * q))

    d = pincel(im)
    caja(d, 0, 0, w - 1, h - 1, acero3)
    # Franja de peligro, sucia
    caja(d, 9, 9, 83, 19, '#d9a834')
    zona((x >= 9) & (x <= 83) & (y >= 9) & (y <= 19) & ((x + y) % 14 < 7), '#262026')
    zona((x >= 9) & (x <= 83) & (y >= 9) & (y <= 19) & (vetas > .7), '#a8822f')
    caja(d, 9, 9, 83, 9, '#2f2823')
    caja(d, 9, 19, 83, 19, '#2f2823')
    # Planchas: a los lados de la ventana, encima, debajo y las cuatro de abajo
    plancha(10, 25, 19, 88, 3, 2)
    plancha(76, 21, 83, 88, 5, 1)
    plancha(20, 21, 75, 35, 7)
    plancha(20, 79, 75, 90, 9)
    plancha(10, 91, 83, 109, 11)
    plancha(10, 110, 83, 118, 13, 9)
    plancha(10, 119, 83, 130, 15)
    plancha(10, 131, 83, 144, 17)
    plancha(10, 145, 83, 155, 19)
    for py, desde in ((121, 16), (142, 13), (147, 17)):               # remaches de las planchas
        for px in range(desde, 82, 13):
            remache(px, py)
    for x0, y0, x1, y1 in ((10, 24, 19, 88), (20, 20, 75, 90)):      # la moldura clara de alrededor
        d.rectangle((x0, y0, x1, y1), outline=(*rgb('#c9c0ac'), 255))
    for px in range(24, 74, 8):
        remache(px, 23)
        remache(px, 87)
    # Ventana con barrotes; uno se rompio y lo cambiaron por un liston doblado
    caja(d, 21, 34, 74, 80, '#3b332d')
    caja(d, 21, 34, 74, 34, claro)
    caja(d, 21, 80, 74, 80, claro)
    d.rectangle((23, 36, 72, 78), fill=(0, 0, 0, 0))
    for bx in (25, 33, 42, 60, 69):
        caja(d, bx, 35, bx + 3, 79, medio)
        caja(d, bx, 35, bx, 79, claro)
        caja(d, bx + 2, 35, bx + 2, 79, oscuro)
        caja(d, bx + 3, 35, bx + 3, 79, '#4f463c')
        zona((x >= bx) & (x <= bx + 2) & (y >= 35) & (y <= 79) & (ruido(3, 7, bx, 2, w, h) > .74), '#74664f')
    tira(12, 55, 78, 57)
    d.line((12, 58, 78, 58), fill=(*rgb(canto), 255))
    d.rectangle((23, 58, 24, 58), fill=(0, 0, 0, 0))
    for py in range(31, 84):                                          # el liston doblado
        bx = 50 + round(2.4 * math.sin((py - 31) / 17)) + (1 if py > 60 else 0)
        caja(d, bx - 1, py, bx + 4, py, canto)
        caja(d, bx, py, bx + 3, py, medio)
        d.point((bx, py), fill=(*rgb(claro), 255))
        d.point((bx + 3, py), fill=(*rgb(oscuro), 255))
    remache(52, 33)
    remache(52, 81)
    # Marco de la hoja
    tira(0, 0, 9, h - 1, 13, 6)
    tira(83, 0, 92, h - 1, 13, 8)
    caja(d, 0, 0, w - 1, 8, '#6a5f50')
    zona((y <= 8) & (mugre > .6), '#5c5145')
    caja(d, 0, 0, w - 1, 0, '#94876f')
    caja(d, 0, 8, w - 1, 8, '#2f2823')
    tira(1, 1, 29, 6, 8, 4)
    for px in (40, 52):
        remache(px, 4)
    tira(0, 156, w - 1, h - 1, 11, 5)
    # Listones de abajo y grapas del costado
    tira(3, 106, 89, 111, 14, 5)
    tira(3, 128, 91, 133, 14, 5)
    for gy in (43, 53, 69, 114):
        tira(3, gy, 16, gy + 3)
        remache(6, gy + 1)
        remache(13, gy + 1)
    # Refuerzos torcidos
    torcida(9, 40, 30, 33, 4)
    torcida(58, 31, 82, 41, 4)
    torcida(63, 3, 90, 24, 6)
    torcida(68, 159, 88, 149, 5)
    # Letrero EXIT: estarcido, algo torcido
    letrero = Image.new('RGBA', (29, 13), (*rgb('#ddd3bd'), 255))
    q = pincel(letrero)
    caja(q, 1, 1, 27, 11, '#a8301f')
    lx = 3
    for letra in ('11111 11000 11000 11110 11000 11000 11111', '11011 11011 01110 00100 01110 11011 11011', '1111 0110 0110 0110 0110 0110 1111',
                  '111111 001100 001100 001100 001100 001100 001100'):
        filas = letra.split()
        for fy, fila in enumerate(filas):
            for fx, c in enumerate(fila):
                if c == '1':
                    q.point((lx + fx, 3 + fy), fill=(*rgb('#efe7d3'), 255))
        lx += len(filas[0]) + 1
    for col in range(29):
        im.alpha_composite(letrero.crop((col, 0, col + 1, 13)), (32 + col, 92 - (col + 5) // 13))
    # La tranca, con sus dos agarres
    d = pincel(im)
    caja(d, 0, 84, w - 1, 90, canto)
    tira(0, 84, w - 1, 88)
    for bx in (13, 73):
        caja(d, bx - 1, 78, bx + 7, 98, canto)
        tira(bx, 78, bx + 5, 96)
        remache(bx + 2, 80)
        remache(bx + 2, 93)
    return im


# ---------- Lo que cruza los escenarios ----------

def tira(cuadros):
    im = Image.new('RGBA', (sum(c.width for c in cuadros), cuadros[0].height), (0, 0, 0, 0))
    x = 0
    for c in cuadros:
        im.alpha_composite(c, (x, 0))
        x += c.width
    return im


def helicoptero(f):
    im = Image.new('RGBA', (64, 24), (0, 0, 0, 0))
    d = pincel(im)
    d.ellipse((6, 5, 42, 19), fill=(*rgb('#e9edf2'), 255))
    caja(d, 9, 14, 39, 18, '#b3bdcc')
    poli(d, [(36, 8), (60, 7), (61, 10), (38, 15)], '#2f5fa8')
    linea(d, 38, 8, 60, 7, '#7da4dc')
    poli(d, [(56, 0), (60, 0), (62, 9), (57, 9)], '#c4412f')
    caja(d, 7, 13, 40, 14, '#c4412f')
    poli(d, [(7, 12), (13, 6), (21, 5), (21, 12)], '#4f8fb8')
    linea(d, 13, 7, 19, 6, '#bfe6f0')
    for x in (24, 31):
        caja(d, x, 7, x + 4, 11, '#26344c')
    linea(d, 10, 22, 38, 22, '#262c3a')
    linea(d, 16, 19, 15, 22, '#262c3a')
    linea(d, 32, 19, 33, 22, '#262c3a')
    w = (26, 17, 5, 17)[f]
    caja(d, 24, 2, 26, 5, '#262c3a')
    linea(d, 25 - w, 1, 25 + w, 1, '#dfeaf0')
    t = ((3, 0), (2, 2), (0, 3), (2, -2))[f]
    linea(d, 60 - t[0], 4 - t[1], 60 + t[0], 4 + t[1], '#dfeaf0')
    return im


def caza():
    im = Image.new('RGBA', (48, 15), (0, 0, 0, 0))
    d = pincel(im)
    poli(d, [(1, 8), (6, 5), (30, 5), (40, 7), (47, 9), (40, 11), (6, 11)], '#c3cad6')
    poli(d, [(6, 9), (46, 9), (40, 11), (6, 11)], '#838ea3')
    poli(d, [(3, 5), (1, 0), (6, 0), (13, 5)], '#97a2b6')
    poli(d, [(14, 9), (28, 9), (19, 14), (13, 14)], '#6b768c')
    poli(d, [(29, 5), (33, 3), (37, 4), (39, 7), (30, 7)], '#3f6d94')
    caja(d, 0, 7, 1, 9, '#ffb04a')
    return im


def tren():
    im = Image.new('RGBA', (204, 98), (0, 0, 0, 0))
    d = pincel(im)
    caja(d, 0, 92, 203, 97, '#121724')
    for x in (24, 46, 146, 168):
        d.ellipse((x, 88, x + 12, 97), fill=(*rgb('#3a4558'), 255))
    caja(d, 2, 4, 201, 91, '#aebccb')
    caja(d, 2, 4, 201, 7, '#dfe8ee')
    caja(d, 2, 0, 201, 3, '#6d7c90')
    for y in range(66, 88, 4):
        linea(d, 2, y, 201, y, '#8b9bae')
    caja(d, 2, 56, 201, 61, '#c4412f')
    caja(d, 2, 62, 201, 63, '#7a2a2c')
    caja(d, 2, 89, 201, 91, '#5b6a7e')
    for x in (12, 86, 132):
        caja(d, x, 15, x + 34, 50, '#27324a')
        caja(d, x + 2, 17, x + 32, 48, '#ffd98a')
        caja(d, x + 2, 17, x + 32, 20, '#fff3c8')
        linea(d, x + 17, 17, x + 17, 48, '#27324a', 2)
        caja(d, x + 2, 41, x + 32, 48, '#c98a4c')
        linea(d, x + 2, 25, x + 32, 25, '#e0b066')
        for k in range(x + 7, x + 32, 8):
            linea(d, k, 25, k, 29, '#b57a3e')
    for x in (52, 172):
        caja(d, x, 12, x + 27, 88, '#8b9bae')
        for k in (x + 1, x + 15):
            caja(d, k, 14, k + 11, 87, '#c6d2dd')
            caja(d, k + 2, 18, k + 9, 47, '#ffe3a0')
            linea(d, k + 11, 14, k + 11, 87, '#5b6a7e')
        caja(d, x + 11, 8, x + 16, 10, '#ffb03a')
    texto(im, 126, 65, 'FAIRFIELD LINE', '#27324a', 8, 255, True)
    caja(d, 0, 20, 1, 90, '#27324a')
    caja(d, 202, 20, 203, 90, '#27324a')
    return im


def caiman():
    im = Image.new('RGBA', (46, 8), (0, 0, 0, 0))
    d = pincel(im)
    poli(d, [(0, 5), (10, 3), (12, 1), (15, 1), (16, 3), (32, 3), (45, 5), (45, 7), (0, 7)], '#123038')
    for x in range(18, 40, 4):
        poli(d, [(x, 3), (x + 1, 1), (x + 3, 3)], '#1d4a4c')
    linea(d, 1, 5, 10, 3, '#3f7a6c')
    caja(d, 12, 1, 13, 1, '#ffe36a')
    return im


def bote():
    im = Image.new('RGBA', (54, 30), (0, 0, 0, 0))
    d = pincel(im)
    poli(d, [(0, 18), (52, 18), (46, 28), (6, 28)], '#8c3a3c')
    caja(d, 1, 17, 52, 19, '#e4d9c0')
    caja(d, 12, 7, 32, 17, '#c9c3ae')
    caja(d, 10, 5, 34, 7, '#3a4a58')
    for x in (15, 23):
        caja(d, x, 9, x + 5, 13, '#ffd878')
    linea(d, 40, 2, 40, 17, '#3a4a58')
    linea(d, 40, 3, 50, 16, '#5b6a78')
    caja(d, 39, 0, 41, 2, '#ff6a5a')
    return im


def vagon():
    im = Image.new('RGBA', (12, 8), (0, 0, 0, 0))
    d = pincel(im)
    poli(d, [(0, 2), (3, 2), (4, 4), (11, 4), (10, 7), (1, 7)], '#e4344a')
    linea(d, 1, 3, 3, 3, '#ff9aa4')
    caja(d, 2, 7, 3, 7, '#ffd76b')
    caja(d, 8, 7, 9, 7, '#ffd76b')
    return im


def rata(f):
    im = Image.new('RGBA', (15, 6), (0, 0, 0, 0))
    d = pincel(im)
    d.ellipse((1, 1, 9, 5), fill=(*rgb('#1c1a26'), 255))
    linea(d, 9, 4, 14, 3 + f, '#5a4250')
    caja(d, 0, 3, 1, 3, '#d98a94')
    caja(d, 3, 1, 3, 1, '#ff6a5a')
    for x in ((2, 7) if f else (3, 8)):
        caja(d, x, 5, x, 5, '#5a4250')
    return im


def coche_en_marcha():
    im = Image.new('RGBA', (70, 24), (0, 0, 0, 0))
    lienzo = capa()
    coche(lienzo, 0, 23, '#9a3b3c', '#6d2830', '#1c2b31', '#fff2b8', 64)
    im.paste(lienzo.crop((0, 0, 70, 24)), (0, 0))
    a = np.array(im)
    a[..., 3] = np.where(a[..., 3] > 0, 255, 0)
    im = Image.fromarray(a)
    caja(pincel(im), 1, 11, 2, 14, '#ff3a30')
    return im


COSAS = dict(helicoptero=lambda: tira([helicoptero(f) for f in range(4)]), caza=caza, tren=tren, caiman=caiman, bote=bote, vagon=vagon,
             rata=lambda: tira([rata(f) for f in range(2)]), coche=coche_en_marcha)


ESCENARIOS = dict(no_mercy=no_mercy, dark_carnival=dark_carnival, the_parish=the_parish, blood_harvest=blood_harvest, swamp_fever=swamp_fever,
                  hard_rain=hard_rain, el_metro=el_metro, dead_air=dead_air, dead_center=dead_center, last_stand=last_stand, refugio=refugio)


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument('--solo', nargs='*', choices=ESCENARIOS)
    p.add_argument('--hoja', type=pathlib.Path)
    a = p.parse_args()
    vistas = []
    for nombre, dibujar in ESCENARIOS.items():
        if a.solo and nombre not in a.solo:
            continue
        capas = dibujar()
        destino = SALIDA / nombre
        destino.mkdir(parents=True, exist_ok=True)
        junta = capa()
        for k, im in capas.items():
            im.save(destino / f'{k}.png', optimize=True)
            junta.alpha_composite(im, PUERTA[:2] if k == 'puerta' else (0, 0))
        vistas.append(junta.convert('RGB'))
        print(nombre, {k: (destino / f'{k}.png').stat().st_size for k in capas})
    (SALIDA / 'cosas').mkdir(parents=True, exist_ok=True)
    for nombre, dibujar in COSAS.items():
        dibujar().save(SALIDA / 'cosas' / f'{nombre}.png', optimize=True)
    if a.hoja:
        col = min(2, len(vistas))
        hoja = Image.new('RGB', (col * ANCHO * 2, -(-len(vistas) // col) * ALTO * 2))
        for i, v in enumerate(vistas):
            hoja.paste(v.resize((ANCHO * 2, ALTO * 2), 0), (i % col * ANCHO * 2, i // col * ALTO * 2))
        hoja.save(a.hoja)


if __name__ == '__main__':
    main()
