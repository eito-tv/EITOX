"""Los escenarios vivos de Inicio en pixel art (arte original de EITO, dibujado por este archivo).

Cada escenario es un lugar de una campana, dibujado desde cero a 480x270 mirando como es el sitio real. No se usa
ningun archivo del juego. Por capas, para que la aplicacion mueva cosas entre medias (Infrastructure/Scenes):

  src/ModLoader.App/Assets/Escenas/<escenario>/cielo.png    lo de mas atras, sin huecos
                                               nubes.png    las nubes que pasan, si las hay: su derecha sigue en su izquierda
                                               fondo.png    lo que queda delante de aviones, focos y fuegos
                                               frente.png   lo que queda delante de lo que cruza la calle (y el suelo)

Las luces que la aplicacion enciende y apaga van marcadas con el alfa: BOMBILLA, VENTANA y NEON (ver marca()).

El refugio de la entrada (Views/DoorScreen.cs) va aparte: cuarto.png, con el hueco de la puerta vacio, y puerta.png.

Uso:  python scripts/arte/escenarios.py [--solo no_mercy hard_rain] [--hoja hoja.png]

Reglas (DU7 y DU36): lugares y objetos; sin personajes, logos ni arte del juego. Los infectados comunes, solo en silueta: comunes.py.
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


def ruido(ex, ey, semilla, octavas=3, ancho=ANCHO, alto=ALTO, gira=False):
    """Ruido suave de 0 a 1; ex y ey son el tamano de las manchas en pixeles. Con `gira`, la derecha sigue en la izquierda."""
    r = np.random.default_rng(semilla)
    total, peso = np.zeros((alto, ancho)), 0
    for o in range(octavas):
        sx, sy = max(1.0, ex / 2 ** o), max(1.0, ey / 2 ** o)
        n = max(1, round(ancho / sx))
        if gira:
            sx = ancho / n
        g = r.random((int(alto / sy) + 3, int(ancho / sx) + 3))
        if gira:
            g[:, n:] = g[:, :g.shape[1] - n]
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


def nubes(im, y0, y1, cuanto, cuerpo, borde, semilla, ex=90, ey=14, sombra=None, gira=False):
    """Un banco de nubes: el canto de arriba coge la luz. Con `gira` puede dar la vuelta sin que se note (capa que se mueve)."""
    n = ruido(ex, ey, semilla, 4, gira=gira)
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


def bombeo(x0, x1, sube):
    """Para dibujar algo que se arquea: cuanto sube cada columna de x0 a x1."""
    return [(x, round(sube * 4 * (x - x0) / (x1 - x0) * (1 - (x - x0) / (x1 - x0)))) for x in range(x0, x1 + 1)]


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


def tapiada(d, x, y, w, h, tabla, veta, semilla=0):
    """Tablas clavadas en una ventana o una puerta, cada una a su aire."""
    r = random.Random(semilla)
    n = max(2, h // 9)
    for i in range(n):
        yy = y + (i + .25) * h / n
        a, b = r.uniform(-2, 2), r.uniform(-2, 2)
        poli(d, [(x - 3, yy + a), (x + w + 2, yy + b), (x + w + 2, yy + b + 3), (x - 3, yy + a + 3)], tabla)
        linea(d, x - 3, yy + a, x + w + 2, yy + b, veta)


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


def pino(im, x, base, alto, tonos, semilla, luz=-1):
    """Un pino por pisos: ramas que caen, con las puntas rotas y luz en las del lado `luz` (-1 izquierda, 1 derecha)."""
    r = random.Random(semilla)
    d = pincel(im)
    caja(d, x - 1, base - alto // 6, x + (1 if alto > 40 else 0), base, tonos[0])
    pisos = max(4, alto // 8)
    paso = alto * .93 / pisos
    linea(d, x, base - alto - 2, x, base - alto + 3, tonos[0])
    for i in range(pisos):
        y0 = base - alto + i * paso
        cae = paso * 1.5
        tope = 2 + (i + 1) / pisos * alto * .23 * r.uniform(.86, 1.14)
        for j in range(math.ceil(cae)):
            t = (j + 1) / cae
            izq, der = tope * t ** .8 * r.uniform(.84, 1.08), tope * t ** .8 * r.uniform(.84, 1.08)
            y = round(y0 + j)
            if y > base - 2:
                break
            linea(d, round(x - izq), y, round(x + der), y, tonos[0])
            if len(tonos) > 1 and t > .5 and tope > 4:                 # la punta de cada rama coge la luz
                w = izq if luz < 0 else der
                a, b = round(x + luz * w), round(x + luz * w * .62)
                for px in range(min(a, b), max(a, b) + 1):
                    if (px + y * 2) % 3 == 0 or (j == math.ceil(cae) - 1 and px % 2):
                        caja(d, px, y, px, y, tonos[1])


def musgo(d, x, y, largo, color, r):
    """Un mechon de musgo: ancho donde cuelga y en punta abajo, con hebras sueltas."""
    w = r.randint(2, 4)
    for i in range(-w, w + 1):
        baja = largo * (1 - (abs(i) / (w + 1)) ** 1.4) * r.uniform(.72, 1)
        linea(d, x + i, y, x + i, y + baja, color)
    linea(d, x + r.choice((-1, 0, 1)), y, x + r.choice((-1, 0, 1)), y + largo * 1.25, color)


def cipres(im, x, base, alto, ancho, tonos, semilla, con_musgo=None):
    """Cipres de pantano: tronco que se abre abajo, copa plana arriba y musgo colgando de las ramas."""
    r = random.Random(semilla)
    d = pincel(im)
    fuera = lambda i: x + math.sin(i / alto * 3 + semilla) * ancho * .22
    for lado in (-1, 1):                                     # raices que asoman
        if ancho > 5:
            poli(d, [(x + lado * ancho * .6, base - alto * .07), (x + lado * ancho * 2.1, base), (x + lado * ancho * .6, base)], tonos[0])
            caja(d, x + lado * ancho * 2.7, base - ancho * .8, x + lado * ancho * 2.7 + 2, base, tonos[0])
    for i in range(alto):
        t = i / alto
        w = ancho * (.5 + .16 * (1 - t) + 1.15 * max(0, 1 - t * 5.5) ** 2)
        xi = fuera(i)
        linea(d, xi - w, base - i, xi + w, base - i, tonos[0])
        if len(tonos) > 1:
            linea(d, xi - w, base - i, xi - w + max(1, w * .3), base - i, tonos[1])
        if w > 3:                                            # vetas de la corteza
            for k in range(-1, 3):
                if (i + k * 7) % 11 < 7:
                    caja(d, xi + w * .3 * k, base - i, xi + w * .3 * k, base - i, mezcla(tonos[0], TINTA, .45))
    ramas = 4 + alto // 24
    for i in range(ramas):
        sube = .52 + .45 * (i + r.uniform(.1, .9)) / ramas
        yy = base - alto * sube
        lado = (-1, 1)[i % 2]
        lar = r.uniform(.14, .27) * alto * (1.15 - .35 * abs(sube - .75) * 4)
        x0 = fuera(alto * sube)
        prev = (x0, yy)
        puntos = []
        for k in range(1, 9):                                # la rama sube y luego cae por su peso
            u = k / 8
            p = (x0 + lado * lar * u, yy - lar * (.42 * u - .3 * u * u))
            linea(d, *prev, *p, tonos[0], max(1, round(ancho / 3.4 * (1 - u * .8))))
            puntos.append(p)
            prev = p
        if con_musgo:
            copa(im, prev[0], prev[1] - 1, max(5, lar * .34), max(3, lar * .13), [tonos[0], con_musgo] if len(tonos) > 1 else [con_musgo], semilla * 9 + i, (-.4, -.8), .3)
            for p in puntos[1:]:
                if r.random() < .82:
                    musgo(d, round(p[0]) + r.randint(-1, 1), round(p[1]), r.uniform(.05, .13) * alto + 3, con_musgo if r.random() < .7 else tonos[0], r)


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
    nubes(c, -40, 100, .6, '#0e1a3a', '#1c3a5c', 3, 130, 20, '#0b1330')
    astro(c, 178, 50, 20, '#e9f3dc', '#b5d3c4', '#8fd0c8', [(-6, -4, 3), (5, 6, 4), (7, -7, 2)])
    silueta(c, lomas(172, 34, 74, 5), '#29566c')
    ciudad(c, SUELO, 62, '#1c3a55', ['#f0cf7a', '#9fd8d0'], 4, (11, 24), .08)

    n = capa()                                              # lo que se lleva el viento
    nubes(n, -30, 80, .5, '#142a4c', '#2f5f7c', 11, 120, 13, '#0f2040', True)
    nubes(n, 34, 128, .47, '#1a3a5a', '#5a9aa2', 26, 120, 11, '#142f4d', True)
    nubes(n, 112, 172, .42, '#3a7486', '#a8d6bf', 19, 120, 7, None, True)

    f = capa()
    ciudad(f, SUELO, 74, '#152744', ['#ffcf6b', '#ffe6a6', '#8fd8e0'], 8, (18, 34), .13)
    d = pincel(f)
    # La luz llega al hospital por un poste de la calle; los cables pasan por detras del deposito
    caja(d, 24, 50, 26, SUELO, '#0f1730')
    for y in (55, 63):
        caja(d, 17, y, 33, y + 1, '#0f1730')
        for x in (18, 25, 32):
            caja(d, x, y - 2, x, y - 1, '#5a6098')
    for y0, y1 in ((53, 106), (61, 110)):
        cable(d, 32, y0, 188, y1, 9, '#0c1024')
    hospital(f)
    escalera_de_incendios(f)
    # Deposito de agua sobre un edificio bajo
    ladrillos(f, 60, 128, 150, SUELO, '#3b2a48', '#2c1f39', '#4e3a5a', 6)
    d = pincel(f)
    caja(d, 146, 128, 150, SUELO, '#2a1d38')
    caja(d, 56, 124, 154, 128, '#5a4668')
    caja(d, 56, 124, 154, 124, '#8a7298')
    caja(d, 56, 129, 154, 129, '#231a33')
    ventanas(d, 68, 140, 146, 192, 9, 12, 20, 24, '#17142b', ['#ffcf6b'], .3, 14, '#8c86a0', '#231a33')
    tapiada(d, 128, 140, 9, 12, '#6a5058', '#8d6e6c', 3)
    caja(d, 69, 176, 78, SUELO, '#17142b')
    for x in (84, 94, 114, 124):
        linea(d, x, 96, x + (2 if x < 100 else -2), 124, '#1b1730', 2)
    linea(d, 85, 122, 123, 98, '#1b1730')
    linea(d, 85, 98, 123, 122, '#1b1730')
    caja(d, 104, 96, 105, 124, '#2c2036')                    # la bajante
    for x in range(80, 129):                                 # el tonel: curvo, con la luz a la izquierda
        u = (x - 80) / 48
        tono = mezcla('#94706a', '#3c2938', min(1, abs(u - .22) * 1.35))
        linea(d, x, 62, x, 95 + round(2 * math.sin(u * math.pi)), tono if (x - 80) % 5 else mezcla(tono, '#231a33', .45))
    for y in (67, 79, 91):
        linea(d, 80, y, 128, y, '#2c2036')
        linea(d, 83, y - 1, 96, y - 1, '#b08a7c')
    poli(d, [(75, 62), (104, 43), (133, 62)], '#33253a')
    poli(d, [(75, 62), (104, 43), (99, 62)], '#5c485a')
    linea(d, 75, 62, 104, 43, '#8a7298')
    caja(d, 103, 40, 105, 43, '#33253a')
    for y in range(64, 124, 4):                              # escalerilla
        linea(d, 124, y, 128, y, '#1b1730')
    for x in (124, 128):
        linea(d, x, 62, x, 124, '#1b1730')
    caja(d, 151, 131, 162, 177, '#171228')                   # el rotulo del hotel, en vertical
    caja(d, 151, 131, 162, 131, '#5a4668')
    for i, letra in enumerate('HOTEL'):
        texto(f, 157, 130 + i * 9, letra, '#ff7a6a', 8, NEON, True)
    linea(pincel(f), 150, 134, 152, 134, '#5a4668')

    g = capa()
    # La azotea: murete, salidas de aire, claraboya y charcos
    suelo(g, '#2b2d4b', '#383b5f', '#20213a', '#6d7aa6', 21)
    d = pincel(g)
    for x in range(-20, ANCHO, 44):
        linea(d, x + 14, SUELO + 1, x - 8, ALTO, '#232440')
    linea(d, 0, SUELO + 22, ANCHO, SUELO + 22, '#232440')
    linea(d, 0, SUELO + 50, ANCHO, SUELO + 50, '#232440')
    caja(d, 0, 183, ANCHO, SUELO - 1, '#3a3e66')
    caja(d, 0, 180, ANCHO, 183, '#646fa0')
    linea(d, 0, 180, ANCHO, 180, '#8b98c4')
    caja(d, 0, 184, ANCHO, 185, '#272a48')
    r = random.Random(12)
    for x in range(8, ANCHO, 32):
        linea(d, x, 186, x, SUELO - 1, '#2f3256')
        if r.random() < .5:                                  # chorreones de humedad
            caja(d, x + r.randint(4, 24), 186, x + 25, 187 + r.randint(0, 5), '#33365a')
    for cx, cy, rx, ry in ((120, 236, 46, 5), (356, 224, 38, 4), (250, 258, 60, 5)):
        xx, yy = malla()
        m = ((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2 + (ruido(14, 4, cx) - .5) * .9 < 1
        pintar(g, m, '#33587a')
        pintar(g, m & (yy < cy) & (trama() > .45), '#4a7d94')
        pintar(g, m & ~np.roll(m, 1, 0), '#7fb8bd')
    d = pincel(g)
    for x, w, h in ((14, 34, 30), (166, 24, 20), (430, 38, 34)):
        caja(d, x, SUELO - h, x + w, SUELO + 3, '#50567e')
        caja(d, x, SUELO - h, x + w, SUELO - h + 2, '#8b95bd')
        caja(d, x + w - 5, SUELO - h + 3, x + w, SUELO + 3, '#3a3f64')
        caja(d, x, SUELO + 3, x + w, SUELO + 4, '#1c1e36')
        if w < 30:
            for y in range(SUELO - h + 7, SUELO - 3, 4):
                linea(d, x + 4, y, x + w - 9, y, '#2a2d4c')
        else:                                                # el hueco del ventilador, que gira la aplicacion
            cx, cy = x + (w - 5) // 2, SUELO - h // 2 + 2
            d.ellipse((cx - 11, cy - 11, cx + 11, cy + 11), fill=(*rgb('#7a83ad'), 255))
            d.ellipse((cx - 10, cy - 10, cx + 10, cy + 10), fill=(*rgb('#1b1d36'), 255))
    for x in (62, 392):
        caja(d, x, 160, x + 5, SUELO + 1, '#5b6188')
        caja(d, x + 4, 160, x + 5, SUELO + 1, '#3f4469')
        poli(d, [(x - 4, 160), (x + 9, 160), (x + 5, 153), (x, 153)], '#7a83ad')
        caja(d, x - 2, SUELO - 2, x + 7, SUELO + 1, '#3f4469')
    # Tuberia a lo largo del murete, sacos y cajas de suministros
    caja(d, 68, 189, 165, 191, '#4b5179')
    linea(d, 68, 189, 165, 189, '#8b95bd')
    for x in (84, 116, 148):
        caja(d, x, 188, x + 2, SUELO, '#3a3f64')
    for fila, (y, x0, cuantos) in enumerate(((SUELO - 5, 292, 6), (SUELO - 10, 297, 5), (SUELO - 15, 302, 4))):
        for i in range(cuantos):
            x = x0 + i * 10
            d.rounded_rectangle((x, y, x + 10, y + 6), 2, fill=(*rgb(('#6d6a78', '#7c7886', '#615e70')[(i + fila) % 3]), 255))
            linea(d, x + 2, y, x + 7, y, '#a9a6b0')
            linea(d, x + 1, y + 6, x + 9, y + 6, '#3a384c')
    caja(d, 372, SUELO - 9, 388, SUELO + 2, '#5a6a4e')
    caja(d, 372, SUELO - 9, 388, SUELO - 8, '#93a47a')
    caja(d, 378, SUELO - 6, 382, SUELO - 2, '#d8dfe0')
    caja(d, 379, SUELO - 5, 381, SUELO - 3, '#c43a4a')
    halo(g, 356, 200, 60, '#5b9c9a', .35, .4)
    return dict(cielo=c, nubes=n, fondo=f, frente=g)


def hospital(f):
    """Bloque alto con su cruz, el nombre en la azotea, el helipuerto y un piso ardiendo."""
    d = pincel(f)
    x0, x1, y0 = 214, 320, 66
    caja(d, x0, y0, x1, SUELO, '#33365e')
    caja(d, x0, y0, x0 + 7, SUELO, '#4a5080')
    linea(d, x0, y0, x0, SUELO, '#6d76a8')
    caja(d, x1 - 14, y0, x1, SUELO, '#262848')
    caja(d, x0 - 26, 112, x0 - 1, SUELO, '#2b2e54')
    caja(d, x0 - 28, 109, x0 - 1, 112, '#4a5080')
    linea(d, x0 - 28, 109, x0 - 1, 109, '#7680b0')
    caja(d, x1 + 1, 124, x1 + 34, SUELO, '#22243f')
    caja(d, x1 + 1, 121, x1 + 36, 124, '#3a3e68')
    linea(d, x1 + 1, 121, x1 + 36, 121, '#5a6098')
    ventanas(d, x0 + 12, 96, x1 - 16, 192, 6, 7, 10, 13, '#1b1d3a', ['#ffd37a', '#fff0b8', '#9fe6ea'], .46, 2, '#50568a')
    ventanas(d, x0 - 22, 122, x0 - 2, 192, 5, 6, 9, 13, '#1b1d3a', ['#ffd37a', '#9fe6ea'], .4, 5, '#3f4470')
    ventanas(d, x1 + 5, 134, x1 + 33, 192, 5, 6, 9, 13, '#171831', ['#ffd37a'], .3, 6, '#33375c')
    r = random.Random(4)
    for y in range(94, SUELO, 13):                           # una faja por piso y sus juntas
        linea(d, x0 + 8, y, x1 - 15, y, '#2b2e54')
    for x in (x0 + 10, x0 + 49, x0 + 89):
        linea(d, x, 94, x, SUELO, '#3e4270')
    for _ in range(9):                                       # cristales rotos
        x, y = x0 + 12 + 10 * r.randint(0, 7), 96 + 13 * r.randint(0, 6)
        caja(d, x, y, x + 5, y + 6, '#12142c')
        linea(d, x, y + 6, x + 2, y + 3, '#6d76a8')
        linea(d, x + 5, y, x + 4, y + 2, '#6d76a8')
    for x, y in ((286, 148), (296, 148), (296, 135)):        # el piso que arde
        caja(d, x, y, x + 5, y + 6, '#ff9a48', BOMBILLA)
        poli(d, [(x - 1, y), (x + 6, y), (x + 4, y - 6), (x + 1, y - 6)], '#15162c')
    caja(d, x0 - 3, y0 - 3, x1 + 3, y0, '#5a6098')
    linea(d, x0 - 3, y0 - 3, x1 + 3, y0 - 3, '#8b98c4')
    caja(d, x0 + 10, y0 + 5, x0 + 31, y0 + 26, '#e8edf5', NEON)
    caja(d, x0 + 18, y0 + 8, x0 + 23, y0 + 23, '#e4344a', NEON)
    caja(d, x0 + 13, y0 + 13, x0 + 28, y0 + 18, '#e4344a', NEON)
    texto(f, x0 + 36, y0 + 5, 'MERCY', '#f4f7fd', 16, NEON)
    d = pincel(f)
    poli(d, [(x0 + 56, y0 - 13), (x1 - 2, y0 - 13), (x1 - 7, y0 - 9), (x0 + 61, y0 - 9)], '#4a5080')
    linea(d, x0 + 56, y0 - 13, x1 - 2, y0 - 13, '#8b98c4')
    for hx in range(x0 + 64, x1 - 6, 12):
        linea(d, hx, y0 - 9, hx, y0 - 3, '#454a78')
        linea(d, hx, y0 - 9, hx + 12, y0 - 3, '#33365e')
    for hx in range(x0 + 60, x1 - 4, 9):
        caja(d, hx, y0 - 14, hx, y0 - 14, '#7dff9a', BOMBILLA)
    caja(d, x0 + 24, y0 - 10, x0 + 38, y0 - 3, '#3e4270')    # maquinaria y mastil
    caja(d, x0 + 24, y0 - 10, x0 + 38, y0 - 10, '#6d76a8')
    caja(d, x0 + 42, y0 - 7, x0 + 50, y0 - 3, '#33365e')
    linea(d, x0 + 12, y0 - 40, x0 + 12, y0 - 3, '#454a78')
    for y, w in ((28, 5), (34, 3), (18, 6)):
        linea(d, x0 + 12 - w, y0 - y, x0 + 12 + w, y0 - y, '#454a78')
    linea(d, x0 + 7, y0 - 3, x0 + 12, y0 - 18, '#33365e')
    linea(d, x0 + 17, y0 - 3, x0 + 12, y0 - 18, '#33365e')
    caja(d, x0 + 12, y0 - 42, x0 + 12, y0 - 41, '#ff4d5e', BOMBILLA)


def escalera_de_incendios(f):
    """El edificio de ladrillo de la derecha: cornisa, ventanas y los descansillos de hierro con sus tramos en zigzag."""
    hierro = '#1a1428'
    ladrillos(f, 392, 34, 479, SUELO, '#4b2b3c', '#3a2032', '#643a47', 4)
    d = pincel(f)
    for y in range(38, SUELO, 8):                            # esquina de piedra
        caja(d, 392, y, 397 + (y // 8 % 2) * 2, y + 4, '#6d4650')
    caja(d, 386, 27, 479, 35, '#7a4a52')
    linea(d, 386, 27, 479, 27, '#b0787a')
    for x in range(390, 480, 8):
        caja(d, x, 31, x + 3, 35, '#5a3442')
    caja(d, 388, 36, 479, 37, '#2a1728')
    ventanas(d, 402, 48, 479, 192, 11, 16, 24, 30, '#1a1730', ['#ffcf6b', '#ffe6a6'], .5, 9, '#c9c2c4', '#2a1728')
    for y in range(48, 170, 30):
        for x in range(402, 469, 24):
            caja(d, x - 2, y - 4, x + 12, y - 3, '#8a6468')
    tapiada(d, 450, 108, 11, 16, '#7a5a50', '#a88468', 5)
    tapiada(d, 402, 48, 11, 16, '#7a5a50', '#a88468', 8)
    for i, y in enumerate((72, 102, 132, 162)):
        caja(d, 398, y, 446, y + 1, hierro)
        for x in range(398, 447, 4):
            linea(d, x, y - 9, x, y, hierro)
        linea(d, 398, y - 9, 446, y - 9, '#3a2c48')
        for x in (400, 444):                                 # mensulas
            linea(d, x, y + 2, 396 if x == 400 else 448, y + 6, hierro)
        if y < 162:                                          # tramo hasta el descansillo de abajo
            a, b = (406, 438) if i % 2 == 0 else (438, 406)
            linea(d, a, y + 1, b, y + 29, hierro, 2)
            linea(d, a, y - 7, b, y + 21, '#3a2c48')
            for k in range(1, 7):
                xx, yy = a + (b - a) * k / 7, y + 28 * k / 7
                linea(d, xx - 1, yy + 1, xx + 2, yy + 1, '#4a3a5a')
    caja(d, 388, 60, 392, 62, '#6d4650')


def dark_carnival():
    """La entrada de la feria: el arco de bombillas, la montana rusa de madera, las carpas y la noria (la gira la aplicacion)."""
    c = cielo([(0, '#160f36'), (40, '#2b1a55'), (80, '#5a2670'), (115, '#a2376f'), (145, '#e25f62'), (170, '#ff9c57'), (192, '#ffd27a')])
    nubes(c, 90, 170, .46, '#c04c6c', '#ffb469', 15, 110, 6)
    astro(c, 392, 118, 30, '#ffe08a', '#ffb95e', '#ff9c57')
    silueta(c, lomas(180, 26, 40, 9), '#6d2a62')

    n = capa()
    nubes(n, 6, 96, .48, '#36205e', '#8b3b86', 7, 120, 8, '#2a1a50', True)
    nubes(n, 84, 160, .42, '#b7446e', '#ffcf7a', 31, 96, 5, None, True)

    f = capa()
    d = pincel(f)
    via = montana()
    for tono, dx, dy in (('#6b2a5c', 5, -3), ('#3d174a', 0, 0)):   # la estructura de madera: el lado de atras y el de delante
        for x in range(-dx, ANCHO, 12):
            def alto_en(xx):
                return via[max(0, min(ANCHO - 1, xx))][1] + dy + 3
            linea(d, x + dx, alto_en(x), x + dx, SUELO, tono)
            for j, yy in enumerate(range(SUELO, 60, -20)):
                a, b = alto_en(x), alto_en(x + 12)
                if yy - 20 > max(a, b):
                    linea(d, x + dx, yy - 20, x + 12 + dx, yy - 20, tono)
                    if (x // 12 + j) % 2:
                        linea(d, x + dx, yy, x + 12 + dx, yy - 20, tono)
                    else:
                        linea(d, x + dx, yy - 20, x + 12 + dx, yy, tono)
    for (xa, ya), (xb, yb) in zip(via, via[1:]):
        linea(d, xa, ya + 1, xb, yb + 1, '#2a1036', 2)
        linea(d, xa, ya, xb, yb, '#8a3a5c')
        linea(d, xa, ya - 2, xb, yb - 2, '#ff8a6a')
    for x, y in via[::14]:
        linea(d, x, y - 5, x, y, '#2a1036')
        caja(d, x, y - 6, x, y - 6, '#ffe9a8', BOMBILLA)
    # Arboles lejanos, casetas y carpas
    for i, x in enumerate(range(-10, ANCHO, 34)):
        copa(f, x, 182 + i % 3 * 3, 26, 17, ['#331542', '#4d2154', '#7a3262'], 40 + i)
    for x, w, alto, a, b in ((330, 64, 50, '#ffcf6b', '#d23a56'), (8, 86, 66, '#ffcf6b', '#d23a56'), (410, 92, 74, '#ffe6b0', '#3d62c9')):
        carpa(f, x, SUELO, w, alto, a, b)
    puesto(f, 140, 48, '#e8743a', '#ffe6b0', 'GAMES')
    puesto(f, 284, 46, '#c93a58', '#ffe6b0', 'TICKETS')
    d = pincel(f)
    caja(d, 214, 130, 223, SUELO, '#3b1744')                    # el martillo de fuerza
    caja(d, 216, 132, 221, SUELO - 8, '#d9b46a')
    for k, y in enumerate(range(136, SUELO - 8, 8)):
        caja(d, 216, y, 221, y + 3, ('#d23a56', '#3d62c9')[k % 2])
        caja(d, 213, y, 213, y, '#ffe9a8', BOMBILLA)
        caja(d, 224, y, 224, y, '#ffe9a8', BOMBILLA)
    d.ellipse((211, 118, 226, 131), fill=(*rgb('#3b1744'), 255))
    d.ellipse((213, 120, 224, 130), fill=(*rgb('#ffcf6b'), 255))
    d.ellipse((216, 122, 221, 127), fill=(*rgb('#e4344a'), 255))
    caja(d, 208, SUELO - 6, 229, SUELO, '#5d2454')
    caja(d, 208, SUELO - 6, 229, SUELO - 6, '#a8507c')
    halo(f, 242, 192, 110, '#ff9c57', .3, .3)

    g = capa()
    # El arco con las letras de bombillas, como la entrada real
    d = pincel(g)
    for x in (122, 352):
        caja(d, x, 74, x + 9, SUELO, '#3b1744')
        caja(d, x, 74, x + 2, SUELO, '#7a3164')
        for y in range(116, SUELO - 14, 12):
            linea(d, x + 3, y, x + 9, y + 11, '#5d2454')
            linea(d, x + 9, y, x + 3, y + 11, '#5d2454')
            linea(d, x + 3, y, x + 9, y, '#7a3164')
        caja(d, x - 3, SUELO - 8, x + 12, SUELO, '#2a1036')
        caja(d, x - 3, SUELO - 8, x + 12, SUELO - 8, '#7a3164')
        poli(d, [(x - 4, 74), (x + 13, 74), (x + 5, 58), (x + 4, 58)], '#b8283f')
        poli(d, [(x - 4, 74), (x + 3, 74), (x + 4, 58)], '#f05a68')
        caja(d, x + 4, 52, x + 5, 58, '#2a1036')
        caja(d, x + 3, 50, x + 6, 53, '#ffe08a', BOMBILLA)
    caja(d, 116, 76, 367, 116, '#1c0a28')
    caja(d, 116, 77, 367, 80, '#e0a24c')
    caja(d, 116, 81, 367, 111, '#2a1036')
    caja(d, 116, 112, 367, 115, '#e0a24c')
    caja(d, 116, 81, 367, 82, '#1c0a28')
    for x in range(118, 367, 6):
        caja(d, x, 78, x + 1, 79, '#fff3c0', BOMBILLA)
        caja(d, x, 113, x + 1, 114, '#fff3c0', BOMBILLA)
    letras(g, 242, 88, 'WHISPERING OAKS')
    d = pincel(g)
    for a, b, cae in (((0, 70), (122, 62), 12), ((361, 62), (480, 54), 12), ((51, 128), (121, 96), 12), ((456, 120), (362, 96), 12)):
        cable(d, *min(a, b), *max(a, b), cae, '#2a1036', 9, ('#ffd76b', '#ff6b7a', '#7de8ff', '#9dff9a'))
    suelo(g, '#4d2750', '#61335c', '#381b42', '#ff9c6b', 12)
    d = pincel(g)
    for x in range(0, ANCHO, 6):                                # la verja, con las puertas abiertas
        if 132 < x < 346:
            continue
        linea(d, x, 176 if x % 12 else 173, x, SUELO, '#231032')
    for a, b in ((0, 128), (356, 480)):
        linea(d, a, 179, b, 179, '#231032', 2)
        linea(d, a, 178, b, 178, '#7a3164')
        linea(d, a, 190, b, 190, '#231032')
    for lado, x in ((1, 132), (-1, 351)):
        poli(d, [(x, 172), (x + lado * 15, 178), (x + lado * 15, SUELO + 5), (x, SUELO)], '#231032')
        for k in range(2, 14, 3):
            linea(d, x + lado * k, 174 + k * .4, x + lado * k, SUELO - 1 + k * .3, '#7a3164')
    for x, col in ((104, '#3d62c9'), (376, '#d23a56')):         # papeleras, una volcada
        if x == 104:
            caja(d, x, 184, x + 10, SUELO + 2, col)
            caja(d, x, 184, x + 2, SUELO + 2, mezcla(col, '#ffffff', .3))
            caja(d, x - 1, 182, x + 11, 184, '#2a1036')
        else:
            caja(d, x, SUELO - 6, x + 17, SUELO + 3, col)
            caja(d, x, SUELO - 6, x + 17, SUELO - 5, mezcla(col, '#ffffff', .3))
            d.ellipse((x - 3, SUELO - 6, x + 2, SUELO + 3), fill=(*rgb('#2a1036'), 255))
    r = random.Random(5)
    for _ in range(46):                       # confeti, boletos y vasos por el suelo
        x, y = r.randint(0, ANCHO), r.randint(SUELO + 5, ALTO - 4)
        caja(d, x, y, x + r.randint(1, 2), y + r.randint(0, 1), r.choice(('#ffcf6b', '#e4607a', '#7bb8d8', '#d9a3c8')))
    for x, y in ((340, 201), (358, 204), (368, 200), (190, 203)):
        poli(d, [(x, y), (x + 5, y + 1), (x + 4, y + 5), (x + 1, y + 4)], '#fff0dc')
        linea(d, x + 1, y + 1, x + 2, y + 4, '#d23a56')
    halo(g, 242, 200, 150, '#ff9c57', .38, .3)
    return dict(cielo=c, nubes=n, fondo=f, frente=g)


def puesto(im, x, w, a, b, nombre):
    """Una caseta de feria: toldo a rayas, letrero, mostrador y lo que se reparte."""
    d = pincel(im)
    caja(d, x + 2, 162, x + w - 2, SUELO, '#5a1f48')
    caja(d, x + 5, 168, x + w - 5, 184, '#ffe39a', VENTANA)
    r = random.Random(x)
    for k in range(x + 7, x + w - 9, 6):                        # premios colgados
        alto = r.randint(2, 4)
        d.ellipse((k, 169, k + 4, 169 + alto + 2), fill=(*rgb(r.choice(('#d23a56', '#3d62c9', '#4aa06a', '#b06ad0'))), 255))
    linea(d, x + w // 2, 168, x + w // 2, 184, '#5a1f48')
    caja(d, x, 184, x + w, 187, '#e0a24c')
    caja(d, x, 184, x + w, 184, '#ffdc9a')
    for k in range(x + 2, x + w - 2, 8):
        caja(d, k, 188, k + 3, SUELO, mezcla(a, '#3a1346', .35))
    n = max(4, w // 8)
    for i in range(n):
        x0, x1 = x - 3 + (w + 6) * i / n, x - 3 + (w + 6) * (i + 1) / n - 1
        col = a if i % 2 else b
        poli(d, [(x + 3 + (w - 6) * i / n, 152), (x + 3 + (w - 6) * (i + 1) / n - 1, 152), (x1, 161), (x0, 161)], col)
        d.ellipse((x0, 158, x1, 165), fill=(*rgb(mezcla(col, '#3a1346', .12)), 255))
    caja(d, x + 1, 142, x + w - 1, 153, '#2a1036')
    caja(d, x + 1, 142, x + w - 1, 142, '#ffcf6b')
    caja(d, x + 1, 153, x + w - 1, 153, '#ffcf6b')
    texto(im, x + w // 2 + 1, 143, nombre, '#fff3cf', 8, 255, True)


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
        col = a if i % 2 else b
        x0, x1 = x - 5 + (w + 10) * i / n, x - 5 + (w + 10) * (i + 1) / n
        poli(d, [punta, (x0, techo), (x1, techo)], mezcla(col, '#3a1346', max(0, (i - 3) * .07)))
        if i < 3:
            linea(d, *punta, x0, techo, mezcla(col, '#ffffff', .3))
    for i in range(n):
        x0, x1 = x + w * i / n, x + w * (i + 1) / n - 1
        tono = mezcla(a if i % 2 else b, '#3a1346', .48 + .05 * abs(i - 2))
        caja(d, x0, techo, x1, base, tono)
        linea(d, x0, techo, x0, base, mezcla(tono, '#1f0d2c', .3))
        cx = x - 5 + (w + 10) * (i + .5) / n
        d.ellipse((cx - 6, techo - 4, cx + 6, techo + 6), fill=(*rgb(mezcla(a if i % 2 else b, '#3a1346', max(.06, (i - 3) * .07))), 255))
    linea(d, x - 5, techo - 1, x + w + 4, techo - 1, '#ffe9c0')
    m = x + w // 2                                              # la entrada, con las cortinas recogidas
    poli(d, [(m - 10, base), (m - 5, techo + 12), (m, techo + 7), (m + 5, techo + 12), (m + 10, base)], '#1f0d2c')
    poli(d, [(m - 4, base), (m - 2, techo + 18), (m + 2, techo + 18), (m + 4, base)], '#8a3a3c')
    for lado in (-1, 1):
        poli(d, [(m + lado * 11, base), (m + lado * 6, techo + 11), (m + lado * 4, techo + 10), (m + lado * 7, base - 10)], '#ffcf6b')
    for lado in (-1, 1):                                        # vientos
        linea(d, m + lado * (w // 2 + 4), techo + 2, m + lado * (w // 2 + 12), base, '#2a1036')
    linea(d, punta[0], punta[1] - 11, *punta, '#2a1036')
    poli(d, [(punta[0] + 1, punta[1] - 11), (punta[0] + 11, punta[1] - 8), (punta[0] + 1, punta[1] - 5)], '#ffcf6b')


def the_parish():
    """El rio y el puente al atardecer, con los balcones del barrio frances a los lados."""
    c = cielo([(0, '#30376e'), (38, '#56568f'), (76, '#a4658d'), (108, '#ec8a68'), (134, '#ffb765'), (158, '#ffe19a')])
    nubes(c, 90, 150, .45, '#e08a6c', '#ffe0a0', 5, 120, 5)
    astro(c, 262, 122, 25, '#fff6c8', '#ffd98a', '#ffc46b')
    ciudad(c, 160, 46, '#c07a72', ['#ffe9b0'], 12, (10, 20), .05)
    ciudad(c, 160, 28, '#96596b', ['#ffe9b0'], 3, (14, 30), .07)
    d = pincel(c)
    for x, alto in ((148, 34), (344, 40)):                   # gruas del puerto
        linea(d, x, 160 - alto, x, 160, '#8a5268', 2)
        linea(d, x - 12, 160 - alto, x + 26, 160 - alto - 5, '#8a5268')
        linea(d, x, 160 - alto - 8, x + 26, 160 - alto - 5, '#8a5268')
        linea(d, x + 22, 160 - alto - 5, x + 22, 160 - alto + 9, '#8a5268')
    caja(d, 0, 160, ANCHO, SUELO, '#c9786a')      # el rio: la aplicacion lo refleja y lo mueve

    n = capa()
    nubes(n, 2, 74, .46, '#6e5a93', '#e89a9a', 23, 120, 8, '#5d4d86', True)
    nubes(n, 60, 128, .42, '#c0707c', '#ffc890', 40, 120, 6, None, True)

    f = capa()
    puente(f)

    g = capa()
    for espejo, x0 in ((False, 0), (True, 352)):
        g.alpha_composite(casa_francesa(espejo), (x0, 0))
    d = pincel(g)
    # El muelle: baranda, bolardos y la farola
    adoquines(g, '#6a4350', '#8a5a5c', '#523245', '#ffc27a', 8)
    d = pincel(g)
    for x in range(132, 350, 24):
        if x == 276:                                         # un tramo de la baranda se ha caido
            continue
        caja(d, x, 176, x + 2, SUELO, '#2e1c38')
        caja(d, x, 174, x + 2, 175, '#e0935f')
    for a, b in ((130, 254), (302, 350)):
        linea(d, a, 178, b, 178, '#2e1c38', 2)
        linea(d, a, 187, b, 187, '#2e1c38')
        linea(d, a, 177, b, 177, '#d98a5e')
    linea(d, 254, 178, 274, 192, '#2e1c38', 2)
    linea(d, 254, 187, 266, 195, '#2e1c38')
    linea(d, 302, 178, 290, 184, '#2e1c38', 2)
    farola(d, 150, SUELO + 2, 78, '#251731', '#fff0b0')
    farola(d, 330, SUELO + 2, 78, '#251731', '#fff0b0')
    for x in (264, 296):                                     # vallas con luz ambar, donde falta la baranda
        caja(d, x, 184, x + 1, SUELO + 1, '#3a2340')
        caja(d, x + 19, 184, x + 20, SUELO + 1, '#3a2340')
        caja(d, x - 1, 183, x + 21, 187, '#f2e2c4')
        for k in range(0, 22, 7):
            poli(d, [(x - 1 + k, 187), (x + 2 + k, 183), (x + 5 + k, 183), (x + 2 + k, 187)], '#e0703a')
        caja(d, x + 1, 180, x + 3, 182, '#ffb03a', BOMBILLA)
    r = random.Random(14)
    for _ in range(16):                                      # papeles, hojas y cristales
        x, y = r.randint(90, 400), r.randint(SUELO + 3, SUELO + 40)
        caja(d, x, y, x + r.randint(1, 3), y, r.choice(('#e8d2b4', '#c99a7c', '#9a6a6c')))
    cable(d, 126, 60, 354, 60, 16, '#3a2340')
    r = random.Random(2)
    for i in range(1, 24):                          # banderines de carnaval
        t = i / 24
        x, yy = 126 + 228 * t, 60 + 16 * 4 * t * (1 - t)
        if i in (9, 17):
            continue
        poli(d, [(x - 4, yy), (x + 4, yy), (x, yy + 8)], ('#7d3f96', '#e6b43c', '#3f8f63')[i % 3])
        linea(d, x - 4, yy, x - 1, yy + 6, ('#a86ac0', '#ffd873', '#63b888')[i % 3])
    halo(g, 240, 204, 130, '#ffb765', .5, .28)
    return dict(cielo=c, nubes=n, fondo=f, frente=g)


def puente(f):
    """Puente de acero: tablero, torres y celosia, con el tramo levadizo en medio, como en el final."""
    d = pincel(f)
    y = 148
    acero, claro, medio = '#4a2f55', '#9a5e70', '#6b4060'
    for x0, x1 in ((0, 206), (308, 480)):                    # celosia de atras y de delante
        for tono, dx, dy in ((mezcla(medio, '#ec8a68', .35), 4, -2), (acero, 0, 0)):
            for x in range(x0, x1, 18):
                sube = 26 + round(8 * math.sin((x - x0) / (x1 - x0) * math.pi))
                sube2 = 26 + round(8 * math.sin(min(1, (x + 18 - x0) / (x1 - x0)) * math.pi))
                linea(d, x + dx, y - sube + dy, x + dx, y, tono)
                linea(d, x + dx, y - sube + dy, x + 18 + dx, y, tono)
                linea(d, x + 18 + dx, y - sube2 + dy, x + dx, y, tono)
                linea(d, x + dx, y - sube + dy, x + 18 + dx, y - sube2 + dy, tono, 2 if tono == acero else 1)
    caja(d, 0, y, ANCHO, y + 4, acero)
    linea(d, 0, y, ANCHO, y, claro)
    linea(d, 0, y + 5, ANCHO, y + 5, '#33203f')
    for x in range(4, ANCHO, 12):
        caja(d, x, y + 2, x + 1, y + 3, medio)
    linea(d, 210, 91, 308, 91, acero, 3)                     # tramo levadizo, ya bajado
    linea(d, 210, 91, 308, 91, claro)
    for x in range(213, 304, 15):
        linea(d, x, 93, x, y, medio)
    for x in (206, 304):
        for lado in (0, 7):
            caja(d, x + lado, 76, x + lado + 1, 168, acero)
        caja(d, x, 76, x, 168, claro)
        for yy in range(80, 146, 11):
            linea(d, x, yy, x + 8, yy + 11, acero)
            linea(d, x + 8, yy, x, yy + 11, acero)
        caja(d, x - 3, 70, x + 11, 77, acero)
        linea(d, x - 3, 70, x + 11, 70, claro)
        caja(d, x - 1, 66, x + 9, 69, medio)
        linea(d, x + 4, 60, x + 4, 66, acero)
        caja(d, x + 4, 58, x + 4, 59, '#ff5a4a', BOMBILLA)
        caja(d, x + 1, y - 9, x + 7, y - 1, '#33203f')       # caseta del puente
        caja(d, x + 2, y - 8, x + 4, y - 5, '#ffd98a', VENTANA)
        caja(d, x - 4, 160, x + 12, 172, '#3a2446')
        linea(d, x - 4, 160, x + 12, 160, claro)
    for x in (60, 140, 380, 440):
        caja(d, x, y + 5, x + 6, 168, acero)
        caja(d, x, y + 5, x, 168, claro)
        caja(d, x - 2, 164, x + 8, 170, '#3a2446')
    # El atasco: coches, un autobus y una ambulancia parados
    for x, tipo, col in ((134, 1, '#8f5a55'), (226, 0, '#7a4458'), (274, 2, '#b08a88'), (326, 0, '#8f5a55')):
        if tipo == 1:                                        # autobus
            caja(d, x, y - 13, x + 34, y - 2, col)
            linea(d, x, y - 13, x + 34, y - 13, '#d98a6a')
            for k in range(x + 2, x + 32, 5):
                caja(d, k, y - 11, k + 3, y - 8, '#2f1d3a')
            caja(d, x, y - 6, x + 34, y - 6, '#5d3a4c')
        elif tipo == 2:
            caja(d, x, y - 12, x + 15, y - 2, col)
            poli(d, [(x + 16, y - 2), (x + 16, y - 9), (x + 19, y - 9), (x + 22, y - 5), (x + 22, y - 2)], col)
            linea(d, x, y - 12, x + 15, y - 12, '#f0c0a0')
            caja(d, x + 6, y - 10, x + 7, y - 5, '#c4412f')
            caja(d, x + 4, y - 8, x + 9, y - 7, '#c4412f')
            caja(d, x + 17, y - 8, x + 18, y - 6, '#2f1d3a')
            caja(d, x + 3, y - 13, x + 5, y - 13, '#ff5a4a', BOMBILLA)
        else:
            poli(d, [(x, y - 2), (x, y - 5), (x + 4, y - 6), (x + 6, y - 9), (x + 12, y - 9), (x + 15, y - 6), (x + 19, y - 5), (x + 19, y - 2)], col)
            linea(d, x + 6, y - 9, x + 12, y - 9, '#d98a6a')
            caja(d, x + 6, y - 8, x + 12, y - 7, '#2f1d3a')
        for k in {0: (3, 13), 1: (5, 27), 2: (3, 16)}[tipo]:
            d.ellipse((x + k, y - 3, x + k + 3, y), fill=(*rgb('#1f1328'), 255))


def casa_francesa(espejo):
    w = 128
    im = Image.new('RGBA', (w, ALTO), (0, 0, 0, 0))
    d = pincel(im)
    muro, claro, oscuro, hierro = ('#a4564e', '#d07f5c', '#743a48', '#241530') if not espejo else ('#5f6f8a', '#8f9aa0', '#434c6b', '#241530')
    postigo, veta = ('#2f5f5a', '#234846') if not espejo else ('#7a3a48', '#5c2a3c')
    for x in ((18, 74) if not espejo else (34, 96)):         # chimeneas
        caja(d, x, 8, x + 11, 26, oscuro)
        caja(d, x - 1, 6, x + 12, 9, muro)
        for k in (x + 2, x + 7):
            caja(d, k, 2, k + 2, 6, '#8a5a52')
    caja(d, 0, 34, w - 10, SUELO, muro)
    r = random.Random(3 + espejo)
    for y in range(38, SUELO, 4):                            # ladrillo o tablazon, segun la casa
        linea(d, 0, y, w - 10, y, mezcla(muro, oscuro, .35))
        if not espejo:
            for x in range((y // 4 % 2) * 5, w - 12, 10):
                caja(d, x, y - 3, x, y - 1, mezcla(muro, oscuro, .3))
    for _ in range(9):                                       # desconchones
        x, y = r.randint(2, w - 26), r.randint(40, 186)
        caja(d, x, y, x + r.randint(4, 10), y + r.randint(1, 3), mezcla(muro, claro, .4))
    caja(d, w - 13, 34, w - 10, SUELO, claro)
    caja(d, 0, 26, w - 5, 34, oscuro)
    caja(d, 0, 26, w - 5, 27, claro)
    for x in range(4, w - 8, 8):
        caja(d, x, 30, x + 3, 33, claro)
    for piso, (y, h) in enumerate(((46, 45), (104, 45), (158, 37))):
        for i, x in enumerate(range(12, w - 28, 34)):
            on = (piso + i + espejo) % 3 != 1
            caja(d, x - 6, y - 3, x + 21, y - 1, claro)
            caja(d, x - 7, y - 4, x + 22, y - 4, mezcla(claro, '#ffffff', .3))
            suelto = (piso, i, espejo) in ((0, 1, False), (1, 2, True))          # un postigo descolgado
            for lado, sx in ((0, x - 5), (1, x + 15)):
                if suelto and lado:
                    poli(d, [(sx, y + 1), (sx + 5, y + 5), (sx + 9, y + h - 6), (sx + 4, y + h - 9)], postigo)
                    linea(d, sx + 5, y + 5, sx + 9, y + h - 6, veta)
                    continue
                caja(d, sx, y, sx + 5, y + h, postigo)
                for yy in range(y + 2, y + h, 3):
                    linea(d, sx + 1, yy, sx + 4, yy, veta)
                linea(d, sx, y, sx, y + h, mezcla(postigo, '#ffffff', .18))
            caja(d, x + 1, y, x + 14, y + h, '#ffce72' if on else '#2a1c3a', VENTANA if on else 255)
            if on:
                caja(d, x + 1, y, x + 14, y + 6, '#fff0b8', VENTANA)
            linea(d, x + 8, y, x + 8, y + h, '#3a2440')
            for yy in (y + 7, y + h // 2 + 3):
                linea(d, x + 1, yy, x + 14, yy, '#3a2440')
            if piso == 2:
                caja(d, x + 1, y + h - 9, x + 14, y + h, mezcla(postigo, '#1a1020', .3))
                caja(d, x - 7, SUELO - 2, x + 22, SUELO, claro)
            if (piso, i) == ((2, 1) if not espejo else (0, 0)):
                tapiada(d, x + 1, y + 2, 14, h - 12, '#8a6248', '#c08f62', 6 + espejo)
    for y in (92, 150):                              # balcones de hierro, con su encaje arriba
        arriba = 36 if y == 92 else 97
        postes = (2, 44, 86, w - 3)
        for x in postes:
            caja(d, x, arriba, x + 1, y, hierro)
            caja(d, x - 1, y - 18, x + 2, y - 17, hierro)
        for a, b in zip(postes, postes[1:]):
            for x, sube in bombeo(a, b, 7):
                linea(d, x, arriba, x, arriba + 8 - sube, hierro if (x + sube) % 2 or sube < 2 else mezcla(hierro, muro, .3))
        caja(d, 0, y, w - 1, y + 3, hierro)
        linea(d, 0, y, w - 1, y, '#c97a5a')
        linea(d, 0, y + 4, w - 11, y + 4, mezcla(muro, '#1a1020', .5))
        linea(d, 0, y - 15, w - 1, y - 15, hierro, 2)
        linea(d, 0, y - 16, w - 1, y - 16, '#5a3a58')
        linea(d, 0, y - 11, w - 1, y - 11, hierro)
        for x in range(1, w, 5):
            linea(d, x, y - 14, x, y, hierro)
            if x % 10 == 1:
                d.ellipse((x + 1, y - 8, x + 4, y - 5), outline=(*rgb(hierro), 255))
        for k, x in enumerate(range(8, w - 6, 13)):          # collares de carnaval que se quedaron en la baranda
            col = ('#7d3f96', '#e6b43c', '#3f8f63')[k % 3]
            if r.random() < .6:
                for j in range(0, 9, 2):
                    caja(d, x + round(1.6 * math.sin(j)), y + 1 + j, x + round(1.6 * math.sin(j)), y + 1 + j, col)
    im2 = capa()
    im2.paste(im, (0, 0))
    for i, (x, y) in enumerate(((23, 52), (65, 54), (106, 52), (23, 112), (65, 114), (106, 113))):   # helechos colgando del encaje
        linea(pincel(im2), x, y - 9, x, y, '#241530')
        copa(im2, x, y + 3, 9, 6, ['#2f4a3a', '#4f7a4a', '#8fae5a'], 60 + i)
        dd = pincel(im2)
        for k in range(-7, 8, 2):
            linea(dd, x + k, y + 5, x + k + (1 if k > 0 else -1), y + 8 + (k * 5 + i) % 5, '#3f6644')
    im = im2.crop((0, 0, w, ALTO))
    if espejo:
        im = im.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    d = pincel(im)                                           # el rotulo colgado sobre la acera
    x = 4 if espejo else w - 36
    caja(d, x, 158, x + 31, 170, '#241530')
    caja(d, x + 1, 159, x + 30, 169, '#3b1f3c')
    texto(im, x + 16, 159, 'JAZZ' if espejo else 'CAFE', '#7de8ff' if espejo else '#ffb35a', 8, NEON, True)
    linea(pincel(im), x + 4, 154, x + 4, 158, '#241530')
    linea(pincel(im), x + 27, 154, x + 27, 158, '#241530')
    return im


def blood_harvest():
    """La granja al final del bosque: cielo rojo, el puente del tren, el maizal y el molino (las aspas las gira la aplicacion)."""
    c = cielo([(0, '#1d1233'), (40, '#43204f'), (80, '#8a2c50'), (112, '#d24a4a'), (140, '#ff8a4c'), (165, '#ffc56b')])
    nubes(c, 100, 156, .44, '#c4505a', '#ffc070', 29, 120, 5)
    astro(c, 176, 134, 28, '#ffe9a0', '#ffbf66', '#ff8a4c')
    silueta(c, lomas(166, 34, 60, 17), '#a03e54')
    for i in range(24):
        pino(c, i * 21 + (i * 7) % 11, 182, 20 + (i * 13) % 16, ['#8a3350'], i + 40)
    for i in range(30):
        if 6 < i < 14:                                       # el claro de los campos, frente al sol
            continue
        pino(c, i * 17 + (i * 7) % 11, 190, 30 + (i * 13) % 26, ['#6a2648', '#8a3350'], i, -1 if i > 11 else 1)
    d = pincel(c)
    caja(d, 0, 186, ANCHO, SUELO, '#6a2648')
    linea(d, 100, 186, 236, 186, '#d9704e')
    # puente del tren a lo lejos
    linea(d, 300, 148, 480, 140, '#4a1c3e', 3)
    linea(d, 300, 147, 480, 139, '#a04a50')
    for x in range(306, 480, 16):
        y = 147 - (x - 300) * .045
        linea(d, x, y, x - 4, 190, '#4a1c3e', 2)
        linea(d, x, y, x + 4, 190, '#4a1c3e')
        linea(d, x, 151, x + 12, 170, '#4a1c3e')
        linea(d, x + 14, 151, x + 2, 170, '#4a1c3e')
        linea(d, x - 2, 170, x + 15, 169, '#4a1c3e')

    n = capa()
    nubes(n, -30, 92, .5, '#2f173c', '#9a3658', 13, 120, 13, '#241036', True)
    nubes(n, 66, 128, .42, '#8a2f4c', '#ff9d5c', 21, 120, 6, None, True)

    f = capa()
    for i, (x, h, inc) in enumerate(((36, 150, .05), (92, 118, -.1), (452, 160, -.06), (404, 112, .12))):
        arbol_seco(f, x, SUELO, h, '#321338', 70 + i, 5 if h > 130 else 3, inc, .55)
    d = pincel(f)
    granero(d)
    # Silo y casa de campo
    for x in range(334, 357):
        u = (x - 334) / 22
        linea(d, x, 104 - round(12 * math.sqrt(max(0, 1 - (2 * u - 1) ** 2))), x, SUELO, mezcla('#b88a8c', '#4a3048', min(1, abs(u - .2) * 1.3)))
    for y in range(110, SUELO, 9):
        linea(d, 334, y, 356, y, '#4a3048')
        linea(d, 336, y + 1, 342, y + 1, '#c89a94')
    linea(d, 352, 100, 352, SUELO, '#2b1430')
    for y in range(102, SUELO, 4):
        linea(d, 350, y, 354, y, '#2b1430')
    caja(d, 112, 150, 164, SUELO, '#5c3a58')
    for y in range(152, SUELO, 4):
        linea(d, 112, y, 164, y, '#4a2c4c')
    caja(d, 162, 150, 164, SUELO, '#a05a5a')                 # la luz del sol en la esquina
    caja(d, 150, 116, 158, 138, '#4a2c4c')                   # chimenea
    caja(d, 149, 114, 159, 116, '#6d4766')
    poli(d, [(106, 151), (138, 122), (170, 151)], '#35183a')
    poli(d, [(118, 150), (138, 131), (158, 150)], '#6d4766')
    linea(d, 138, 122, 170, 151, '#c0583f')
    d.ellipse((133, 138, 142, 147), fill=(*rgb('#2b1430'), 255))
    d.ellipse((135, 140, 140, 145), fill=(*rgb('#ffd070'), VENTANA))
    ventanas(d, 117, 157, 148, 176, 9, 14, 15, 20, '#1f0f26', ['#ffd070'], 1, 3, '#8a6480', '#2b1430')
    caja(d, 149, 156, 159, 180, '#2b1430')
    caja(d, 151, 158, 157, 180, '#7a4a58')
    caja(d, 106, 180, 170, 182, '#35183a')
    linea(d, 106, 180, 170, 180, '#a05a5a')
    for x in range(108, 171, 12):
        linea(d, x, 182, x, SUELO, '#35183a')
    for x in (107, 128, 148, 168):                           # el porche
        linea(d, x, 153, x, 180, '#35183a')
    poli(d, [(104, 154), (110, 149), (166, 149), (172, 154)], '#43204a')
    # Torre del molino
    for dx in (-9, 9):
        linea(d, 204 + dx, SUELO, 204 + dx // 4, 92, '#2b1032', 2)
    for y in range(100, SUELO, 16):
        s = 3 + (y - 92) * .058
        linea(d, 204 - s, y, 204 + s, y, '#2b1032')
        linea(d, 204 - s, y, 204 + s + 1, y + 16, '#2b1032')
        linea(d, 204 + s, y, 204 - s - 1, y + 16, '#2b1032')
    # Tractor abandonado junto al silo
    d.ellipse((364, 172, 388, SUELO + 1), fill=(*rgb('#1f0d28'), 255))
    d.ellipse((371, 179, 381, 189), fill=(*rgb('#8a3a40'), 255))
    caja(d, 380, 176, 408, 187, '#a5323f')
    caja(d, 380, 176, 408, 177, '#e8886a')
    caja(d, 400, 178, 407, 186, '#4a1c3e')
    d.ellipse((396, 183, 409, SUELO + 1), fill=(*rgb('#1f0d28'), 255))
    d.ellipse((400, 187, 405, 192), fill=(*rgb('#8a3a40'), 255))
    linea(d, 372, 160, 372, 176, '#2b1032')
    linea(d, 386, 160, 386, 176, '#2b1032')
    caja(d, 368, 158, 390, 160, '#a5323f')
    caja(d, 398, 166, 399, 176, '#2b1032')

    g = capa()
    suelo(g, '#5a2f3e', '#744048', '#3f2036', '#c9604e', 33)
    d = pincel(g)
    r = random.Random(9)
    for x in range(0, ANCHO, 26):                    # cerca, con un tramo vencido
        if x == 234:
            linea(d, x + 2, SUELO + 2, x + 9, 176, '#2a1230', 3)
            continue
        alto = r.randint(-2, 2)
        caja(d, x, 170 + alto, x + 3, SUELO + 2, '#2a1230')
        caja(d, x, 170 + alto, x, SUELO + 2, '#c0583f')
        caja(d, x, 170 + alto, x + 3, 170 + alto, '#c0583f')
    for y in (175, 185):
        for x in range(0, ANCHO, 26):
            a, b = r.randint(-1, 1), r.randint(-1, 1)
            if x in (208, 234):
                if y == 185 and x == 208:
                    linea(d, x, y, x + 24, SUELO, '#2a1230', 2)
                continue
            linea(d, x, y + a, x + 26, y + b, '#2a1230', 2)
            linea(d, x, y + a - 1, x + 26, y + b - 1, '#7a3a44')
    espantapajaros(g, 74, SUELO + 3)
    d = pincel(g)
    for x, y, w in ((318, 201, 7), (329, 204, 5), (308, 205, 4)):    # calabazas
        d.ellipse((x - w, y - w, x + w, y + w * .6), fill=(*rgb('#c9602f'), 255))
        d.ellipse((x - w * .5, y - w, x + w * .3, y + w * .6), fill=(*rgb('#e8884a'), 255))
        linea(d, x, y - w - 2, x + 1, y - w, '#4a5a34', 2)
    for _ in range(90):                              # hojas secas
        x, y = r.randint(0, ANCHO), r.randint(SUELO + 3, ALTO - 2)
        caja(d, x, y, x + 1, y, r.choice(('#b5523a', '#d98a3f', '#7d3038')))
    hierba(g, SUELO + 1, '#7d3038', 4, (2, 7), 3)
    halo(g, 176, 202, 130, '#ff8a4c', .42, .28)
    return dict(cielo=c, nubes=n, fondo=f, frente=g)


def granero(d):
    """El granero rojo, con el pajar abierto, tablas que faltan y la veleta."""
    x0, x1, y0 = 236, 330, 128
    r = random.Random(17)
    caja(d, x0, y0, x1, SUELO, '#a5323f')
    poli(d, [(x0 - 8, y0 + 2), (x0 + 12, 100), (283, 82), (x1 - 12, 100), (x1 + 8, y0 + 2)], '#a5323f')
    for x in range(x0, x1, 5):
        arriba = max(86, 100 - (x - x0 - 12) * .53 if x < 283 else 100 - (x1 - 12 - x) * .53)
        tono = r.choice(('#a5323f', '#ad3a44', '#98293a', '#a5323f'))
        caja(d, x, arriba + 4, x + 4, SUELO, tono)
        linea(d, x, arriba + 4, x, SUELO, '#84253a')
        if r.random() < .5:
            yy = r.randint(130, 190)
            linea(d, x + 1, yy, x + 4, yy, '#84253a')
        if r.random() < .16:
            yy = r.randint(134, 184)
            caja(d, x + 1, yy, x + 3, yy + 6, '#3a1428')
    poli(d, [(x0 - 8, y0 + 2), (x0 + 12, 100), (283, 82), (283, 87), (x0 + 15, 104), (x0 - 2, y0 + 2)], '#e8886a')
    poli(d, [(x1 + 8, y0 + 2), (x1 - 12, 100), (283, 82), (283, 87), (x1 - 15, 104), (x1 + 2, y0 + 2)], '#5b1b36')
    for a, b in (((x0 - 6, y0), (x0 + 12, 101)), ((x0 + 13, 101), (282, 84))):
        linea(d, *a, *b, '#ffb08a')
    linea(d, 283, 66, 283, 82, '#2b1032')                    # veleta
    linea(d, 276, 72, 290, 72, '#2b1032')
    poli(d, [(290, 69), (294, 72), (290, 75)], '#2b1032')
    poli(d, [(280, 66), (287, 66), (284, 61)], '#2b1032')
    caja(d, 271, 95, 295, 114, '#f0d9c0')                    # pajar con paja y polea
    caja(d, 273, 97, 293, 114, '#1a0c20')
    for x in range(274, 293, 2):
        linea(d, x, 113, x + r.randint(-1, 1), 108 - r.randint(0, 3), r.choice(('#d98a4a', '#ffb45c', '#a5603a')))
    caja(d, 281, 90, 285, 93, '#2b1032')
    linea(d, 283, 93, 283, 100, '#c9a06c')
    caja(d, 260, 143, 307, SUELO, '#f0d9c0')
    caja(d, 262, 146, 304, SUELO, '#1a0c20')
    for x in range(264, 304, 7):                             # algo de dentro: un poste, paja y luz entre las tablas
        linea(d, x, 150, x, 176, '#2a1428')
    caja(d, 264, 184, 280, SUELO, '#5a3428')
    caja(d, 264, 184, 280, 185, '#a5603a')
    for x in range(264, 281, 4):
        linea(d, x, 186, x, SUELO, '#7a4430')
    for a, b in ((240, 257), (310, 327)):                    # hojas de la puerta, abiertas a los lados
        caja(d, a, 145, b, SUELO - 1, '#8f2b3a')
        for p, q in (((a, 145), (b, 145)), ((a, 170), (b, 170)), ((a, SUELO - 2), (b, SUELO - 2)), ((a, 145), (a, SUELO - 1)), ((b, 145), (b, SUELO - 1)), ((a, 170), (b, 145)), ((a, SUELO - 2), (b, 170))):
            linea(d, *p, *q, '#f0d9c0')


def espantapajaros(im, x, base):
    d = pincel(im)
    caja(d, x, base - 40, x + 1, base, '#2a1230')
    linea(d, x - 13, base - 30, x + 14, base - 31, '#2a1230', 2)
    poli(d, [(x - 5, base - 32), (x + 6, base - 32), (x + 7, base - 14), (x - 6, base - 13)], '#6a3a4c')
    poli(d, [(x - 12, base - 32), (x - 4, base - 32), (x - 4, base - 27), (x - 13, base - 26)], '#6a3a4c')
    poli(d, [(x + 5, base - 32), (x + 13, base - 33), (x + 15, base - 27), (x + 5, base - 27)], '#6a3a4c')
    linea(d, x + 6, base - 32, x + 7, base - 14, '#d9704e')
    for k in (-14, -13, 15, 16):
        linea(d, x + k, base - 30, x + k + (1 if k > 0 else -1) * 2, base - 25, '#ffb45c')
    for k in range(-6, 8, 3):
        linea(d, x + k, base - 14, x + k, base - 10, '#d98a4a')
    d.ellipse((x - 3, base - 41, x + 5, base - 33), fill=(*rgb('#d9a06a'), 255))
    caja(d, x - 1, base - 38, x - 1, base - 37, '#2a1230')
    caja(d, x + 3, base - 38, x + 3, base - 37, '#2a1230')
    linea(d, x - 1, base - 35, x + 3, base - 35, '#2a1230')
    linea(d, x - 7, base - 41, x + 9, base - 41, '#2a1230', 2)
    poli(d, [(x - 3, base - 41), (x + 1, base - 49), (x + 5, base - 41)], '#2a1230')


def swamp_fever():
    """El pantano: cipreses con musgo, la cabana sobre pilotes y el agua quieta (los reflejos los hace la aplicacion)."""
    c = cielo([(0, '#0d2a33'), (40, '#17474c'), (80, '#2b6f66'), (115, '#5fa077'), (142, '#b9cf86'), (160, '#f0eaa6')])
    nubes(c, 10, 110, .48, '#1f5a58', '#4f957c', 37, 130, 10)
    astro(c, 300, 112, 25, '#fdf6c0', '#e3e39a', '#d5e094')
    for i in range(26):                               # bosque en la niebla
        cipres(c, i * 19 + (i * 5) % 9, 170, 66 + (i * 23) % 46, 2, ['#86b88e' if i % 2 else '#74aa86'], i, '#7fb28a')
    for i in range(13):
        if i in (7, 8):                                      # el claro por donde entra el sol
            continue
        cipres(c, i * 39 + (i * 11) % 17, 172, 96 + (i * 31) % 50, 3, ['#4a8a78'], 50 + i, '#5a9a80')
    d = pincel(c)
    caja(d, 0, 168, ANCHO, ALTO, '#2b6f66')
    caja(d, 0, 168, ANCHO, 168, '#c9d890')

    f = capa()
    for i, (x, h, w) in enumerate(((24, 176, 9), (74, 150, 5), (398, 160, 6), (452, 186, 10), (356, 118, 4))):
        cipres(f, x, 180 if w > 5 else 174, h, w, ['#173a40', '#2f6560'], 80 + i, '#2a5a52')
    avioneta(f, 98)
    d = pincel(f)
    # La cabana
    x0, x1, y0 = 212, 292, 122
    for x in (202, 216, 238, 264, 286, 302):
        caja(d, x, 158, x + 3, 184, '#16282f')
        linea(d, x, 158, x, 184, '#2f4a4a')
    linea(d, 218, 160, 240, 182, '#16282f')
    linea(d, 287, 160, 266, 182, '#16282f')
    caja(d, x0, y0, x1, 158, '#4d4a45')
    r = random.Random(6)
    for x in range(x0, x1, 5):                               # tablones desiguales
        tono = r.choice(('#4d4a45', '#565048', '#444340', '#5c5448'))
        caja(d, x, y0, x + 4, 158, tono)
        linea(d, x, y0, x, 158, '#33343a')
        if r.random() < .5:
            yy = r.randint(126, 154)
            linea(d, x + 1, yy, x + 4, yy, '#33343a')
    caja(d, x0, y0, x0 + 2, 158, '#7a7560')
    caja(d, x0, y0 + 1, x1, y0 + 3, '#2c2c30')               # sombra del alero
    poli(d, [(x0 - 10, y0 + 3), (x0 + 12, 98), (x1 - 12, 98), (x1 + 10, y0 + 3)], '#6b4a3a')
    for i in range(6):                                       # tejas de madera, con huecos y musgo
        yy = y0 + 1 - i * 4
        linea(d, x0 - 9 + i * 4, yy, x1 + 9 - i * 4, yy, '#4f3630')
        for x in range(x0 - 7 + i * 4 + i % 2 * 3, x1 + 6 - i * 4, 7):
            linea(d, x, yy - 3, x, yy, '#4f3630')
            if r.random() < .22:
                caja(d, x + 1, yy - 3, x + 5, yy - 1, r.choice(('#805a44', '#5a7a4a', '#3f2c2c')))
    linea(d, x0 + 12, 98, x1 - 12, 98, '#c79a68')
    linea(d, x0 - 10, y0 + 3, x0 + 12, 98, '#a87a54')
    for x in range(x0 - 6, x1 + 8, 9):
        if r.random() < .7:
            linea(d, x, y0 + 4, x, y0 + 5 + r.randint(0, 5), '#3f6a50')
    caja(d, x0 + 8, 130, x0 + 29, 148, '#33343a')
    caja(d, x0 + 10, 132, x0 + 27, 146, '#ffd878', VENTANA)
    linea(d, x0 + 18, 132, x0 + 18, 146, '#38281f')
    linea(d, x0 + 10, 139, x0 + 27, 139, '#38281f')
    caja(d, x0 + 7, 148, x0 + 30, 149, '#8d7a5c')
    caja(d, x0 + 42, 128, x0 + 61, 158, '#33343a')
    caja(d, x0 + 44, 130, x0 + 59, 158, '#ffc860', VENTANA)  # la puerta, abierta: se ve la luz de dentro
    caja(d, x0 + 44, 130, x0 + 59, 134, '#ffe09a', VENTANA)
    poli(d, [(x0 + 60, 130), (x0 + 68, 133), (x0 + 68, 160), (x0 + 60, 158)], '#3b3a3a')
    linea(d, x0 + 64, 132, x0 + 64, 158, '#2a2a2e')
    caja(d, x0 - 14, 158, x1 + 16, 161, '#7d5b40')
    linea(d, x0 - 14, 158, x1 + 16, 158, '#c9a06c')
    for x in range(x0 - 10, x1 + 14, 8):
        linea(d, x, 159, x, 161, '#5a4232')
    for x in (x0 - 13, x0 - 3, x1 + 4, x1 + 14):
        caja(d, x, 145, x + 1, 158, '#5a4232')
    for a, b in ((x0 - 13, x0 - 2), (x1 + 4, x1 + 15)):
        linea(d, a, 146, b, 146, '#8a684a')
        linea(d, a, 151, b, 151, '#5a4232')
    caja(d, x1 - 14, 76, x1 - 11, 100, '#33363a')            # chimenea de chapa
    caja(d, x1 - 16, 74, x1 - 9, 76, '#55595a')
    linea(d, x1 - 14, 77, x1 - 14, 99, '#6d7270')
    caja(d, x1 - 6, 148, x1 + 1, 157, '#5a4a3c')             # barril y nasa
    linea(d, x1 - 6, 151, x1 + 1, 151, '#8d7a5c')
    linea(d, x1 - 6, 155, x1 + 1, 155, '#8d7a5c')
    linea(d, x0 + 36, 124, x0 + 36, 127, '#2c2c30')
    caja(d, x0 + 35, 128, x0 + 37, 131, '#ffe79a', BOMBILLA)
    # Pasarela de tablas que se pierde, con un tramo hundido
    for x in range(312, 480, 22):
        caja(d, x, 156, x + 2, 182, '#1b3236')
        linea(d, x, 156, x, 182, '#35544f')
        caja(d, x, 146, x + 1, 158, '#3f3a30')
    caja(d, 304, 160, 480, 163, '#5f4a38')
    linea(d, 304, 160, 480, 160, '#a98a5c')
    for x in range(306, 480, 6):
        linea(d, x, 161, x, 163, '#46382c')
    cable(d, 312, 148, 480, 148, 3, '#6d5f48')

    g = capa()
    d = pincel(g)
    r = random.Random(14)
    for _ in range(30):                                      # nenufares
        x, y = r.randint(0, ANCHO), r.randint(176, 193)
        w = 2 + (y - 172) // 5
        d.ellipse((x - w, y - 1, x + w, y + 1), fill=(*rgb('#2c6a4c'), 255))
        linea(d, x - w + 1, y - 1, x + w - 1, y - 1, '#6fae62')
        if r.random() < .25:
            caja(d, x, y - 2, x + 1, y - 2, '#f4d9e8')
    tablas(g, '#4b4034', '#63533f', '#352e2b', '#b99a62', 6)
    for i, (x, h) in enumerate(((-6, 216), (486, 220))):
        cipres(g, x, SUELO + 10, h, 17, ['#0d2229', '#1f454a'], 100 + i, '#1b3f40')
    d = pincel(g)
    for x in range(8, 474, 58):                        # postes del muelle con cuerda
        caja(d, x, 176, x + 5, SUELO + 6, '#2a221f')
        caja(d, x, 176, x + 1, SUELO + 6, '#8f744c')
        caja(d, x - 1, 173, x + 6, 175, '#a98a5c')
        caja(d, x, 180, x + 5, 182, '#b09868')
        if x != 240:                                   # aqui la cuerda se solto
            cable(d, x + 5, 181, x + 58, 181, 7, '#8c7650')
        else:
            cable(d, x + 5, 181, x + 22, 194, 4, '#8c7650')
    for x in list(range(0, 470, 9)):                   # juncos
        if r.random() < .55 and not 180 < x < 330:
            h = r.randint(10, 26)
            linea(d, x, SUELO, x + r.randint(-3, 3), SUELO - h, '#1d4a44')
            if r.random() < .3:
                caja(d, x, SUELO - h - 5, x + 1, SUELO - h, '#5a3c2a')
    halo(g, 300, 202, 130, '#d5e094', .28, .28)
    return dict(cielo=c, fondo=f, frente=g)


def avioneta(im, x):
    """El avion estrellado: la cola sale del agua en diagonal (el agua tapa lo que baja de la fila 170)."""
    d = pincel(im)
    A, B, n = (x + 14, 176), (x + 102, 126), (.494, .869)

    def en(t, lado, extra=0):
        w = (13 - 8.5 * t ** 1.6) + extra
        return A[0] + (B[0] - A[0]) * t + n[0] * w * lado, A[1] + (B[1] - A[1]) * t + n[1] * w * lado

    for k in range(24, -1, -1):                              # el tubo, por franjas: luz arriba y sombra abajo
        lado = k / 12 - 1
        tono = mezcla('#dfe6da', '#5b7476', min(1, max(0, (lado + .75) / 1.6)))
        poli(d, [en(t / 10, lado) for t in range(11)] + [en(t / 10, lado + .1) for t in range(10, -1, -1)], tono)
    poli(d, [en(t / 10, .16) for t in range(11)] + [en(t / 10, .42) for t in range(10, -1, -1)], '#b8433e')
    for t in (.2, .29, .38, .47, .56, .65):                  # ventanillas
        px, py = en(t, -.22)
        caja(d, px, py, px + 2, py + 2, '#1e3a40')
        caja(d, px, py, px, py, '#8fb0ac')
    for t in (.14, .42, .72):                                # juntas del fuselaje
        linea(d, *en(t, -1), *en(t, 1), '#7f9694')
    poli(d, [en(.1, .3), en(.2, .25), en(.22, .7), en(.17, .95), en(.09, .8)], '#1b3438')   # desgarron
    deriva = [en(.7, -.9), (x + 74, 98), (x + 86, 92), (x + 97, 124)]
    poli(d, deriva, '#c9d2c4')
    poli(d, [(x + 74, 108), (x + 74, 98), (x + 86, 92), (x + 91, 106)], '#b8433e')
    linea(d, x + 74, 98, *en(.7, -.9), '#f0f4e8')
    linea(d, x + 86, 92, x + 97, 124, '#7f9694')
    poli(d, [(x + 84, 135), (x + 96, 128), (x + 108, 137), (x + 100, 142)], '#a9b8b0')    # estabilizador
    linea(d, x + 84, 135, x + 96, 128, '#e6ece0')
    poli(d, [(x + 78, 124), (x + 66, 119), (x + 62, 123), (x + 74, 130)], '#8fa3a0')
    r = random.Random(3)
    for t in (.12, .3, .5, .8):                              # ya le crece musgo
        px, py = en(t, -1)
        musgo(d, round(px), round(py), r.uniform(5, 11), '#3f6a50', r)


def hard_rain():
    """Ducatel bajo la tormenta: el anuncio de la hamburgueseria, el ingenio azucarero y la calle inundada."""
    c = cielo([(0, '#0b1418'), (45, '#152a2d'), (90, '#22464a'), (130, '#386a66'), (165, '#6a9a86'), (190, '#a5c2a0')])
    silueta(c, lomas(180, 30, 30, 19), '#3f6e68')
    d = pincel(c)
    for x in range(-6, 480, 62):                       # postes de luz lejanos, y el canaveral
        linea(d, x, 118, x, 190, '#2c5452')
        linea(d, x - 7, 124, x + 7, 124, '#2c5452')
        cable(d, x, 124, x + 62, 124, 8, '#2c5452')
        cable(d, x - 6, 125, x + 56, 125, 9, '#2c5452')
    r = random.Random(8)
    for x in range(0, ANCHO, 2):
        h = 12 + 7 * math.sin(x * .05) + r.randint(0, 7)
        linea(d, x, SUELO, x + r.randint(-1, 2), SUELO - h, '#234b4c')
        if r.random() < .3:
            linea(d, x, SUELO - h + 3, x - 4, SUELO - h + 6, '#2f5f5a')

    n = capa()
    nubes(n, -50, 84, .66, '#0f1f24', '#2d5557', 41, 160, 20, '#0a161a', True)
    nubes(n, 44, 134, .52, '#1c3a3e', '#4f807a', 43, 120, 11, '#152e33', True)

    f = capa()
    ingenio(f)
    hamburgueseria(f)
    g = capa()
    d = pincel(g)
    # El poste del anuncio, bien alto, como se ve llegando
    caja(d, 246, 40, 251, SUELO, '#c9c2a4')
    caja(d, 246, 40, 247, SUELO, '#f0e8c4')
    caja(d, 251, 40, 251, SUELO, '#7d7a68')
    for y in range(100, SUELO, 16):
        caja(d, 246, y, 251, y, '#9c967c')
    caja(d, 241, SUELO - 6, 256, SUELO + 2, '#7d7a68')
    caja(d, 241, SUELO - 6, 256, SUELO - 6, '#c9c2a4')
    d.rounded_rectangle((196, 32, 302, 76), 12, fill=(*rgb('#7a1f22'), 255))
    d.rounded_rectangle((199, 35, 299, 73), 10, fill=(*rgb('#e2542f'), 255))
    d.rounded_rectangle((203, 38, 295, 70), 8, fill=(*rgb('#f2dfae'), 255))
    d.pieslice((236, 39, 264, 61), 180, 360, fill=(*rgb('#d08a3c'), 255))       # hamburguesa
    d.pieslice((238, 40, 254, 58), 180, 300, fill=(*rgb('#e8a858'), 255))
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
    caja(d, 0, SUELO, ANCHO, SUELO + 3, '#5a7a76')                              # la acera y su bordillo
    caja(d, 0, SUELO, ANCHO, SUELO, '#b8d4c0')
    caja(d, 0, SUELO + 4, ANCHO, SUELO + 5, '#33504f')
    for x in range(10, ANCHO, 26):
        linea(d, x, SUELO + 1, x - 3, SUELO + 3, '#44625f')
    caja(d, 214, SUELO + 4, 232, SUELO + 5, '#101d21')                          # el sumidero que ya no traga
    farola(d, 172, SUELO + 1, 104, '#16262b', '#fff2b8', 16)
    farola(d, 460, SUELO + 1, 110, '#16262b', '#fff2b8', -16)
    caja(d, 276, 184, 287, SUELO + 1, '#3f6a66')                                # contenedor, senal y neumaticos
    caja(d, 274, 181, 289, 184, '#6a9a8c')
    linea(d, 279, 186, 279, SUELO, '#2c4f4e')
    linea(d, 284, 186, 284, SUELO, '#2c4f4e')
    linea(d, 216, SUELO, 211, 166, '#8a9a90', 2)
    poli(d, [(202, 160), (210, 152), (219, 158), (212, 167)], '#e0a83a')
    linea(d, 207, 160, 214, 158, '#33302a')
    for x, y in ((14, 195), (24, 196), (19, 189)):
        d.ellipse((x - 6, y - 3, x + 6, y + 4), fill=(*rgb('#141c20'), 255))
        d.ellipse((x - 3, y - 2, x + 3, y + 1), fill=(*rgb('#3a4a4c'), 255))
    coche(g, 92, SUELO + 6, '#6d7f86', '#4a5960', '#1c2b31', '#fff2b8')
    d = pincel(g)
    linea(d, 118, 187, 124, 183, '#8fb0a8')                                     # el parabrisas estrellado y la puerta abierta
    linea(d, 121, 188, 119, 182, '#8fb0a8')
    poli(d, [(124, 189), (117, 192), (117, 200), (124, 197)], '#5d6f76')
    return dict(cielo=c, nubes=n, fondo=f, frente=g)


def ingenio(f):
    """El ingenio azucarero: naves de ladrillo, chimenea, tolva, cinta y tuberias."""
    d = pincel(f)
    caja(d, 0, 90, 30, SUELO, '#3a4a4c')
    for x in range(0, 31, 4):
        linea(d, x, 90, x, SUELO, '#2c393c')
    for x, y in ((6, 120), (18, 104), (22, 150), (4, 168)):                      # oxido
        caja(d, x, y, x + 2, y + 16, '#5d4438')
    poli(d, [(-2, 90), (15, 72), (32, 90)], '#4f6463')
    linea(d, 15, 72, 32, 90, '#86a098')
    ladrillos(f, 74, 50, 100, 88, '#5d3a38', '#48292e', '#77504a', 13)
    ladrillos(f, 104, 22, 120, 96, '#6b4540', '#523034', '#86605a', 12)
    d = pincel(f)
    caja(d, 117, 24, 120, 96, '#4a2c30')
    caja(d, 101, 18, 123, 23, '#8a6058')
    caja(d, 101, 18, 123, 18, '#b98a78')
    for y in (40, 60):
        caja(d, 103, y, 121, y + 1, '#3a262c')
    caja(d, 112, 14, 113, 17, '#ff5a4a', BOMBILLA)
    poli(d, [(28, 110), (92, 80), (156, 110)], '#33262e')
    linea(d, 28, 110, 92, 80, '#7d9a8c')
    linea(d, 92, 80, 156, 110, '#56706a')
    for k in range(1, 7):
        linea(d, 92 - k * 9, 80 + k * 4.3, 92 - k * 9, 110, '#261b23')
        linea(d, 92 + k * 9, 80 + k * 4.3, 92 + k * 9, 110, '#261b23')
    ladrillos(f, 34, 110, 150, SUELO, '#5d3a38', '#48292e', '#77504a', 11)
    d = pincel(f)
    caja(d, 32, 109, 152, 112, '#7d6058')
    caja(d, 146, 112, 150, SUELO, '#43282e')
    ventanas(d, 44, 122, 146, 192, 14, 18, 24, 30, '#1b252b', ['#ffcf6b'], .4, 7, '#8d8478', '#2c1e26')
    for x, y in ((92, 122), (44, 152)):                                          # cristales rotos y tablas
        linea(d, x + 2, y + 16, x + 6, y + 8, '#7fa8a4')
        linea(d, x + 13, y + 2, x + 9, y + 6, '#7fa8a4')
    tapiada(d, 116, 152, 14, 18, '#6a5040', '#a08a6c', 4)
    poli(d, [(70, 53), (87, 40), (104, 53)], '#33262e')
    linea(d, 70, 53, 87, 40, '#7d9a8c')
    caja(d, 80, 60, 93, 72, '#ffcf6b', VENTANA)
    linea(d, 87, 60, 87, 72, '#2c1e26')
    linea(d, 80, 66, 93, 66, '#2c1e26')
    poli(d, [(12, 78), (76, 58), (76, 66), (12, 87)], '#6a5a4c')                 # la cinta
    linea(d, 12, 78, 76, 58, '#a08a6c')
    linea(d, 12, 86, 76, 66, '#3a2f30')
    for x in range(16, 76, 8):
        y = 78 - (x - 12) * .31
        linea(d, x, y, x + 6, y + 6, '#4a3e38')
    for x in (34, 52, 68):
        y = 87 - (x - 12) * .32
        linea(d, x, y, x, 112 - max(0, x - 30) * .4, '#3a2f30', 2)
    caja(d, 152, 134, 160, SUELO, '#5a6a68')                                     # deposito de melaza
    caja(d, 152, 134, 154, SUELO, '#86a098')
    d.ellipse((150, 128, 162, 138), fill=(*rgb('#6d807c'), 255))
    linea(d, 156, 128, 156, 120, '#5a6a68', 2)
    linea(d, 146, 120, 157, 120, '#5a6a68', 2)


def hamburgueseria(f):
    """Local bajo de carretera: rotulo sobre el tejado, toldo a rayas y la barra que se ve por los cristales."""
    d = pincel(f)
    caja(d, 306, 112, 428, 127, '#7a1f22')
    caja(d, 308, 113, 426, 126, '#e9dfc0')
    caja(d, 308, 113, 426, 113, '#fff6d8')
    texto(f, 367, 115, 'BURGERS & SHAKES', '#b8261f', 8, NEON, True)
    d = pincel(f)
    for x in (318, 416):
        caja(d, x, 127, x + 1, 130, '#4a5a58')
    caja(d, 298, 138, 436, SUELO, '#8c8a78')
    for y in range(180, SUELO, 4):                                               # zocalo de azulejo
        linea(d, 298, y, 436, y, '#6d6f64')
        for x in range(298 + y // 4 % 2 * 4, 436, 8):
            linea(d, x, y, x, y + 3, '#6d6f64')
    caja(d, 430, 141, 436, SUELO, '#6a6c60')
    caja(d, 292, 128, 442, 134, '#c4412f')
    caja(d, 292, 128, 442, 129, '#ef7a55')
    caja(d, 302, 143, 400, 180, '#4a4a44')
    caja(d, 304, 145, 398, 178, '#ffd98a', VENTANA)
    caja(d, 304, 145, 398, 149, '#ffeab4', VENTANA)
    for x, nombre in ((312, '#c4412f'), (328, '#5fa04a'), (344, '#d08a3c'), (360, '#c4412f')):    # la carta, sobre la barra
        caja(d, x, 151, x + 12, 158, '#4a3a34')
        linea(d, x + 2, 153, x + 9, 153, nombre)
        linea(d, x + 2, 155, x + 7, 155, '#e9dfc0')
    caja(d, 304, 168, 398, 178, '#b57a3e')
    caja(d, 304, 167, 398, 168, '#fff0c8')
    for x in range(310, 398, 13):                                                # taburetes, uno por el suelo
        if x == 349:
            caja(d, x - 2, 175, x + 7, 176, '#4a3a34')
            continue
        caja(d, x, 170, x + 5, 171, '#c4412f')
        linea(d, x + 2, 172, x + 2, 178, '#4a3a34')
    for x in (322, 351, 380):                                                    # lamparas
        linea(d, x, 145, x, 148, '#4a4a44')
        poli(d, [(x - 4, 151), (x + 4, 151), (x + 1, 148), (x - 1, 148)], '#c4412f')
    for x in (327, 351, 375):
        linea(d, x, 143, x, 180, '#4a4a44', 2)
    for x in (308, 332, 380):
        linea(d, x, 164, x + 8, 150, '#fff8e0')
    for a, b in (((388, 160), (381, 154)), ((388, 160), (396, 155)), ((388, 160), (384, 169)), ((388, 160), (397, 167))):
        linea(d, *a, *b, '#fffbe8')
    caja(d, 404, 146, 426, SUELO, '#233036')
    caja(d, 407, 149, 423, 176, '#ffe7a6', VENTANA)
    caja(d, 407, 178, 423, 192, '#33454a')
    caja(d, 420, 172, 421, 182, '#e9dfc0')
    caja(d, 410, 152, 420, 158, '#c4412f')
    texto(f, 415, 150, 'IN', '#fff0c8', 8, 255, True)
    d = pincel(f)
    for i, x in enumerate(range(292, 442, 10)):                                  # el toldo tapa por delante
        col = '#e9dfc0' if i % 2 else '#c4412f'
        poli(d, [(x, 134), (x + 9, 134), (x + 9, 141), (x, 141)], col)
        d.ellipse((x, 138, x + 9, 144), fill=(*rgb(mezcla(col, '#2a1a20', .12)), 255))
    caja(d, 396, 104, 418, 111, '#6d7f7c')                                       # aire acondicionado
    caja(d, 396, 104, 418, 104, '#a8c0b4')


def el_metro():
    """La estacion de No Mercy: azulejos, arcos con luz de la calle, anuncios y el anden (el tren lo mueve la aplicacion)."""
    c = Image.new('RGBA', (ANCHO, ALTO), (*rgb('#20283a'), 255))
    d = pincel(c)
    caja(d, 0, 0, ANCHO, 40, '#171c2c')
    for x in range(-20, ANCHO, 60):                      # vigas
        poli(d, [(x, 0), (x + 12, 0), (x + 20, 40), (x + 8, 40)], '#222a3e')
        linea(d, x + 12, 0, x + 20, 40, '#33405a')
        for y in range(4, 40, 8):
            caja(d, x + 5 + y * .2, y, x + 6 + y * .2, y + 1, '#3d4a66')
    r = random.Random(31)
    for n, x in enumerate(range(18, ANCHO, 74)):          # ventanales en arco, con la ciudad al otro lado
        d.pieslice((x, 6, x + 46, 52), 180, 360, fill=(*rgb('#5fa6a4'), 255))
        caja(d, x, 29, x + 46, 38, '#5fa6a4')
        for k in range(x + 2, x + 45, 7):
            h = r.randint(3, 11)
            caja(d, k, 38 - h, k + r.randint(3, 6), 38, '#3f7a80')
            if r.random() < .6:
                caja(d, k + 2, 38 - h + 2, k + 2, 38 - h + 2, '#ffe39a')
        if n % 3 == 1:                                    # un cristal roto
            poli(d, [(x + 13, 26), (x + 21, 25), (x + 22, 33), (x + 16, 36), (x + 12, 31)], '#0f1322')
            linea(d, x + 13, 26, x + 8, 29, '#bfe6e0')
            linea(d, x + 21, 25, x + 22, 20, '#bfe6e0')
        d.arc((x, 6, x + 46, 52), 180, 360, fill=(*rgb('#0f1322'), 255), width=2)
        for k in (11, 23, 35):
            linea(d, x + k, 6 + round(23 - math.sqrt(max(0, 23 ** 2 - (k - 23) ** 2))), x + k, 38, '#0f1322')
        linea(d, x, 24, x + 46, 24, '#0f1322')
        linea(d, x + 6, 13, x + 13, 9, '#a8d8d0')
    caja(d, 0, 40, ANCHO, 44, '#4b5c74')
    caja(d, 0, 40, ANCHO, 40, '#7d90a8')
    caja(d, 0, 45, ANCHO, 46, '#10141f')
    muro, junta = '#5d7480', '#4a5e6c'
    caja(d, 0, 47, ANCHO, 176, muro)                       # azulejo
    for y in range(47, 176, 6):
        linea(d, 0, y, ANCHO, y, junta)
        for x in range((y // 6 % 2) * 5, ANCHO, 10):
            linea(d, x, y, x, y + 5, junta)
            if r.random() < .05:
                caja(d, x + 1, y + 1, x + 9, y + 5, r.choice(('#6b8590', '#536a76')))
            elif r.random() < .018:                       # azulejos caidos
                caja(d, x + 1, y + 1, x + 9, y + 5, '#33404e')
                caja(d, x + 1, y + 1, x + 9, y + 1, '#232d3a')
    caja(d, 0, 62, ANCHO, 76, '#2c6d78')
    caja(d, 0, 62, ANCHO, 63, '#8fd0c4')
    caja(d, 0, 75, ANCHO, 76, '#1d4a56')
    for x in range(0, ANCHO, 12):
        caja(d, x, 68, x + 2, 70, '#3f8a92')
    for x in (102, 244, 383):
        caja(d, x, 64, x + 62, 74, '#e9efe6')
        caja(d, x, 74, x + 62, 74, '#9fb0ac')
        texto(c, x + 31, 63, 'MERCY ST', '#1d3a48', 8, 255, True)
    m = ruido(34, 26, 3) > .64                              # humedad y mugre
    y, x = np.arange(ALTO)[:, None], np.arange(ANCHO)[None, :]
    pintar(c, m & (y > 78) & (y < 176) & (trama() > .35), '#46586a')
    d = pincel(c)
    for x in range(8, ANCHO, 23):                         # chorreones bajo la franja
        linea(d, x + r.randint(0, 9), 77, x + r.randint(0, 9), 77 + r.randint(4, 20), '#4a5c68')
    linea(d, 0, 84, ANCHO, 84, '#33404e', 2)               # los cables de la senalizacion
    linea(d, 0, 83, ANCHO, 83, '#7d90a0')
    for x in range(20, ANCHO, 46):
        caja(d, x, 82, x + 2, 86, '#2a3542')
    for n, (x, t1, t2, col, tinta) in enumerate(((79, 'EVAC', 'NOW', '#e6b43c', '#2a1c20'), (140, 'WASH', 'HANDS', '#cfe3df', '#285a6a'), (222, 'CEDA', 'INFO', '#d95a3f', '#fff0d8'),
                                                 (284, 'CURFEW', '9 PM', '#e6b43c', '#2a1c20'), (364, 'SAFE', 'ROOM', '#c43a4a', '#ffffff'), (424, 'MISS', 'YOU', '#cfe3df', '#7a3a4a'))):
        caja(d, x - 1, 91, x + 47, 138, '#1d2534')
        caja(d, x, 92, x + 46, 136, col)
        caja(d, x, 92, x + 46, 92, mezcla(col, '#ffffff', .4))
        texto(c, x + 23, 96, t1, tinta, 8, 255, True)
        texto(c, x + 23, 106, t2, tinta, 8, 255, True)
        for yy, an in ((119, 34), (124, 26), (129, 30)):
            caja(d, x + 6, yy, x + 6 + an, yy + 1, mezcla(tinta, col, .35))
        poli(d, [(x + 47, 136), (x + 36, 136), (x + 47, 126)], muro)
        poli(d, [(x + 36, 136), (x + 47, 126), (x + 38, 127)], mezcla(col, '#ffffff', .35))
        if n in (1, 4):                                   # arrancado por un lado
            poli(d, [(x, 116), (x + 9, 120), (x + 6, 127), (x + 13, 136), (x, 136)], '#4a5e6c')
    caja(d, 0, 140, ANCHO, 176, '#33414f')
    for x in range(0, ANCHO, 30):                         # hormigon con nichos y manchas
        linea(d, x, 140, x, 176, '#28343f')
    linea(d, 0, 140, ANCHO, 140, '#5a6c7c')
    pintar(c, (ruido(22, 12, 12) > .6) & (y > 141) & (y < 176) & (trama() > .3), '#28343f')
    caja(d, 0, 176, ANCHO, SUELO, '#0e121c')                 # foso de las vias
    linea(d, 0, 184, ANCHO, 184, '#6d7a8c')
    linea(d, 0, 185, ANCHO, 185, '#2a3342')
    linea(d, 0, 191, ANCHO, 191, '#8c9ab0')
    for x in range(0, ANCHO, 11):
        caja(d, x, 187, x + 5, 189, '#2a2430')
    for _ in range(60):                                   # basura entre las vias
        x, yy = r.randint(0, ANCHO), r.randint(186, 194)
        caja(d, x, yy, x + r.randint(0, 2), yy, r.choice(('#4a4450', '#8c8478', '#b0563c', '#c9c2a4')))

    f = capa()                                              # delante del tren: columnas
    d = pincel(f)
    for x in (54, 196, 338, 474):
        caja(d, x, 40, x + 15, SUELO, '#2a4e5c')
        caja(d, x, 40, x + 4, SUELO, '#4f8a8f')
        caja(d, x, 40, x, SUELO, '#8fc8c0')
        caja(d, x + 12, 40, x + 15, SUELO, '#1a3340')
        caja(d, x - 3, 40, x + 18, 47, '#3a6a76')
        caja(d, x - 3, 40, x + 18, 40, '#7ab0b0')
        caja(d, x - 3, 47, x + 18, 48, '#142530')
        for y in range(56, SUELO, 14):
            caja(d, x + 6, y, x + 7, y + 1, '#1a3340')
        for y0, h in ((92, 9), (150, 14), (124, 6)):        # pintura saltada
            caja(d, x + 8, y0 + x % 7, x + 10, y0 + h, '#7a5044')
        caja(d, x + 1, 100, x + 13, 112, '#e9efe6')
        texto(f, x + 8, 100, str(1 + (54, 196, 338, 474).index(x)), '#1d3a48', 8, 255, True)
        d = pincel(f)
        caja(d, x - 2, SUELO - 6, x + 17, SUELO, '#1a3340')
        caja(d, x - 2, SUELO - 6, x + 17, SUELO - 6, '#4f8a8f')
    for x in (100, 246, 392):                                # lamparas del anden
        linea(d, x + 16, 40, x + 16, 52, '#10141f')
        poli(d, [(x, 57), (x + 32, 57), (x + 26, 52), (x + 6, 52)], '#3a4a5c')
        linea(d, x + 6, 52, x + 26, 52, '#6d8094')
        caja(d, x + 3, 58, x + 29, 59, '#f4ffd8', NEON)

    g = capa()
    suelo(g, '#3f4c5c', '#516174', '#2c3646', '#e6b43c', 14)
    d = pincel(g)
    caja(d, 0, SUELO, ANCHO, SUELO + 1, '#f0c23c')
    caja(d, 0, SUELO + 2, ANCHO, SUELO + 6, '#c79a2c')
    for x in range(0, ANCHO, 6):
        caja(d, x, SUELO + 3, x + 2, SUELO + 4, '#f0d47a')
    for x, w in ((70, 14), (228, 9), (352, 18), (440, 8)):  # la franja, gastada
        caja(d, x, SUELO + 2, x + w, SUELO + 5, '#8a7440')
    caja(d, 0, SUELO + 7, ANCHO, SUELO + 7, '#1d2432')
    for i, y in enumerate((212, 226, 246)):
        linea(d, 0, y, ANCHO, y, '#323e4e')
    for k in range(-14, 15):
        linea(d, 240 + k * 26, SUELO + 8, 240 + k * 52, ALTO, '#323e4e')
    for x in (112, 372):                                      # bancas y bote, detras de la franja
        caja(d, x + 2, 224, x + 46, 225, '#242e3c')
        for y in (204, 207, 210):
            caja(d, x, y, x + 48, y + 1, '#8a5a3c')
            linea(d, x, y, x + 48, y, '#c98a55')
        for k in (4, 24, 42):
            caja(d, x + k, 203, x + k + 1, 223, '#1a2230')
            linea(d, x + k, 212, x + k + 4, 212, '#1a2230')
        caja(d, x - 1, 212, x + 49, 214, '#a56e48')
        linea(d, x - 1, 212, x + 49, 212, '#dba066')
    caja(d, 294, 224, 314, 225, '#242e3c')
    caja(d, 296, 205, 310, 224, '#2f5a4a')
    caja(d, 294, 202, 312, 205, '#5a9478')
    caja(d, 296, 206, 298, 224, '#4a8068')
    for x, y, t in ((299, 200, '#e9efe6'), (304, 199, '#c43a4a'), (308, 201, '#e6b43c')):
        caja(d, x, y, x + 3, 203, t)
    for x, y, an in ((180, 206, 9), (214, 214, 7), (330, 209, 8), (60, 211, 8), (450, 207, 7)):     # periodicos y maletas
        poli(d, [(x, y), (x + an, y - 1), (x + an + 1, y + 2), (x + 1, y + 3)], '#c9d2cc')
        linea(d, x + 2, y + 1, x + an - 1, y, '#7d8a90')
    caja(d, 232, 200, 246, 209, '#7a3a44')
    caja(d, 232, 200, 246, 200, '#b8606a')
    linea(d, 236, 198, 242, 198, '#2a1c28')
    caja(d, 232, 204, 246, 204, '#4a2230')
    for x in (116, 262, 408):
        halo(g, x, 208, 58, '#cfe8c8', .34, .3)
    return dict(cielo=c, fondo=f, frente=g)


def dead_air():
    """El aeropuerto en llamas: cielo naranja, la torre de control, el avion partido y la pista encendida."""
    c = cielo([(0, '#1a0d1c'), (38, '#3d1626'), (76, '#7d2a26'), (108, '#c94f26'), (138, '#f58a30'), (164, '#ffc65c'), (184, '#ffe79a')])
    nubes(c, 84, 160, .44, '#b8482a', '#ffc060', 57, 120, 6)
    silueta(c, lomas(176, 22, 54, 3), '#8a3830')
    ciudad(c, SUELO, 44, '#6a2a34', ['#ffd070'], 21, (12, 26), .08)
    d = pincel(c)

    n = capa()
    nubes(n, -40, 92, .56, '#221020', '#8a3426', 53, 120, 16, '#170a19', True)
    nubes(n, 62, 132, .45, '#7d2c24', '#ff9a40', 77, 120, 8, None, True)

    f = capa()
    terminal(f)
    d = pincel(f)
    # Hangar, con la puerta a medio abrir
    d.pieslice((388, 112, 500, 232), 180, 360, fill=(*rgb('#4d2632'), 255))
    for k in range(1, 6):
        d.arc((388 + k * 9, 112 + k * 2, 500 - k * 9, 232), 180, 360, fill=(*rgb('#5f303a'), 255))
    d.arc((388, 112, 500, 232), 180, 360, fill=(*rgb('#c4603c'), 255), width=2)
    caja(d, 402, 150, 480, SUELO, '#6a3438')
    caja(d, 404, 152, 480, SUELO, '#ff9f48', VENTANA)
    for x in range(404, 480, 13):
        if x in (430, 443):
            continue
        caja(d, x, 152, x + 12, SUELO, '#2a1424')
        for y in range(156, SUELO, 6):
            linea(d, x + 1, y, x + 11, y, '#3a1c2a')
        linea(d, x, 152, x, SUELO, '#4d2632')
    linea(d, 410, 124, 410, 104, '#2a1424')                     # manga de viento
    poli(d, [(411, 104), (424, 107), (424, 110), (411, 110)], '#e4683c')
    caja(d, 415, 105, 417, 110, '#ffe0c0')
    # Torre de control
    poli(d, [(148, SUELO), (156, 84), (172, 84), (180, SUELO)], '#54293a')
    poli(d, [(148, SUELO), (156, 84), (160, 84), (155, SUELO)], '#a14f40')
    poli(d, [(174, SUELO), (169, 84), (172, 84), (180, SUELO)], '#3a1c2c')
    for y in range(92, SUELO, 10):
        linea(d, 157 - (y - 84) * .07, y, 171 + (y - 84) * .07, y, '#452132')
    for k, y in enumerate(range(96, SUELO - 4, 14)):
        caja(d, 162, y, 165, y + 4, '#ffcf6b' if k % 2 else '#2a1424', VENTANA if k % 2 else 255)
    poli(d, [(142, 66), (186, 66), (178, 84), (150, 84)], '#2a1424')
    poli(d, [(145, 68), (183, 68), (177, 80), (152, 80)], '#ffd98a', VENTANA)
    for x in (153, 164, 174):
        linea(d, x, 68, x, 80, '#2a1424')
    for a, b in (((169, 73), (166, 68)), ((169, 73), (173, 70)), ((169, 73), (167, 79)), ((169, 73), (173, 78))):
        linea(d, *a, *b, '#fff6d8')
    caja(d, 144, 84, 184, 86, '#8f4238')
    linea(d, 144, 81, 184, 81, '#3a1c2c')
    for x in range(144, 185, 5):
        linea(d, x, 81, x, 84, '#3a1c2c')
    caja(d, 140, 62, 188, 66, '#8f4238')
    caja(d, 140, 62, 188, 62, '#e08050')
    caja(d, 150, 56, 178, 62, '#54293a')
    caja(d, 150, 56, 178, 56, '#a14f40')
    linea(d, 164, 38, 164, 56, '#2a1424')
    linea(d, 156, 46, 156, 56, '#2a1424')
    linea(d, 161, 44, 167, 44, '#2a1424')
    d.pieslice((168, 48, 178, 58), 150, 330, fill=(*rgb('#8f4238'), 255))
    caja(d, 164, 36, 164, 37, '#ff4d3a', BOMBILLA)

    g = capa()
    carretera(g, '#4a2a36', '#5f3840', '#331c2a', '#ff9a48', '#c98a5a', 44)
    avion_partido(g)
    d = pincel(g)
    r = random.Random(3)
    for _ in range(34):                                        # restos
        x, y = r.randint(182, 452), r.randint(SUELO + 3, SUELO + 13)
        poli(d, [(x, y), (x + r.randint(2, 6), y - r.randint(1, 4)), (x + r.randint(4, 9), y + 1)], r.choice(('#9aa3b4', '#2f1c28', '#c9ced6', '#6d3a3c')))
    for x in range(10, ANCHO, 47):                              # luces de pista
        caja(d, x, SUELO + 12, x + 3, SUELO + 14, '#2a1420')
        caja(d, x + 1, SUELO + 10, x + 2, SUELO + 11, '#9fe8ff', BOMBILLA)
    caja(d, 96, 176, 128, SUELO + 3, '#d9a62c')                  # tractor de equipajes y su remolque, con maletas por el suelo
    caja(d, 96, 176, 128, 177, '#ffd76b')
    caja(d, 100, 180, 112, 188, '#2a1424')
    caja(d, 116, 182, 126, 183, '#7a5418')
    caja(d, 116, 186, 126, 187, '#7a5418')
    linea(d, 128, 194, 132, 194, '#2a1424', 2)
    caja(d, 132, 188, 172, SUELO + 2, '#7a5a3a')
    linea(d, 132, 188, 172, 188, '#c08a54')
    for x, y, w, h, col in ((134, 177, 11, 10, '#4a6a9a'), (147, 180, 10, 7, '#a33a4a'), (159, 176, 11, 11, '#5a7a4a'), (176, 197, 11, 7, '#a33a4a'), (74, 198, 12, 7, '#4a6a9a'), (62, 201, 9, 6, '#c08a54')):
        caja(d, x, y, x + w, y + h, col)
        caja(d, x, y, x + w, y, mezcla(col, '#ffffff', .35))
        linea(d, x + w // 2 - 2, y - 1, x + w // 2 + 2, y - 1, '#2a1424')
        linea(d, x + 3, y + 1, x + 3, y + h, mezcla(col, '#1a0d18', .4))
    for x in (102, 122, 138, 166):
        d.ellipse((x - 3, SUELO - 1, x + 3, SUELO + 5), fill=(*rgb('#1a0d18'), 255))
        caja(d, x, SUELO + 1, x, SUELO + 2, '#9aa3b4')
    halo(g, 300, 204, 150, '#ff9a48', .45, .28)
    return dict(cielo=c, nubes=n, fondo=f, frente=g)


def terminal(f):
    """La terminal: rotulo sobre el tejado con su armazon, el ventanal de espera y las puertas."""
    d = pincel(f)
    for x in range(26, 104, 12):                                # armazon del rotulo
        linea(d, x, 127, x, 144, '#2a1424')
        linea(d, x, 144, x + 12, 132, '#2a1424')
    caja(d, 20, 122, 104, 135, '#2a1424')
    caja(d, 20, 122, 104, 122, '#c4603c')
    texto(f, 63, 123, 'METRO INTL', '#ffe0a0', 8, NEON, True)
    d = pincel(f)
    caja(d, 0, 146, 128, SUELO, '#43202f')
    caja(d, 0, 143, 132, 147, '#8f4238')
    caja(d, 0, 143, 132, 143, '#e08050')
    caja(d, 0, 150, 125, 169, '#2a1424')
    caja(d, 1, 151, 124, 168, '#ffb84c', VENTANA)
    for x in range(1, 126, 2):
        caja(d, x, 152 + x // 2 % 2, x, 152 + x // 2 % 2, '#ffd890', VENTANA)
    for x in range(8, 124, 22):                                 # los asientos de la sala
        caja(d, x, 165, x + 12, 168, '#8a4438')
        for k in range(x, x + 13, 4):
            caja(d, k, 162, k + 2, 165, '#8a4438')
    for x in range(0, 126, 14):
        linea(d, x, 151, x, 168, '#2a1424')
    for x, y in ((49, 158), (92, 160)):                          # cristales rotos
        poli(d, [(x - 5, y - 3), (x, y - 6), (x + 6, y - 2), (x + 4, y + 5), (x - 3, y + 4)], '#5a2430')
        linea(d, x - 5, y - 3, x - 9, y - 6, '#fff0c8')
        linea(d, x + 6, y - 2, x + 10, y - 4, '#fff0c8')
        linea(d, x + 4, y + 5, x + 7, y + 8, '#fff0c8')
    caja(d, 0, 170, 128, 172, '#6a3438')
    for i, x in enumerate(range(6, 118, 28)):                    # puertas de abajo
        caja(d, x, 176, x + 19, SUELO, '#2a1424')
        if i == 2:
            caja(d, x + 1, 186, x + 18, SUELO, '#1a0c18')
            caja(d, x + 1, 177, x + 18, 185, '#5f303a')
        else:
            caja(d, x + 1, 177, x + 18, SUELO, '#5f303a')
        for y in range(180, 186 if i == 2 else SUELO, 4):
            linea(d, x + 1, y, x + 18, y, '#43202f')
    caja(d, 126, 156, 146, 168, '#6a3438')                       # la pasarela de embarque, cortada
    caja(d, 126, 156, 146, 157, '#c4603c')
    for x in range(129, 146, 4):
        linea(d, x, 158, x, 168, '#4d2632')
    poli(d, [(146, 156), (151, 158), (148, 162), (152, 165), (146, 168)], '#2a1424')
    caja(d, 136, 168, 138, SUELO, '#4d2632')


def avion_partido(im):
    """El avion estrellado: el morro clavado en la pista, y detras el resto del tubo con el ala y la cola."""
    d = pincel(im)
    luz, medio, bajo, rojo, ventana = '#f4f6f8', '#c9ced6', '#7d8498', '#c4412f', '#26304a'

    def tubo(x0, x1, arriba, abajo):
        """Un trozo de fuselaje por columnas; `arriba` y `abajo` dicen donde empieza y acaba cada una."""
        for x in range(x0, x1 + 1):
            a, b = arriba(x), abajo(x)
            for y in range(round(a), round(b) + 1):
                u = (y - a) / max(1, b - a)
                tono = mezcla(luz, medio, u * 2) if u < .5 else mezcla(medio, bajo, (u - .5) * 2)
                if .5 < u < .56:
                    tono = rojo
                caja(d, x, y, x, y, tono)

    base = SUELO + 6
    d.ellipse((204, base - 3, 470, base + 5), fill=(*rgb('#2a1622'), 255))          # sombra y hollin
    # La cola: deriva y estabilizador del otro lado
    poli(d, [(420, 166), (447, 108), (463, 108), (462, 166)], luz)
    poli(d, [(436, 131), (447, 108), (463, 108), (463, 131)], rojo)
    poli(d, [(457, 108), (463, 108), (462, 166), (456, 166)], '#aab2c2')
    linea(d, 420, 166, 447, 108, '#ffffff')
    for y in (140, 150):
        linea(d, 432, y, 456, y, '#c9ced6')
    # Trozo de atras
    tubo(314, 472, lambda x: 158 + max(0, (x - 430) / 42) ** 2 * 6, lambda x: base - max(0, (x - 396) / 76) ** 1.6 * 32)
    for x in range(330, 446, 8):
        caja(d, x, 169, x + 2, 173, ventana)
        caja(d, x, 169, x + 2, 169, '#5a6a8c')
    for x in (352, 384, 416):
        linea(d, x, 160, x, 198, '#aab2c2')
    caja(d, 424, 166, 432, 184, '#aab2c2')
    caja(d, 425, 167, 431, 183, luz)
    poli(d, [(438, 170), (456, 166), (478, 172), (462, 175)], medio)                 # estabilizador de este lado
    linea(d, 438, 170, 456, 166, luz)
    # Trozo de delante, con el morro hundido
    tubo(206, 288, lambda x: 160 + max(0, (232 - x) / 26) ** 2.1 * 24, lambda x: base - max(0, (226 - x) / 20) ** 2 * 7)
    poli(d, [(212, 176), (220, 168), (230, 164), (232, 172), (218, 177)], ventana)
    linea(d, 222, 167, 221, 176, luz)
    linea(d, 214, 175, 220, 169, '#8fa0c8')
    for x in (252, 260, 268, 276):
        caja(d, x, 170, x + 2, 174, ventana)
        caja(d, x, 170, x + 2, 170, '#5a6a8c')
    caja(d, 238, 166, 246, 186, '#1a0d18')                                          # la puerta, abierta, y la rampa de evacuacion
    linea(d, 238, 166, 238, 186, luz)
    poli(d, [(238, 185), (246, 185), (228, 206), (216, 206)], '#f0b83a')
    linea(d, 238, 185, 216, 206, '#ffe28a')
    linea(d, 246, 185, 228, 206, '#a87a20')
    # El corte: dentro oscuro, asientos y chapas dobladas
    poli(d, [(288, 161), (296, 165), (291, 172), (299, 180), (293, 189), (298, 197), (288, 202)], '#1a0d18')
    poli(d, [(314, 159), (305, 163), (311, 171), (303, 180), (310, 188), (304, 198), (314, 202)], '#1a0d18')
    for x, y in ((290, 184), (307, 186), (307, 176)):
        caja(d, x, y, x + 4, y + 6, '#7a3a48')
    for a, b in (((288, 160), (297, 156)), ((314, 158), (306, 152)), ((290, 202), (300, 204)), ((312, 203), (302, 201))):
        linea(d, *a, *b, medio, 2)
    r = random.Random(12)
    for _ in range(70):                                                             # hollin alrededor del corte
        x = r.choice((286, 316)) + r.gauss(0, 7)
        y = r.uniform(161, 200)
        if not 288 < x < 314:
            caja(d, x, y, x + r.randint(0, 2), y, '#4a4454')
    # El ala, apoyada en el suelo, y el motor que salio rodando
    poli(d, [(334, 188), (384, 186), (432, 208), (404, 212)], '#8a93a6')
    linea(d, 334, 188, 384, 186, luz)
    linea(d, 334, 188, 404, 212, '#dfe4ea')
    linea(d, 360, 188, 416, 210, '#6d7690')
    d.ellipse((182, 189, 202, 207), fill=(*rgb('#9aa3b4'), 255))
    d.ellipse((182, 189, 194, 207), fill=(*rgb('#3a3448'), 255))
    d.ellipse((184, 192, 192, 204), fill=(*rgb('#1a0d18'), 255))
    for a in range(0, 360, 45):
        linea(d, 188, 198, 188 + 4 * math.cos(math.radians(a)), 198 + 5 * math.sin(math.radians(a)), '#6d7690')


def dead_center():
    """El atrio del Liberty Mall, ya abandonado: tragaluz roto, tiendas saqueadas y el auto de carreras en su tarima."""
    c = Image.new('RGBA', (ANCHO, ALTO), (*rgb('#e8c79a'), 255))
    d = pincel(c)
    caja(d, 0, 0, ANCHO, 64, '#5a4a66')
    for x in range(-60, ANCHO + 60, 30):                                         # vigas del techo
        linea(d, x, 52, 240 + (x - 240) * .62, 0, '#4d3e5a')
    poli(d, [(96, 0), (384, 0), (352, 52), (128, 52)], '#ffe9b8')                # tragaluz
    poli(d, [(110, 0), (370, 0), (340, 46), (140, 46)], '#9ed0e6')
    nub = capa()
    pintar(nub, (ruido(60, 12, 4, 3) > .55), '#e4f4f4')
    m = np.zeros((ALTO, ANCHO), bool)
    for y in range(0, 46):
        m[y, 110 + round(y * .65):370 - round(y * .65)] = True
    pintar(c, m & hecha(nub), '#e4f4f4')
    xx, yy = malla()
    pintar(c, m & ((xx + yy * 2) % 52 < 7) & (trama() > .5), '#ffffff')          # reflejos del cristal
    d = pincel(c)
    for k in range(-5, 6):
        linea(d, 240 + k * 26, 0, 240 + k * 20, 48, '#6d5a70', 2)
    for y in (14, 31, 47):
        linea(d, 110 + y * .65, y, 370 - y * .65, y, '#6d5a70', 2)
    for hueco in ([(268, 17), (277, 16), (283, 20), (281, 29), (272, 30), (265, 26)], [(196, 33), (204, 34), (210, 40), (203, 45), (195, 42)]):
        poli(d, hueco, '#cfeaf4')                                                # por aqui entran las palomas
        for a, b in zip(hueco, hueco[1:] + hueco[:1]):
            linea(d, *a, *b, '#ffffff')
        x, y = hueco[0]
        linea(d, x, y, x - 7, y - 3, '#ffffff')
        linea(d, *hueco[2], hueco[2][0] + 6, hueco[2][1] - 4, '#ffffff')
    caja(d, 0, 52, ANCHO, 60, '#8a7088')
    caja(d, 0, 52, ANCHO, 52, '#b498ac')
    caja(d, 0, 60, ANCHO, 62, '#3f3350')

    f = capa()                                                                   # paredes y tiendas; detras del tragaluz no hay nada
    d = pincel(f)
    caja(d, 0, 62, ANCHO, 118, '#d9ac84')
    for x, nombre, col in ((4, 'SHOES', '#d6455a'), (86, 'GUN SHOP', '#3b6fb0'), (314, 'CINEMA', '#e0a030'), (398, 'TOYS', '#4aa06a')):
        tienda(f, x, 66, 72, 51, nombre, col)
    d = pincel(f)
    caja(d, 164, 64, 306, 117, '#f0d2a4')
    caja(d, 164, 64, 306, 65, '#ffe9c4')
    for x in (164, 302):
        caja(d, x, 62, x + 5, 118, '#b98a70')
        caja(d, x, 62, x, 118, '#e2b896')
    caja(d, 170, 108, 301, 117, '#dcb88c')
    texto(f, 237, 69, 'LIBERTY', '#b08a78', 16, 255, True)                       # sombra de las letras en la pared
    texto(f, 236, 68, 'LIBERTY', '#2f5fa8', 16, NEON, True)
    texto(f, 237, 87, 'MALL', '#b08a78', 16, 255, True)
    texto(f, 236, 86, 'MALL', '#c8394a', 16, NEON, True)
    for x, y in ((178, 76), (294, 76), (188, 96), (284, 96)):
        poli(d, [(x, y - 4), (x + 1, y - 1), (x + 4, y - 1), (x + 2, y + 1), (x + 3, y + 4), (x, y + 2), (x - 3, y + 4), (x - 2, y + 1), (x - 4, y - 1), (x - 1, y - 1)], '#c8394a')
    r = random.Random(8)
    for _ in range(16):                                                          # grietas y manchas de humedad
        x, y = r.randint(170, 300), r.randint(66, 114)
        linea(d, x, y, x + r.randint(-3, 3), y + r.randint(2, 5), '#d8b48c')
    caja(d, 0, 118, ANCHO, 127, '#8a6474')                                       # forjado
    caja(d, 0, 118, ANCHO, 119, '#ffe2b0')
    caja(d, 0, 126, ANCHO, 127, '#5f4458')
    caja(d, 0, 128, ANCHO, SUELO, '#9c7068')                                     # planta baja
    caja(d, 0, 128, ANCHO, 131, '#7a5660')
    for x, nombre, col in ((0, 'BOOKS', '#8a4aa0'), (96, 'PIZZA', '#d6553a'), (312, 'MUSIC', '#2f8a9a'), (402, 'SPORTS', '#d08a2c')):
        tienda(f, x, 132, 76, SUELO - 132, nombre, col)
    d = pincel(f)
    caja(d, 178, 134, 302, SUELO, '#8a6064')                                     # al fondo, el pasillo que sigue
    poli(d, [(196, 140), (284, 140), (276, 146), (204, 146)], '#6d4a58')
    caja(d, 204, 146, 276, SUELO, '#4d3548')
    for k, x in enumerate((212, 232, 252)):
        caja(d, x, 160, x + 13, SUELO, '#3a2638')
        caja(d, x + 1, 162, x + 12, SUELO, '#c98a5a' if k == 1 else '#5a3c4c')
        linea(d, x + 6, 162, x + 6, SUELO, '#3a2638')
    texto(f, 240, 148, 'EXIT', '#8dff9a', 8, NEON, True)

    g = capa()
    d = pincel(g)
    for x in range(0, ANCHO, 6):                                                # barandal de cristal
        linea(d, x, 107, x, 118, '#6a4a60')
    caja(d, 0, 105, ANCHO, 106, '#fff0c8')
    linea(d, 0, 107, ANCHO, 107, '#8a6474')
    for x in (150, 304):                                                        # estandartes; al de la derecha le falta una esquina
        roto = x == 304
        largo = 40 if roto else 52
        caja(d, x, 50, x + 17, 50 + largo, '#c8394a')
        caja(d, x, 50, x + 2, 50 + largo, '#e8707a')
        caja(d, x + 16, 50, x + 17, 50 + largo, '#96283a')
        if roto:
            poli(d, [(x, 90), (x + 17, 90), (x + 17, 93), (x + 12, 97), (x + 9, 94), (x + 4, 101), (x, 99)], '#c8394a')
        else:
            poli(d, [(x, 102), (x + 17, 102), (x + 17, 110), (x + 9, 104), (x, 110)], '#c8394a')
        caja(d, x - 2, 49, x + 19, 50, '#d9b04a')
        for k, letra in enumerate('SAL' if roto else 'SALE'):
            texto(g, x + 10, 53 + k * 11, letra, '#fff6e0', 8, 255, True)
    for x in (72, 392):                                                         # columnas
        caja(d, x, 56, x + 15, SUELO, '#c99a7c')
        caja(d, x, 56, x + 4, SUELO, '#f4d2a4')
        caja(d, x + 12, 56, x + 15, SUELO, '#8f6664')
        for y in (62, 128):
            caja(d, x - 2, y, x + 17, y + 3, '#e2b48c')
            caja(d, x - 2, y + 4, x + 17, y + 4, '#8f6664')
        caja(d, x - 3, 118, x + 18, 127, '#a87a70')
        caja(d, x - 3, 118, x + 18, 118, '#ffe2b0')
        caja(d, x - 2, SUELO - 6, x + 17, SUELO, '#8f6664')
        caja(d, x + 3, 150, x + 12, 162, '#fff6e0')                             # carteles de aviso pegados
        caja(d, x + 3, 150, x + 12, 152, '#c8394a')
        for y in (155, 157, 159):
            linea(d, x + 5, y, x + 10, y, '#9c8a86')
    # Escaleras electricas (los peldanos los mueve la aplicacion)
    for signo, x in ((1, 104), (-1, 375)):
        poli(d, [(x, SUELO), (x + signo * 22, SUELO), (x + signo * 82, 128), (x + signo * 82, 119), (x + signo * 70, 119)], '#6a5876')
        poli(d, [(x + signo * 6, SUELO), (x + signo * 22, SUELO), (x + signo * 82, 128), (x + signo * 82, 123)], '#4a3a50')
        linea(d, x + signo * 22, SUELO, x + signo * 82, 128, '#8d7898')
        linea(d, x - signo * 4, SUELO - 12, x + signo * 66, 106, '#2a2036', 3)
        linea(d, x - signo * 4, SUELO - 14, x + signo * 66, 104, '#c9b8cc')
        for k in range(0, 66, 9):
            linea(d, x + signo * k, SUELO - 14 - k * 1.28, x + signo * k, SUELO - 1 - k * 1.1, '#8a7a94')
    suelo(g, '#96706c', '#a27a74', '#745660', '#ffe2b0', 15)
    d = pincel(g)
    for k in range(-16, 17):
        linea(d, 240 + k * 26, SUELO + 1, 240 + k * 50, ALTO, '#7f5f64')
    for y in (204, 215, 230, 250):
        linea(d, 0, y, ANCHO, y, '#7f5f64')
    # La lona del evento, detras del coche: turquesa y bandera a cuadros
    for x in (180, 298):
        caja(d, x, 134, x + 2, 190, '#d9b04a')
        caja(d, x, 134, x, 190, '#ffe08a')
    caja(d, 183, 137, 297, 158, '#1f8f92')
    caja(d, 183, 137, 297, 138, '#63cfc8')
    for i in range(4):
        for j in range(5):
            for x in (183, 281):
                caja(d, x + i * 4, 137 + j * 4 + (j > 4), x + i * 4 + 3, 140 + j * 4, '#f4f0e4' if (i + j) % 2 else '#231c30')
    caja(d, 183, 157, 297, 158, '#156468')
    texto(g, 240, 138, 'MEET THE', '#bff0e4', 8, 255, True)
    texto(g, 240, 147, 'CHAMPION', '#ffffff', 8, 255, True)
    d = pincel(g)
    # Tarima redonda
    d.ellipse((150, 185, 330, 214), fill=(*rgb('#2f2438'), 255))
    d.ellipse((150, 181, 330, 209), fill=(*rgb('#c8394a'), 255))
    d.ellipse((150, 180, 330, 206), fill=(*rgb('#e8e2dc'), 255))
    d.ellipse((153, 181, 327, 204), fill=(*rgb('#5a4a66'), 255))
    xx, yy = malla()
    pintar(g, (((xx - 240) / 86) ** 2 + ((yy - 191) / 11) ** 2 < 1) & (((xx - 240) / 60) ** 2 + ((yy - 188) / 8) ** 2 < 1) & (trama() > .5), '#75628a')
    d = pincel(g)
    for a in range(6, 180, 8):
        x, y = 240 + 89 * math.cos(math.radians(a)), 195 + 13 * math.sin(math.radians(a))
        caja(d, x, y, x + 1, y + 1, '#ffe9a0', BOMBILLA)
    auto(g, 173, 195)
    d = pincel(g)
    postes = ((152, 199), (196, 211), (284, 211), (327, 199))
    for x, y in postes:                                                          # postes y cordon de terciopelo; uno esta en el suelo
        if x == 284:
            linea(d, 284, 212, 300, 215, '#d9b04a', 2)
            caja(d, 299, 213, 303, 217, '#ffe08a')
            continue
        caja(d, x, y - 15, x + 1, y, '#d9b04a')
        caja(d, x - 1, y - 17, x + 2, y - 15, '#ffe08a')
        caja(d, x - 2, y, x + 3, y + 1, '#9c7430')
    cable(d, 153, 186, 196, 198, 6, '#c8394a')
    cable(d, 153, 187, 196, 199, 6, '#7e2438')
    cable(d, 197, 198, 290, 213, 2, '#a03044')
    desastre(g)
    halo(g, 240, 214, 150, '#fff0c0', .34, .3)
    return dict(cielo=c, fondo=f, frente=g)


def tienda(im, x, y, w, h, nombre, col):
    """Una tienda del centro comercial: rotulo, escaparate con lo suyo y algun cristal roto."""
    d = pincel(im)
    r = random.Random(nombre)
    base, techo = y + h, y + 15
    caja(d, x, y, x + w, base, '#5a4054')
    caja(d, x, y, x + w, y, '#8d6a78')
    caja(d, x + 3, techo, x + w - 3, base, '#ffe6ae', VENTANA)
    for yy in range(techo + 2, techo + 8, 3):
        for xx in range(x + 4 + yy % 2, x + w - 3, 2):
            caja(d, xx, yy, xx, yy, '#fff6d8', VENTANA)
    hondo, claro = mezcla(col, '#4a3a4c', .45), mezcla(col, '#ffffff', .25)
    if nombre in ('SHOES', 'BOOKS', 'TOYS'):                                     # estantes
        for k, yy in enumerate(range(techo + 11, base - 4, 11)):
            caja(d, x + 6, yy, x + w - 6, yy + 1, '#8a5f58')
            xx = x + 8
            while xx < x + w - 12:
                if nombre == 'BOOKS':
                    an, al = r.choice((2, 2, 3)), r.randint(5, 8)
                    if r.random() < .84:
                        caja(d, xx, yy - al, xx + an - 1, yy - 1, r.choice((col, hondo, '#c8394a', '#3b6fb0', '#4aa06a', '#d9a05a')))
                    xx += an
                elif nombre == 'SHOES':
                    if r.random() < .7:
                        t = r.choice((col, hondo, '#3b3350', '#f4f0e4'))
                        caja(d, xx, yy - 3, xx + 2, yy - 1, t)
                        caja(d, xx, yy - 2, xx + 5, yy - 1, t)
                    xx += 9
                else:
                    t = r.choice((col, '#d6455a', '#e0a030', '#3b6fb0', '#a0683c'))
                    if r.random() < .75:
                        d.ellipse((xx, yy - 6, xx + 5, yy - 1), fill=(*rgb(t), 255))
                        if t == '#a0683c':                                       # osos
                            caja(d, xx, yy - 8, xx + 1, yy - 6, t)
                            caja(d, xx + 4, yy - 8, xx + 5, yy - 6, t)
                    xx += 9
    elif nombre == 'GUN SHOP':
        for yy in range(techo + 6, base - 6, 7):
            for xx in (x + 8, x + 40):
                if r.random() < .3:
                    linea(d, xx, yy + 1, xx + 23, yy + 1, '#e6c48e')
                    continue
                caja(d, xx, yy, xx + 6, yy + 2, '#7a4a34')
                caja(d, xx + 7, yy, xx + 13, yy + 1, '#3b3350')
                linea(d, xx + 14, yy, xx + 24, yy, '#3b3350')
                caja(d, xx + 9, yy + 2, xx + 10, yy + 3, '#3b3350')
    elif nombre == 'CINEMA':
        for i, t in enumerate(('#3b6fb0', '#c8394a', '#2f2844')):
            xx = x + 8 + i * 20
            caja(d, xx - 1, techo + 4, xx + 15, techo + 27, '#8a5f58')
            caja(d, xx, techo + 5, xx + 14, techo + 26, t)
            d.ellipse((xx + 4, techo + 8, xx + 10, techo + 14), fill=(*rgb(mezcla(t, '#ffffff', .45)), 255))
            poli(d, [(xx + 2, techo + 22), (xx + 7, techo + 13), (xx + 12, techo + 22)], mezcla(t, '#141226', .4))
            linea(d, xx + 3, techo + 24, xx + 11, techo + 24, '#fff6e0')
    elif nombre == 'PIZZA':
        caja(d, x + 6, base - 16, x + w - 26, base, '#8a5f58')
        caja(d, x + 6, base - 17, x + w - 26, base - 15, '#ffd08a')
        for xx in (x + 12, x + 26):
            caja(d, xx, base - 19, xx + 9, base - 18, '#e0a030')
        d.ellipse((x + 12, techo + 5, x + 28, techo + 21), fill=(*rgb('#e0a030'), 255))
        d.ellipse((x + 14, techo + 7, x + 26, techo + 19), fill=(*rgb('#ffcf6b'), 255))
        for a, b in ((17, 10), (22, 12), (18, 15)):
            caja(d, x + a, techo + b, x + a + 2, techo + b + 1, '#c8394a')
        poli(d, [(x + 20, techo + 13), (x + 29, techo + 8), (x + 29, techo + 14)], '#ffe6ae')
    else:
        for i, xx in enumerate(range(x + 13, x + w - 10, 17)):
            if nombre == 'MUSIC' and i % 2 == 0:                                 # guitarras y discos
                yy = techo + 20
                linea(d, xx, yy - 12, xx, yy + 2, '#5a3a34', 2)
                d.ellipse((xx - 3, yy, xx + 4, yy + 6), fill=(*rgb('#c8394a'), 255))
                d.ellipse((xx - 4, yy + 4, xx + 5, yy + 13), fill=(*rgb('#c8394a'), 255))
                caja(d, xx, yy + 6, xx + 1, yy + 8, '#3b2434')
            elif nombre == 'MUSIC':
                for yy in (techo + 10, techo + 28):
                    d.ellipse((xx - 5, yy - 5, xx + 5, yy + 5), fill=(*rgb('#2f2844'), 255))
                    d.ellipse((xx - 1, yy - 1, xx + 2, yy + 2), fill=(*rgb('#ffcf6b'), 255))
            else:
                maniqui(d, xx, base, (col, '#3b6fb0', '#c8394a', '#4aa06a')[i % 4], caido=i == 2, sin_cabeza=i == 1)
    puerta = x + w - 21 if nombre != 'CINEMA' else x + w // 2 - 6
    if nombre != 'CINEMA':                                                       # la puerta, abierta y a oscuras
        caja(d, puerta, base - 30, puerta + 13, base, '#5a4054')
        caja(d, puerta + 2, base - 28, puerta + 11, base, '#7a4c50')
    for k in range(x + 3, x + w - 2, 23):
        caja(d, k, techo, k, base, '#5a4054')
        linea(d, k + 5, techo + 12, k + 11, techo + 3, '#fffdf0')                # brillo del cristal
    rotos = dict(SHOES=(30, 20), PIZZA=(44, 28), SPORTS=(16, 26), TOYS=(36, 18), MUSIC=(34, 34))
    if nombre in rotos:
        cx, cy = x + rotos[nombre][0], techo + rotos[nombre][1]
        n = 9
        borde = [(cx + (7 if i % 2 else 11) * math.cos(i * 2 * math.pi / n) * r.uniform(.8, 1.15), cy + (6 if i % 2 else 10) * math.sin(i * 2 * math.pi / n)) for i in range(n)]
        poli(d, borde, '#6b4650')
        for p, q in zip(borde, borde[1:] + borde[:1]):
            linea(d, *p, *q, '#fffdf0')
        for i in range(0, n, 2):
            a = i * 2 * math.pi / n
            linea(d, *borde[i], cx + 17 * math.cos(a), cy + 14 * math.sin(a), '#fff6d8')
    caja(d, x + 1, y + 1, x + w - 1, y + 13, col)
    caja(d, x + 1, y + 1, x + w - 1, y + 1, claro)
    caja(d, x + 1, y + 13, x + w - 1, y + 13, hondo)
    texto(im, x + w // 2 + 1, y + 2, nombre, hondo, 8, 255, True)
    texto(im, x + w // 2, y + 1, nombre, '#fff6e0', 8, NEON, True)


def maniqui(d, x, base, ropa, caido=False, sin_cabeza=False):
    piel, luz = '#d8b49c', '#fff0dc'
    if caido:
        caja(d, x - 9, base - 5, x + 1, base - 1, ropa)
        caja(d, x + 2, base - 4, x + 11, base - 2, piel)
        d.ellipse((x - 14, base - 6, x - 10, base - 1), fill=(*rgb(piel), 255))
        return
    caja(d, x - 4, base - 1, x + 4, base, '#8a5f58')
    caja(d, x - 2, base - 13, x - 1, base - 2, piel)
    caja(d, x + 1, base - 13, x + 2, base - 2, piel)
    poli(d, [(x - 4, base - 26), (x + 4, base - 26), (x + 3, base - 13), (x - 3, base - 13)], ropa)
    linea(d, x - 5, base - 25, x - 6, base - 15, piel)
    linea(d, x + 5, base - 25, x + 6, base - 15, piel)
    linea(d, x - 4, base - 26, x - 3, base - 14, mezcla(ropa, '#ffffff', .3))
    caja(d, x, base - 28, x, base - 27, piel)
    if not sin_cabeza:
        d.ellipse((x - 2, base - 33, x + 2, base - 28), fill=(*rgb(piel), 255))
        caja(d, x - 1, base - 32, x - 1, base - 31, luz)


def desastre(im):
    """Lo que quedo por el suelo: cristales, papeles, un banco volcado, macetas y una barricada."""
    d = pincel(im)
    r = random.Random(23)
    for cx in (30, 128, 352, 440, 276):                                          # cristales
        for _ in range(16):
            x, y = cx + r.gauss(0, 13), SUELO + 2 + abs(r.gauss(0, 4))
            caja(d, x, y, x + r.randint(0, 2), y, r.choice(('#fffdf0', '#cfeaf4', '#e8d8c8')))
    for _ in range(22):                                                          # papeles y ropa
        x, y = r.randint(4, 470), r.randint(SUELO + 4, SUELO + 34)
        an = r.randint(3, 6)
        poli(d, [(x, y), (x + an, y - 1), (x + an + 1, y + 1), (x + 1, y + 2)], r.choice(('#fff6e0', '#e8d2c0', '#c8394a', '#7db8e8', '#e0a030')))
    caja(d, 28, 184, 50, SUELO + 5, '#7a4a44')                                   # una maceta en pie y otra volcada
    caja(d, 27, 182, 51, 185, '#b0705c')
    caja(d, 28, 186, 30, SUELO + 5, '#96604f')
    copa(im, 39, 168, 19, 18, ['#2f5a3e', '#4f8a4a', '#8fbf5a'], 34)
    d = pincel(im)
    poli(d, [(428, 190), (448, 184), (452, 202), (433, 206)], '#7a4a44')
    poli(d, [(446, 182), (450, 181), (456, 203), (451, 205)], '#b0705c')
    copa(im, 466, 194, 16, 11, ['#2f5a3e', '#4f7a3f', '#7d9a45'], 71)
    d = pincel(im)
    for _ in range(26):
        x, y = 452 + r.gauss(0, 10), SUELO + 7 + abs(r.gauss(0, 2))
        caja(d, x, y, x + 1, y, r.choice(('#4a3038', '#5f3f3c')))
    caja(d, 66, SUELO + 3, 96, SUELO + 5, '#8a5a4c')                             # el banco, patas arriba
    caja(d, 66, SUELO + 3, 96, SUELO + 3, '#c08a64')
    for x in (70, 91):
        linea(d, x, SUELO + 2, x + (3 if x < 80 else -3), SUELO - 6, '#3a2c40', 2)
    for x, y, t in ((393, 188, '#c98a5a'), (404, 188, '#b0754c'), (398, 178, '#d9a06a')):   # cajas
        caja(d, x, y, x + 10, y + 9, t)
        caja(d, x, y, x + 10, y, mezcla(t, '#ffffff', .3))
        caja(d, x + 4, y, x + 6, y + 9, mezcla(t, '#ffffff', .22))
        caja(d, x + 10, y, x + 10, y + 9, mezcla(t, '#3a2438', .4))


def auto(im, x, base):
    """El coche de carreras del cartel: un fastback de finales de los 60, azul claro, con el 22 en la puerta."""
    d = pincel(im)
    azul, claro, bajo, sombra, cristal = '#6f86ff', '#c2ceff', '#4356cf', '#2c378f', '#1c2240'

    def p(*puntos):
        return [(x + a, base - b) for a, b in puntos]

    d.ellipse((x + 2, base - 1, x + 132, base + 5), fill=(*rgb('#2f2438'), 255))
    poli(d, p((2, 6), (1, 13), (3, 23), (12, 25), (28, 26), (47, 36), (56, 38), (76, 38), (82, 36), (95, 26), (126, 23), (133, 20), (135, 13), (133, 6)), azul)
    poli(d, p((2, 6), (1, 12), (40, 13), (96, 12), (135, 11), (133, 6)), bajo)
    poli(d, p((3, 6), (3, 8), (134, 8), (133, 6)), sombra)
    linea(d, *p((12, 25), (28, 26))[0], *p((28, 26))[0], claro)                  # la luz en el canto de arriba
    for a, b in (((28, 26), (47, 36)), ((47, 36), (56, 38)), ((56, 38), (76, 38)), ((95, 26), (126, 23)), ((126, 23), (133, 20))):
        linea(d, *p(a)[0], *p(b)[0], '#ffffff' if a[0] in (56, 95) else claro)
    linea(d, *p((96, 25))[0], *p((125, 22))[0], '#ffffff')                       # franja blanca del capo
    linea(d, *p((5, 20))[0], *p((52, 20))[0], claro)                             # la linea del costado
    linea(d, *p((84, 20))[0], *p((131, 18))[0], claro)
    poli(d, p((0, 28), (13, 28), (13, 29), (0, 30)), azul)                       # aleron
    linea(d, *p((0, 30))[0], *p((13, 29))[0], '#ffffff')
    caja(d, x + 9, base - 28, x + 10, base - 24, sombra)
    poli(d, p((52, 35), (58, 36), (66, 36), (66, 26), (45, 26)), cristal)        # ventanillas
    poli(d, p((69, 36), (75, 36), (85, 26), (69, 26)), cristal)
    poli(d, p((79, 36), (82, 35), (93, 26), (88, 26)), '#38426e')
    linea(d, *p((90, 27))[0], *p((82, 34))[0], '#9fb0e8')
    linea(d, *p((49, 27))[0], *p((56, 34))[0], '#5a6aa8')
    linea(d, *p((71, 28))[0], *p((76, 34))[0], '#5a6aa8')
    for k in range(3):                                                           # red de la ventanilla
        linea(d, x + 71, base - 29 - k * 3, x + 80 - k * 3, base - 29 - k * 3, '#c8394a')
    poli(d, p((31, 27), (44, 27), (49, 33), (43, 33)), sombra)                   # la aleta del fastback
    for k in range(4):
        linea(d, x + 34 + k * 3, base - 28, x + 38 + k * 3, base - 32, azul)
    linea(d, x + 54, base - 25, x + 54, base - 8, sombra)                        # la puerta, con su numero
    linea(d, x + 85, base - 25, x + 85, base - 8, sombra)
    caja(d, x + 57, base - 26, x + 82, base - 8, '#ffffff')
    caja(d, x + 58, base - 25, x + 81, base - 9, '#8ea0ff')
    for dx, dy in ((-1, 0), (1, 0), (0, -1), (0, 1)):
        numero22(d, x + 61 + dx, base - 23 + dy, '#ffffff')
    numero22(d, x + 61, base - 23, '#d8283c')
    for a, b, an, t in ((90, 17, 6, '#ffcf3d'), (90, 13, 5, '#ffffff'), (97, 14, 4, '#c8394a'), (12, 17, 5, '#ffcf3d'), (42, 17, 5, '#ffffff'), (42, 13, 6, '#c8394a')):
        caja(d, x + a, base - b, x + a + an, base - b + 2, t)                    # pegatinas de patrocinadores
        linea(d, x + a + 1, base - b + 1, x + a + an - 1, base - b + 1, mezcla(t, '#20263f', .55))
    caja(d, x + 48, base - 6, x + 84, base - 5, '#c9ced6')                       # tubo de escape lateral
    linea(d, x + 48, base - 6, x + 84, base - 6, '#ffffff')
    caja(d, x + 131, base - 19, x + 134, base - 14, '#231c30')                   # parrilla, faro y paragolpes
    caja(d, x + 131, base - 18, x + 133, base - 16, '#fff3b0', BOMBILLA)
    caja(d, x + 131, base - 11, x + 136, base - 9, '#e2e6ee')
    caja(d, x - 1, base - 12, x + 3, base - 10, '#e2e6ee')
    caja(d, x + 1, base - 19, x + 2, base - 15, '#e4344a')
    for wx in (x + 25, x + 108):
        d.pieslice((wx - 13, base - 16, wx + 13, base + 10), 180, 360, fill=(*rgb(sombra), 255))
        d.ellipse((wx - 11, base - 14, wx + 11, base + 8 - 4), fill=(*rgb('#16121f'), 255))
        d.ellipse((wx - 9, base - 12, wx + 9, base + 2), outline=(*rgb('#4a4458'), 255))
        d.ellipse((wx - 6, base - 10, wx + 6, base), fill=(*rgb('#f4f6fa'), 255))
        d.ellipse((wx - 4, base - 8, wx + 4, base - 2), fill=(*rgb('#9aa2b4'), 255))
        for a in range(0, 360, 72):
            linea(d, wx, base - 5, wx + 5 * math.cos(math.radians(a)), base - 5 + 4 * math.sin(math.radians(a)), '#f4f6fa')
        caja(d, wx - 1, base - 6, wx + 1, base - 4, '#d8283c')


def numero22(d, x, y, color):
    for x0 in (x, x + 10):
        caja(d, x0, y, x0 + 7, y + 1, color)
        caja(d, x0 + 6, y, x0 + 7, y + 6, color)
        caja(d, x0, y + 6, x0 + 7, y + 7, color)
        caja(d, x0, y + 6, x0 + 1, y + 13, color)
        caja(d, x0, y + 12, x0 + 7, y + 13, color)


def last_stand():
    """El faro: mar de noche, luna, pinos y el haz que gira (lo dibuja la aplicacion)."""
    c = cielo([(0, '#071326'), (40, '#0d2440'), (80, '#173f5c'), (112, '#2f6a74'), (138, '#6f9f7c'), (158, '#c9cf84')])
    nubes(c, 104, 156, .42, '#4f8a7c', '#dfe09a', 63, 120, 5)
    astro(c, 128, 58, 18, '#f6f3d0', '#cfd8b0', '#8fc0b0', [(-5, -3, 3), (5, 5, 3)])
    silueta(c, lomas(152, 22, 80, 27), '#3f7478', 160)
    silueta(c, lomas(157, 26, 60, 5), '#2a5666', 160)
    d = pincel(c)
    caja(d, 0, 158, ANCHO, ALTO, '#1d4a60')
    caja(d, 0, 158, ANCHO, 158, '#c9d8a0')

    n = capa()
    nubes(n, -20, 84, .5, '#10294a', '#3a6a84', 61, 120, 11, '#0c1f3a', True)
    nubes(n, 58, 130, .43, '#275a68', '#a8c890', 88, 120, 7, None, True)

    f = capa()
    penasco(f)
    for i, (xx, h) in enumerate(((268, 40), (282, 56), (298, 44), (404, 50), (418, 60))):
        pino(f, xx, 161, h, ['#0f2a34', '#2c5a60'], i, -1)
    faro(f)

    g = capa()
    for i, (xx, h) in enumerate(((-4, 150), (24, 128), (52, 104), (78, 84), (424, 110), (448, 138), (476, 156), (104, 62))):
        pino(g, xx, SUELO + 2, h, ['#08161f', '#1f4648'], 20 + i, 1 if xx < 240 else -1)
    suelo(g, '#27404a', '#38565c', '#1a2c36', '#9fb48a', 51)
    d = pincel(g)
    hierba(g, SUELO, '#24505a', 6, (2, 7), 2)
    hierba(g, SUELO, '#4f7a6c', 8, (1, 4), 5)
    d = pincel(g)
    for x0 in range(130, 420, 30):                                             # cerca de madera y cuerda
        alto = 178 + (x0 // 30 * 7) % 4
        caja(d, x0, alto, x0 + 3, SUELO + 2, '#12232c')
        caja(d, x0, alto, x0, SUELO + 2, '#8fa888')
        caja(d, x0, alto, x0 + 3, alto, '#8fa888')
        if x0 != 220:
            cable(d, x0 + 3, 182, x0 + 30, 182, 4, '#6d7f6c')
    linea(d, 223, 183, 232, 195, '#6d7f6c')
    caja(d, 188, 183, 212, SUELO + 2, '#8a3a36')
    caja(d, 188, 183, 212, 184, '#d07a58')                                     # el generador y sus bidones
    caja(d, 191, 187, 200, 194, '#2a1c28')
    for y in (188, 190, 192):
        linea(d, 192, y, 199, y, '#5a3a3c')
    caja(d, 204, 188, 208, 191, '#ffe08a', BOMBILLA)
    caja(d, 206, 178, 207, 183, '#3a4a50')
    for x in (170, 178):
        caja(d, x, 190, x + 6, SUELO + 2, '#b8433e')
        caja(d, x, 190, x + 1, SUELO + 2, '#e8806a')
        caja(d, x + 1, 188, x + 5, 189, '#5a2230')
    for i, (xx, yy) in enumerate(((60, 226), (190, 250), (404, 236), (300, 222))):     # piedras
        copa(g, xx, yy, 13, 5, ['#1a2c36', '#3a5660', '#6d8a88'], 90 + i, hueco=.1)
    return dict(cielo=c, nubes=n, fondo=f, frente=g)


def penasco(f):
    """La punta de roca: llana arriba, donde se apoyan el faro y la casa, y en acantilado hasta el agua."""
    x = np.arange(ANCHO)
    borde = ruido(9, 1, 5, 3)[0]
    alt = np.full(ANCHO, 999.0)
    sube = np.clip((x - 238) / 22, 0, 1)
    alt[238:470] = (191 - 33 * sube ** .55 + (borde - .5) * 9 * (1 - sube * .82))[238:470]
    silueta(f, alt, '#1a2c3c', SUELO)
    xx, yy = malla()
    roca = hecha(f)
    corte = (xx + ruido(18, 6, 8, 2) * 16).astype(int) // 7                         # caras de la piedra: luz de la luna a la izquierda
    escalon = (yy + (corte * 37) % 11 + ruido(12, 9, 4, 2) * 6).astype(int) // 9
    caras = np.random.default_rng(4).random((99, 99))[escalon % 99, corte % 99]
    pintar(f, roca & (caras > .45) & (yy > 163), '#233b49')
    pintar(f, roca & (caras > .72) & (yy > 163), '#32515e')
    pintar(f, roca & (caras > .45) & (np.roll(corte, 1, 1) != corte) & (yy > 163), '#5f8a88')
    pintar(f, roca & (caras < .2) & (yy > 163), '#111f2d')
    pintar(f, roca & (np.roll(escalon, 1, 0) != escalon) & (caras > .3) & (yy > 166), '#43656c')
    arriba = roca & ~np.roll(roca, 1, 0)
    pintar(f, roca & (yy < 163) & (xx > 256), '#1f4a44')
    pintar(f, arriba, '#8fb88a')
    d = pincel(f)
    r = random.Random(2)
    for k in range(252, 440, 2):                                                    # hierba que cuelga del borde
        y0 = int(alt[k])
        linea(d, k, y0 + 1, k, y0 + r.randint(3, 8), r.choice(('#2f6656', '#1f4a44', '#4a8468')))
    poli(d, [(322, 159), (342, 159), (352, 166), (330, 166)], '#6d7f78')             # el sendero de losas
    for a, b in ((326, 346), (338, 372), (352, 380)):
        linea(d, a, 161 + (a - 326) // 13, b, 161 + (a - 326) // 13, '#8fa098')


def faro(f):
    d = pincel(f)
    caja(d, 311, 154, 351, 159, '#5b6a6c')                                          # zocalo
    caja(d, 311, 154, 351, 154, '#a8b8ac')
    for y in range(66, 155):                                                        # la torre se estrecha hacia arriba
        w = 10 + (y - 66) * .056
        franja = (y - 66) // 18 % 2 == 1
        for x in range(round(331 - w), round(331 + w) + 1):
            u = (x - (331 - w)) / (2 * w)
            claro, oscuro = ('#d8484a', '#5e2434') if franja else ('#f4f1dc', '#6d7a80')
            caja(d, x, y, x, y, mezcla(claro, oscuro, min(1, max(0, (u - .22) * 1.25))))
        if (y - 66) % 6 == 0 and not franja:
            linea(d, 331 - w * .4, y, 331 + w * .2, y, '#c9ccbc')
    for y in (84, 108, 132):
        caja(d, 327, y - 1, 333, y + 6, '#4a5a60')
        caja(d, 328, y, 332, y + 5, '#ffe08a', VENTANA)
        linea(d, 330, y, 330, y + 5, '#4a5a60')
    caja(d, 326, 142, 336, 154, '#2c2434')                                          # la puerta
    caja(d, 327, 143, 335, 154, '#6d3a34')
    caja(d, 333, 148, 334, 149, '#ffe08a')
    caja(d, 314, 62, 348, 66, '#27343f')                                            # galeria
    caja(d, 314, 62, 348, 62, '#6d8a90')
    poli(d, [(318, 67), (344, 67), (341, 71), (321, 71)], '#1a242e')
    linea(d, 314, 55, 348, 55, '#27343f')
    linea(d, 314, 58, 348, 58, '#27343f')
    for x in range(314, 349, 4):
        linea(d, x, 55, x, 62, '#27343f')
    caja(d, 322, 45, 340, 61, '#fff6c0', NEON)
    for x in (322, 328, 334, 340):
        linea(d, x, 45, x, 61, '#27343f')
    linea(d, 322, 53, 340, 53, '#27343f')
    poli(d, [(317, 45), (345, 45), (334, 35), (328, 35)], '#c23b3f')
    poli(d, [(317, 45), (328, 35), (331, 35), (326, 45)], '#ee7068')
    caja(d, 329, 32, 333, 35, '#5e2434')
    linea(d, 331, 25, 331, 32, '#27343f')
    # Casa del farero
    caja(d, 352, 136, 394, 159, '#5b6a6c')
    for y in range(138, 159, 3):
        linea(d, 352, y, 394, y, '#4c5a5e')
    caja(d, 352, 136, 353, 159, '#8fa098')
    caja(d, 350, 157, 396, 160, '#3a4a50')
    caja(d, 350, 157, 396, 157, '#7d9088')
    caja(d, 380, 114, 386, 130, '#4a3a42')
    caja(d, 379, 112, 387, 114, '#7d5a5a')
    poli(d, [(347, 137), (357, 120), (389, 120), (399, 137)], '#3a2c38')
    linea(d, 357, 120, 389, 120, '#7d6a72')
    linea(d, 347, 137, 357, 120, '#7d6a72')
    for k in range(1, 5):
        linea(d, 347 + k * 2.3, 137 - k * 3.8, 399 - k * 2.3, 137 - k * 3.8, '#2c202c')
    for x in (356, 383):
        caja(d, x - 1, 141, x + 8, 151, '#2c3840')
        caja(d, x, 142, x + 7, 150, '#ffd878', VENTANA)
        linea(d, x + 4, 142, x + 4, 150, '#2c3840')
        caja(d, x - 1, 152, x + 8, 152, '#8fa098')
    caja(d, 369, 141, 378, 157, '#2c3840')
    caja(d, 370, 142, 377, 157, '#6d3a34')
    caja(d, 376, 149, 376, 150, '#ffe08a')
    caja(d, 372, 138, 375, 139, '#ffe08a', BOMBILLA)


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


def refugio(ingles=False):
    """El cuarto seguro por dentro, mirando a la puerta. El hueco de la puerta queda vacio: detras se ve el inicio.
    En ingles solo cambian el cartel y lo que hay escrito en la pared."""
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
    if ingles:
        texto(im, 323, 47, 'EXIT', '#7dffb0', alfa=NEON, centro=True)
    else:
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
    aviso = 'KEEP IT QUIET' if ingles else 'NO HAGAS RUIDO'
    texto(im, 86, 117, aviso, '#2b2027')
    texto(im, 85, 116, aviso, '#e8dcc4')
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
    """Tres coches: el de en medio, la cabina que va delante (a la izquierda) y la de cola. El cristal va marcado para ver quien viaja."""
    cola = vagon_de_metro(True, False).transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    d = pincel(cola)
    caja(d, 198, 66, 201, 71, '#ff4d3a')
    texto(cola, 78, 65, 'FAIRFIELD LINE', '#27324a', 8, 255, True)
    return tira([vagon_de_metro(False), vagon_de_metro(True), cola])


def vagon_de_metro(cabina, textos=True):
    im = Image.new('RGBA', (204, 98), (0, 0, 0, 0))
    d = pincel(im)
    caja(d, 0, 92, 203, 97, '#121724')
    for x in (24, 46, 146, 168):
        d.ellipse((x, 87, x + 12, 97), fill=(*rgb('#3a4558'), 255))
        d.ellipse((x + 4, 90, x + 8, 95), fill=(*rgb('#6d7c90'), 255))
        caja(d, x - 2, 90, x + 14, 91, '#232b3c')
    caja(d, 84, 91, 120, 95, '#232b3c')
    caja(d, 2, 4, 201, 91, '#aebccb')
    caja(d, 2, 4, 201, 7, '#dfe8ee')
    caja(d, 2, 0, 201, 3, '#6d7c90')
    for x in range(20, 190, 44):                          # aparatos del techo
        caja(d, x, 0, x + 22, 1, '#8b9bae')
    for y in range(66, 88, 4):
        linea(d, 2, y, 201, y, '#8b9bae')
        linea(d, 2, y + 1, 201, y + 1, '#c9d5de')
    caja(d, 2, 56, 201, 61, '#c4412f')
    caja(d, 2, 56, 201, 56, '#ef7a55')
    caja(d, 2, 62, 201, 63, '#7a2a2c')
    caja(d, 2, 89, 201, 91, '#5b6a7e')
    for n, x in enumerate((12, 86, 132)):
        if cabina and n == 0:
            continue
        d.rounded_rectangle((x, 15, x + 34, 50), 3, fill=(*rgb('#27324a'), 255))
        caja(d, x + 2, 17, x + 32, 48, '#ffd98a', VENTANA)
        caja(d, x + 2, 17, x + 32, 20, '#fff3c8', VENTANA)
        linea(d, x + 17, 17, x + 17, 48, '#27324a', 2)
        for a in (x + 3, x + 19):                         # respaldos de los asientos
            caja(d, a, 42, a + 5, 48, '#c98a4c')
            caja(d, a + 7, 42, a + 12, 48, '#c98a4c')
            caja(d, a, 42, a + 5, 42, '#e8b070')
            caja(d, a + 7, 42, a + 12, 42, '#e8b070')
        linea(d, x + 2, 24, x + 32, 24, '#b57a3e')
        for k in range(x + 7, x + 32, 8):
            linea(d, k, 25, k, 28, '#b57a3e')
            caja(d, k - 1, 28, k + 1, 29, '#b57a3e')
        linea(d, x + 5, 34, x + 11, 22, '#fff8e0')
    for x in (52, 172):
        caja(d, x, 12, x + 27, 88, '#8b9bae')
        for k in (x + 1, x + 15):
            caja(d, k, 14, k + 11, 87, '#c6d2dd')
            caja(d, k, 14, k, 87, '#eef4f8')
            caja(d, k + 1, 17, k + 10, 48, '#27324a')
            caja(d, k + 2, 18, k + 9, 47, '#ffe3a0', VENTANA)
            linea(d, k + 11, 14, k + 11, 87, '#5b6a7e')
        caja(d, x + 11, 8, x + 16, 10, '#ffb03a')
    if cabina:                                            # el frente: parabrisas, luces y la linea
        poli(d, [(0, 97), (0, 0), (10, 0), (2, 14), (2, 97)], '#00000000', 0)
        for y in range(0, 14):
            caja(d, 0, y, round(9 - y * .62), y, '#000000', 0)
        poli(d, [(10, 4), (4, 14), (2, 40), (2, 91), (6, 91), (6, 40), (12, 4)], '#6d7c90')
        caja(d, 6, 40, 40, 55, '#c4412f')
        caja(d, 6, 40, 40, 40, '#ef7a55')
        poli(d, [(10, 14), (24, 14), (24, 37), (5, 37), (6, 26)], '#27324a')
        poli(d, [(12, 16), (22, 16), (22, 35), (7, 35), (8, 26)], '#ffd98a', VENTANA)
        linea(d, 9, 30, 15, 17, '#fff8e0')
        caja(d, 28, 16, 44, 36, '#27324a')
        caja(d, 30, 18, 42, 34, '#ffd98a', VENTANA)
        caja(d, 2, 66, 5, 71, '#fff6c8')
        caja(d, 0, 86, 8, 93, '#3a4558')
        caja(d, 11, 71, 39, 82, '#27324a')
        if textos:
            texto(im, 26, 72, 'N 12', '#ffe08a', 8, 255, True)
            d = pincel(im)
    else:
        caja(d, 0, 4, 1, 90, '#27324a')
    caja(d, 202, 4, 203, 90, '#27324a')
    if textos:
        texto(im, 126, 65, 'FAIRFIELD LINE', '#27324a', 8, 255, True)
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
        if nombre == 'refugio':
            refugio(ingles=True)['cuarto'].save(destino / 'cuarto-en.png', optimize=True)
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
