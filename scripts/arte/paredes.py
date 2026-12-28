"""El menu lateral vestido de cada lugar, en pixel art (arte original de EITO, dibujado por este archivo).

Cada escenario de Inicio (escenarios.py) tiene su pared. Escribe en src/ModLoader.App/Assets/Escenas/<escenario>/:

  pared.png     164x208: las 160 primeras columnas son la pared y las 4 ultimas el canto de la derecha. De arriba abajo:
                40 filas de remate, 128 que se repiten (sin costura) hasta donde haga falta y 40 de zocalo
  pared-luz.png 160x64: la luz de arriba, con trama; la aplicacion la enciende, la apaga y la hace fallar
  colgado.png   lo que cuelga entre el menu y el juego: cuadros de 96x72. Lo importante cabe en las 34 columnas del centro,
                que es lo unico que se ve con el menu plegado; a los lados va lo demas

La pared es oscura a proposito: encima se lee el menu (ver oscura()). Lo que se mueve lo pone Infrastructure/Scenes/SideDecor.cs.

Uso:  python scripts/arte/paredes.py [--solo no_mercy hard_rain] [--hoja hoja.png]

Reglas (DU7): lugares y objetos dibujados desde cero; sin personajes, infectados, logos ni arte del juego.
"""
import argparse
import math
import pathlib
import random

import numpy as np
from PIL import Image

from escenarios import SALIDA, caja, linea, mezcla, pincel, pintar, poli, rgb, texto, trama

PARED, CANTO, TOPE, BALDOSA, PIE = 160, 4, 40, 128, 40
LUZ = 64
ANCHO, ALTO = PARED + CANTO, TOPE + BALDOSA + PIE
COSA = (96, 72)
CENTRO = 34
TINTA = '#0d0b16'


# ---------- Herramientas ----------

def nueva(color=None, tam=(ANCHO, ALTO)):
    return Image.new('RGBA', tam, (*rgb(color), 255) if color else (0, 0, 0, 0))


def malla(tam=(ANCHO, ALTO)):
    return np.meshgrid(np.arange(tam[0]), np.arange(tam[1]))


def tramado(tam=(ANCHO, ALTO)):
    return trama()[:tam[1], :tam[0]]


def manchas(ex, ey, semilla, octavas=2):
    """Ruido de 0 a 1 que se repite cada BALDOSA filas: asi la pared no tiene costuras."""
    r = np.random.default_rng(semilla)
    total, peso = np.zeros((BALDOSA, ANCHO)), 0
    for o in range(octavas):
        nx, ny = max(2, round(ANCHO * 2 ** o / ex)), max(1, round(BALDOSA * 2 ** o / ey))
        g = r.random((ny, nx + 2))
        y, x = np.arange(BALDOSA) * ny / BALDOSA, np.arange(ANCHO) * nx / ANCHO
        yi, xi = y.astype(int), x.astype(int)
        fy, fx = y - yi, x - xi
        fy, fx = (fy * fy * (3 - 2 * fy))[:, None], (fx * fx * (3 - 2 * fx))[None, :]
        arriba = g[np.ix_(yi, xi)] * (1 - fx) + g[np.ix_(yi, xi + 1)] * fx
        abajo = g[np.ix_((yi + 1) % ny, xi)] * (1 - fx) + g[np.ix_((yi + 1) % ny, xi + 1)] * fx
        total += (arriba * (1 - fy) + abajo * fy) / 2 ** o
        peso += 1 / 2 ** o
    return (total / peso)[(np.arange(ALTO) - TOPE) % BALDOSA]


def filas(cada, desde=0):
    """Las filas donde empieza algo que se repite, tambien en el remate y el zocalo."""
    return [y for y in range((TOPE + desde) % cada - cada, ALTO, cada)]


def igual(y, f, semilla):
    """Un azar que se repite con la baldosa: la fila de arriba y la de abajo dicen lo mismo."""
    return random.Random(semilla * 1000003 + ((y - TOPE) % BALDOSA) * 971 + f * 31)


def canto(im, tonos, cada=0, marca=None):
    """El poste de la derecha: contorno, luz, cuerpo y sombra."""
    d = pincel(im)
    for i, t in enumerate(tonos):
        caja(d, PARED + i, 0, PARED + i, ALTO, t)
    if cada:
        for y in filas(cada):
            marca(d, y)


def zocalo(im, tono, luz, sombra, alto=30):
    """Tapa la costura entre la baldosa y el pie, sea cual sea la altura de la ventana."""
    d = pincel(im)
    y = ALTO - alto
    caja(d, 0, y - 2, PARED - 1, y - 2, sombra)
    caja(d, 0, y - 1, PARED - 1, y - 1, luz)
    caja(d, 0, y, PARED - 1, ALTO, tono)
    xs, ys = malla()
    pintar(im, (ys >= y) & (xs < PARED) & ((ys - y) / alto * .9 > tramado()), sombra)


def resplandor(tam, cx, cy, rx, ry, color, fuerza=1.0, abajo=False):
    """Luz con trama ordenada: lo que hace que parezca de un juego viejo."""
    x, y = malla(tam)
    d = np.hypot((x - cx) / rx, (y - cy) / ry)
    luz = np.clip(1 - d, 0, 1) ** 1.3 * fuerza
    if abajo:
        luz = np.where(y < cy, 0, luz)
    nivel = np.floor(luz * 4 + tramado(tam) * .98).clip(0, 4) / 4
    a = np.zeros((tam[1], tam[0], 4), np.uint8)
    a[..., :3] = rgb(color)
    a[..., 3] = (nivel * 120).astype(np.uint8)
    return Image.fromarray(a)


def contorno(im, color=TINTA):
    """Una linea oscura alrededor de lo dibujado: separa el objeto de cualquier pared."""
    a = np.array(im)
    v = a[..., 3] > 0
    p = np.pad(v, 1)
    cerca = p[:-2, 1:-1] | p[2:, 1:-1] | p[1:-1, :-2] | p[1:-1, 2:]
    a[cerca & ~v] = (*rgb(color), 255)
    return Image.fromarray(a)


def cosa():
    im = nueva(tam=COSA)
    return im, pincel(im)


def tira(cuadros):
    r = Image.new('RGBA', (sum(c.width for c in cuadros), cuadros[0].height))
    x = 0
    for c in cuadros:
        r.paste(c, (x, 0))
        x += c.width
    return r


def elipse(d, x0, y0, x1, y1, color, alfa=255):
    d.ellipse((x0, y0, x1, y1), fill=(*rgb(color), alfa))


def clavo(d, x, y, luz, sombra=TINTA):
    caja(d, x, y, x, y, luz)
    caja(d, x, y + 1, x, y + 1, sombra)


def helecho(im, cx, y, semilla, tonos=('#1f4a33', '#2f7a45', '#5fb05a'), radio=11, largo=15):
    """Una maceta colgante con hojas que caen."""
    d = pincel(im)
    r = random.Random(semilla)
    for lado in (-6, 6):
        linea(d, cx, y - 14, cx + lado, y, '#7a6a58')
    for tono, n, corto in ((tonos[0], 16, 1.0), (tonos[1], 13, .86), (tonos[2], 8, .64)):
        for i in range(n):
            a = -1.25 + 2.5 * i / (n - 1)
            px, py = cx, y
            for k in range(1, 9):
                t = k / 8
                nx = cx + math.sin(a) * radio * min(1, t * 1.25) * corto + r.uniform(-.4, .4)
                ny = y - math.sin(t * math.pi) * 4 * corto + t * t * largo * corto * (.55 + .45 * abs(a) / 1.25)
                linea(d, px, py, nx, ny, tono)
                px, py = nx, ny
    poli(d, [(cx - 6, y), (cx + 6, y), (cx + 4, y + 5), (cx - 4, y + 5)], '#8a4a34')
    caja(d, cx - 6, y, cx + 6, y, '#b5694a')


# ---------- Dead Center: el centro comercial ----------

def dead_center():
    im = nueva('#3b2e45')
    d = pincel(im)
    for f, y in enumerate(filas(16)):
        for x in range(-16 if ((y - TOPE) // 16) % 2 else 0, PARED, 32):
            q = igual(y, x, 5).random()
            c = '#46374f' if q < .24 else '#352a3f' if q < .5 else '#3b2e45'
            caja(d, x + 1, y + 1, x + 31, y + 15, c)
            linea(d, x + 1, y + 1, x + 31, y + 1, mezcla(c, '#a07a86', .22))
            linea(d, x, y, x, y + 15, '#271d31')
        linea(d, 0, y, PARED - 1, y, '#271d31')
    pintar(im, (manchas(22, 9, 3) > .72) & (tramado() > .5), '#33283d')
    d = pincel(im)
    caja(d, 0, 0, PARED - 1, 5, '#231a2c')             # la cornisa, con su tira de luz
    caja(d, 0, 0, PARED - 1, 0, '#6d5468')
    caja(d, 0, 4, PARED - 1, 4, '#ffcf7a')
    caja(d, 0, 5, PARED - 1, 5, '#b97a4a')
    zocalo(im, '#2b2035', '#8a6658', '#1c1424')
    canto(im, ('#1c1424', '#c79a72', '#94694f', '#543a3c'), 32, lambda d, y: caja(d, PARED + 1, y, PARED + 3, y, '#4a3236'))
    luz = resplandor((PARED, LUZ), 60, 5, 150, 46, '#ffb970', .8, True)
    return im, luz


def cosa_dead_center():
    """Un cartel de cine con sus bombillas, una planta y la bandera de rebajas."""
    cuadros = []
    for n in range(3):
        im, d = cosa()
        caja(d, 32, 10, 63, 58, '#5a2436')
        caja(d, 34, 12, 61, 56, '#2a1626')
        for y, c in zip(range(14, 40), [m for m in ('#5f3f86', '#8a4a8c', '#c8587e', '#ee7a5e', '#ffb45c', '#ffd98a') for _ in range(5)]):
            caja(d, 36, y, 59, y, c)
        elipse(d, 42, 26, 53, 37, '#fff0b8')
        caja(d, 36, 36, 59, 54, '#4a3a55')
        caja(d, 36, 36, 59, 36, '#2c2138')
        poli(d, [(37, 46), (38, 43), (42, 42), (45, 38), (52, 38), (55, 42), (59, 43), (59, 47), (37, 47)], '#2f62c9')
        caja(d, 45, 39, 48, 41, '#15203a')
        caja(d, 50, 39, 52, 41, '#15203a')
        caja(d, 38, 44, 58, 44, '#6fa0ff')
        caja(d, 46, 43, 50, 46, '#fff0c4')
        for x in (41, 54):
            elipse(d, x - 2, 45, x + 2, 49, '#0d0b16')
            caja(d, x, 47, x, 47, '#c9d3e0')
        for k in range(12):
            caja(d, 36 + k * 2, 51 + k % 2, 37 + k * 2, 51 + k % 2, '#f4f7fd')
        texto(im, 48, 12, 'RACE', '#fff0c4', centro=True, sombra='#3a1a40')
        borde = [(x, 11) for x in range(33, 63, 4)] + [(62, y) for y in range(15, 57, 4)] + [(x, 57) for x in range(61, 32, -4)] + [(33, y) for y in range(53, 13, -4)]
        for k, (x, y) in enumerate(borde):
            caja(d, x, y, x, y, '#fff6c8' if k % 3 == n else '#c97f3a')
        poli(d, [(74, 8), (87, 8), (87, 58), (81, 53), (74, 58)], '#b5293c')
        caja(d, 74, 8, 75, 56, '#d9485a')
        caja(d, 86, 8, 87, 57, '#7d1b2c')
        caja(d, 72, 6, 89, 7, '#d9b487')
        for k, c in enumerate('SALE'):
            texto(im, 81, 11 + k * 10, c, '#fff0c4', centro=True)
        helecho(im, 14, 26, 4)
        cuadros.append(contorno(im))
    return cuadros


# ---------- Dark Carnival: la lona de la carpa ----------

def dark_carnival():
    im = nueva('#38224a')
    d = pincel(im)
    for x in range(0, PARED, 32):
        for x0, c, luz, som in ((x, '#63203c', '#7d2c48', '#46162f'), (x + 16, '#38224a', '#482e5c', '#271738')):
            caja(d, x0, 0, x0 + 15, ALTO, c)
            caja(d, x0 + 3, 0, x0 + 4, ALTO, luz)
            caja(d, x0 + 10, 0, x0 + 11, ALTO, som)
            caja(d, x0 + 15, 0, x0 + 15, ALTO, som)
    pliegue = manchas(6, 30, 8)
    xs, ys = malla()
    pintar(im, (pliegue > .68) & (tramado() > .5) & ((xs // 16) % 2 == 0), '#541a34')
    pintar(im, (pliegue > .68) & (tramado() > .5) & ((xs // 16) % 2 == 1), '#2e1b3f')
    d = pincel(im)
    for k, x in enumerate(range(0, PARED, 10)):        # el volante de arriba
        c, luz = (('#d7a035', '#ffd873'), ('#b52f45', '#e25b66'))[k % 2]
        caja(d, x, 0, x + 9, 4, c)
        caja(d, x + 1, 5, x + 8, 6, c)
        caja(d, x + 3, 7, x + 6, 7, c)
        caja(d, x + 1, 1, x + 2, 4, luz)
        for a, b in ((x, 5), (x + 9, 5), (x + 1, 7), (x + 2, 7), (x + 7, 7), (x + 8, 7), (x + 3, 8), (x + 6, 8)):
            caja(d, a, b, a, b, '#1a0f26')
        caja(d, x + 3, 8, x + 6, 8, '#1a0f26')
    caja(d, 0, 0, PARED - 1, 0, '#fff0c4')
    zocalo(im, '#241634', '#d7a035', '#150c20')
    canto(im, ('#150c20', '#f0dcc0', '#d9bfa8', '#8f7780'))
    a = np.array(im)                                   # el palo de caramelo
    for x in range(PARED + 1, ANCHO):
        for y in range(ALTO):
            if ((y + (x - PARED) * 2) // 8) % 2:
                a[y, x] = (*rgb(('#e25b66', '#b52f45', '#6d1c30')[x - PARED - 1]), 255)
    luz = resplandor((PARED, LUZ), 60, 8, 150, 40, '#ffb45c', .7, True)
    return Image.fromarray(a), luz


def globo(d, cx, cy, tono, luz, som):
    elipse(d, cx - 7, cy - 8, cx + 7, cy + 8, tono)
    poli(d, [(cx - 4, cy + 6), (cx + 4, cy + 6), (cx, cy + 11)], tono)
    elipse(d, cx + 1, cy - 1, cx + 7, cy + 8, som)
    elipse(d, cx - 5, cy - 7, cx + 4, cy + 5, tono)
    caja(d, cx - 4, cy - 5, cx - 3, cy - 2, luz)
    caja(d, cx - 2, cy - 6, cx - 2, cy - 6, luz)
    caja(d, cx - 1, cy + 11, cx + 1, cy + 11, som)


def cosa_dark_carnival():
    """Tres globos atados, una caja de palomitas y una estrella de luces."""
    cuadros = []
    for n in range(6):
        im, d = cosa()
        a = n * math.tau / 6
        sitios = [(40, 20, 0), (56, 18, 2.1), (48, 30, 4.2)]
        puestos = [(x + round(math.sin(a + f) * 1.4), y + round(math.cos(a + f) * 1.1)) for x, y, f in sitios]
        for x, y in puestos:
            previo = (x, y + 11)
            for k in range(1, 7):
                t = k / 6
                p = (x + (48 - x) * t * t, y + 11 + (62 - y - 11) * t)
                linea(d, *previo, *p, '#cbb7d6')
                previo = p
        for (x, y), c in zip(puestos, (('#e23d52', '#ffb0b0', '#a82440'), ('#27b9d6', '#c8f8ff', '#177f9e'), ('#ffc93d', '#fff6c8', '#cc8a22'))):
            globo(d, x, y, *c)
        caja(d, 45, 61, 51, 64, '#8a5a38')
        caja(d, 45, 61, 51, 61, '#b5804f')
        for k, x in enumerate(range(5, 23, 3)):         # palomitas
            poli(d, [(x + (4 - k // 2 if x < 14 else 0) * 0, 44), (x + 2, 44), (x + 2, 63), (x, 63)], ('#d8384c', '#f7e6cc')[k % 2])
        poli(d, [(5, 44), (7, 63), (5, 63)], (0, 0, 0), 0)
        poli(d, [(22, 44), (20, 63), (22, 63)], (0, 0, 0), 0)
        r = random.Random(3)
        for x in range(4, 22, 3):
            for y in (43, 41, 39):
                if y == 43 or 6 < x < 19 or r.random() < .2:
                    caja(d, x + r.randint(0, 1), y, x + 2 + r.randint(0, 1), y + 2, r.choice(('#fff6dc', '#ffe39a', '#f2cf74')))
        puntas = [(81 + math.cos(-math.pi / 2 + k * math.pi / 5) * (12 if k % 2 == 0 else 5.4), 32 + math.sin(-math.pi / 2 + k * math.pi / 5) * (12 if k % 2 == 0 else 5.4)) for k in range(10)]
        poli(d, puntas, '#7d2c48')
        dentro = [(81 + (x - 81) * .72, 32 + (y - 32) * .72) for x, y in puntas]
        poli(d, dentro, '#b52f45')
        for k, (x, y) in enumerate(puntas):
            on = (k + n) % 3 != 0
            caja(d, round(x), round(y), round(x) + 1, round(y) + 1, '#fff0a8' if on else '#a8642c')
        cuadros.append(contorno(im))
    return cuadros


# ---------- Swamp Fever: la cabana del pantano ----------

def swamp_fever():
    im = nueva('#2b392d')
    d = pincel(im)
    for f, y in enumerate(filas(8)):
        r = igual(y, 0, 9)
        c = r.choice(('#2b392d', '#32422f', '#273429', '#2f3a2a', '#2a3b33'))
        caja(d, 0, y, PARED - 1, y + 7, c)
        linea(d, 0, y, PARED - 1, y, mezcla(c, '#7f9a63', .22))
        linea(d, 0, y + 7, PARED - 1, y + 7, '#151d19')
        linea(d, 0, y + 6, PARED - 1, y + 6, mezcla(c, '#151d19', .4))
        x = r.randint(10, 60)
        while x < PARED:
            linea(d, x, y + 1, x, y + 6, '#1a241e')
            for nx in (x - 3, x + 3):
                clavo(d, nx, y + 3, '#6d7a5c', '#1a241e')
            x += r.randint(46, 90)
        for _ in range(5):
            gx = r.randint(0, PARED)
            linea(d, gx, y + r.randint(2, 5), gx + r.randint(5, 16), y + 3, mezcla(c, '#151d19', .32))
    verdin = manchas(18, 14, 12)
    pintar(im, (verdin > .7) & (tramado() > .45), '#38553a')
    pintar(im, (verdin > .8) & (tramado() > .3), '#456a40')
    d = pincel(im)
    caja(d, 0, 0, PARED - 1, 4, '#4a3b2a')             # la viga y el musgo
    caja(d, 0, 0, PARED - 1, 0, '#7a6544')
    caja(d, 0, 5, PARED - 1, 5, '#151d19')
    zocalo(im, '#1c2b26', '#5a6f45', '#101a17')
    canto(im, ('#101a17', '#8a7550', '#665338', '#3c3124'), 32,
          lambda d, y: [caja(d, PARED + 1, y + k, PARED + 3, y + k, '#b5a16f' if k % 2 == 0 else '#6f5f3c') for k in range(4)])
    luz = resplandor((PARED, LUZ), 80, 0, 150, 44, '#b8e06a', .45, True)
    return im, luz


def cosa_swamp_fever():
    """La senal de los caimanes, con una rana que vive encima; un farol y un remo."""
    cuadros = []
    for n in range(4):
        im, d = cosa()
        caja(d, 46, 40, 49, 69, '#5a4a34')
        caja(d, 46, 40, 46, 69, '#83704c')
        poli(d, [(48, 13), (65, 30), (48, 47), (31, 30)], '#141210')
        poli(d, [(48, 14), (64, 30), (48, 46), (32, 30)], '#f0b92c')
        poli(d, [(48, 14), (64, 30), (48, 30), (32, 30)], '#ffd04a')
        for a, b in (((48, 17), (61, 30)), ((61, 30), (48, 43)), ((48, 43), (35, 30)), ((35, 30), (48, 17))):
            linea(d, *a, *b, '#2a2214')
        caja(d, 38, 32, 41, 33, '#191510')              # el caiman
        caja(d, 40, 30, 58, 34, '#191510')
        caja(d, 55, 31, 61, 32, '#191510')
        poli(d, [(36, 29), (41, 28), (43, 34), (36, 33)], '#191510')
        for x in range(43, 57, 3):
            caja(d, x, 29, x, 29, '#191510')
        for x in (43, 53):
            caja(d, x, 35, x + 1, 36, '#191510')
        caja(d, 39, 29, 39, 29, '#ffd04a')
        for x in (36, 38, 40):
            caja(d, x, 32, x, 32, '#f0b92c')
        hin = (0, 1, 2, 1)[n]                            # la rana
        elipse(d, 43, 7, 53, 14, '#5fb04a')
        caja(d, 42, 12, 44, 14, '#3f8038')
        caja(d, 52, 12, 54, 14, '#3f8038')
        caja(d, 44, 5, 46, 7, '#5fb04a')
        caja(d, 50, 5, 52, 7, '#5fb04a')
        caja(d, 45, 6, 45, 6, '#141210')
        caja(d, 51, 6, 51, 6, '#141210')
        caja(d, 46 - hin // 2, 12, 50 + hin // 2, 13 + hin, '#d3e88a')
        poli(d, [(9, 24), (19, 24), (21, 28), (7, 28)], '#3c4a3f')    # el farol
        linea(d, 14, 14, 14, 23, '#8a9a83')
        caja(d, 9, 29, 19, 42, '#c9f08a' if n % 2 else '#b5e076')
        caja(d, 12, 32, 16, 41, '#fff6b8')
        caja(d, 13, 34, 15, 40, '#ffffff')
        for x in (8, 14, 20):
            linea(d, x, 28, x, 43, '#3c4a3f')
        caja(d, 7, 43, 21, 46, '#3c4a3f')
        caja(d, 7, 43, 21, 43, '#6d8071')
        for k in range(54):                              # el remo
            x = 76 + k * .16
            caja(d, x, 8 + k, x + 2, 8 + k, '#8a6a42')
            caja(d, x, 8 + k, x, 8 + k, '#b8925c')
        poli(d, [(81, 46), (87, 46), (89, 64), (86, 68), (83, 66)], '#a87f4c')
        linea(d, 84, 48, 86, 66, '#7a5a34')
        cuadros.append(contorno(im))
    return cuadros


# ---------- Hard Rain: lamina con agua ----------

def hard_rain():
    im = nueva('#22343d')
    d = pincel(im)
    onda = ('#1f3038', '#263b45', '#304a55', '#395763', '#304a55', '#263b45', '#1b2a32', '#16232a')
    for x in range(PARED):
        caja(d, x, 0, x, ALTO, onda[x % 8])
    oxido = manchas(16, 24, 21, 3)
    xs, _ = malla()
    pintar(im, (oxido > .63) & (tramado() > .55), '#4a3a33')
    pintar(im, (oxido > .7) & (tramado() > .35), '#5e4032')
    pintar(im, (oxido > .7) & (xs % 8 == 3), '#7a4f38')
    d = pincel(im)
    for y in filas(32):
        caja(d, 0, y, PARED - 1, y, '#101a20')
        caja(d, 0, y + 1, PARED - 1, y + 1, '#456672')
        for x in range(3, PARED, 16):
            clavo(d, x, y + 4, '#8fb3bd', '#101a20')
    caja(d, 0, 0, PARED - 1, 6, '#3f5f6b')             # el canalon
    caja(d, 0, 1, PARED - 1, 1, '#83adb9')
    caja(d, 0, 5, PARED - 1, 6, '#2a424c')
    caja(d, 0, 7, PARED - 1, 7, '#0f181d')
    for x in range(20, PARED, 48):
        caja(d, x, 0, x + 3, 8, '#567a86')
        caja(d, x, 0, x, 8, '#9cc3cd')
        caja(d, x + 3, 0, x + 3, 8, '#22363f')
    zocalo(im, '#16252d', '#4f7481', '#0c151a')
    canto(im, ('#0c151a', '#7fa8b4', '#4a6d79', '#263d47'), 32,
          lambda d, y: [caja(d, PARED, y + k, PARED + 3, y + k, c) for k, c in enumerate(('#0c151a', '#a3c9d3', '#5d828e', '#0c151a'))])
    luz = resplandor((PARED, LUZ), 80, 0, 170, 60, '#bfe6e0', .9, True)
    return im, luz


def cosa_hard_rain():
    """El neon de la hamburgueseria: encendido, fallando y apagado. Al lado, el contador y la ruta de evacuacion."""
    cuadros = []
    for hamburguesa, letras in ((1, 1), (1, 0), (0, 0)):
        im, d = cosa()
        caja(d, 32, 12, 63, 56, '#1a2229')
        caja(d, 33, 13, 62, 55, '#232e37')
        for x, y in ((34, 14), (61, 14), (34, 54), (61, 54)):
            caja(d, x, y, x, y, '#8fb3bd')
        for x in (40, 55):
            linea(d, x, 4, x, 11, '#4f626d')

        def tubo(puntos, on, off, vivo):
            for a, b in zip(puntos, puntos[1:]):
                linea(d, *a, *b, on if vivo else off)

        pan, pan0 = '#ffb24a', '#5e452b'
        tubo([(37, 28), (37, 25), (39, 22), (43, 19), (52, 19), (56, 22), (58, 25), (58, 28), (37, 28)], pan, pan0, hamburguesa)
        for x, y in ((43, 23), (47, 22), (51, 24)):
            caja(d, x, y, x, y, '#fff6d8' if hamburguesa else '#6a5a44')
        tubo([(36, 31), (39, 33), (42, 31), (45, 33), (48, 31), (51, 33), (54, 31), (57, 33), (59, 31)], '#7dff9a', '#2f5a3e', hamburguesa)
        tubo([(37, 35), (58, 35)], '#ff6a6a', '#5a2c33', hamburguesa)
        tubo([(37, 36), (58, 36)], '#ff6a6a', '#5a2c33', hamburguesa)
        tubo([(37, 39), (58, 39), (58, 41), (56, 43), (39, 43), (37, 41), (37, 39)], pan, pan0, hamburguesa)
        texto(im, 48, 44, '24H', '#7df0ff' if letras else '#27505a', centro=True)
        caja(d, 6, 20, 23, 46, '#4b5c66')              # el contador de la luz
        caja(d, 6, 20, 23, 20, '#7d919b')
        caja(d, 23, 21, 23, 46, '#33424b')
        elipse(d, 9, 23, 20, 34, '#d6e4e8')
        linea(d, 15, 29, 18, 26, '#c03038')
        poli(d, [(15, 35), (11, 41), (14, 41), (12, 45), (18, 39), (15, 39), (17, 35)], '#ffcf3d')
        linea(d, 14, 47, 14, 62, '#2e3b43', 2)
        linea(d, 14, 47, 14, 62, '#586a74')
        elipse(d, 71, 18, 91, 38, '#e9f2f4')            # la ruta de evacuacion por huracan
        elipse(d, 72, 19, 90, 37, '#2558b0')
        elipse(d, 77, 24, 85, 32, '#e9f2f4')
        elipse(d, 79, 26, 83, 30, '#2558b0')
        poli(d, [(82, 21), (88, 24), (85, 27), (81, 24)], '#e9f2f4')
        poli(d, [(80, 35), (74, 32), (77, 29), (81, 32)], '#e9f2f4')
        caja(d, 80, 39, 82, 66, '#5d7079')
        caja(d, 80, 39, 80, 66, '#93a9b2')
        poli(d, [(75, 46), (81, 41), (87, 46), (83, 46), (83, 51), (79, 51), (79, 46)], '#e9f2f4')
        cuadros.append(contorno(im))
    return cuadros


# ---------- The Parish: fachada del barrio frances ----------

def the_parish():
    im = nueva('#4b3044')
    d = pincel(im)
    for f, y in enumerate(filas(4)):                   # el ladrillo de debajo
        caja(d, 0, y, PARED - 1, y + 3, '#5a3036')
        linea(d, 0, y, PARED - 1, y, '#3a1f2a')
        for x in range(((y - TOPE) // 4) % 2 * 4, PARED, 9):
            linea(d, x, y, x, y + 3, '#3a1f2a')
            if igual(y, x, 7).random() < .2:
                caja(d, x + 1, y + 1, x + 8, y + 3, '#6d3b3c')
    n = manchas(34, 26, 33, 3)
    enlucido = n < .62
    pintar(im, enlucido, '#4b3044')
    pintar(im, (n < .3) & (tramado() > .4), '#553850')
    pintar(im, (n > .56) & enlucido & (tramado() > .5), '#41293c')
    borde = enlucido & ~np.roll(enlucido, -1, 0)
    pintar(im, borde, '#2c1a28')
    pintar(im, enlucido & ~np.roll(enlucido, 1, 0), '#6a4a5e')
    d = pincel(im)
    caja(d, 0, 0, PARED - 1, 1, '#171122')             # la barandilla de hierro
    caja(d, 0, 11, PARED - 1, 11, '#171122')
    for x in range(0, PARED, 12):
        for a, b in (((x, 2), (x + 11, 10)), ((x + 11, 2), (x, 10))):
            linea(d, *a, *b, '#171122')
        d.ellipse((x + 3, 3, x + 8, 9), outline=(*rgb('#171122'), 255))
        caja(d, x, 2, x, 10, '#241a33')
    r = random.Random(14)
    for x in range(-4, PARED + 4, 5):                  # la hiedra
        largo = r.choice((1, 2, 2, 3, 5))
        for k in range(largo):
            hx, hy = x + r.randint(-2, 2), 2 + k * 3 + r.randint(0, 2)
            c = r.choice(('#2b5c3b', '#3a7a48', '#5aa058'))
            caja(d, hx, hy, hx + 2, hy + 1, c)
            caja(d, hx + 1, hy + 2, hx + 1, hy + 2, '#1f4630')
    zocalo(im, '#33202f', '#7d5a62', '#1f131f')
    canto(im, ('#1f131f', '#4b9a78', '#2f6e58', '#1b4238'))
    for y in filas(4):                                 # el canto de una contraventana
        caja(d, PARED + 1, y, PARED + 3, y, '#173a31')
        caja(d, PARED + 1, y + 1, PARED + 2, y + 1, '#6dbb93')
    luz = resplandor((PARED, LUZ), 60, 10, 140, 46, '#ffb45c', .55, True)
    return im, luz


def cosa_the_parish():
    """Un farol de gas, un helecho y una mascara de carnaval con sus collares."""
    cuadros = []
    for n in range(4):
        im, d = cosa()
        linea(d, 48, 6, 48, 12, '#2b2338', 2)          # el brazo de hierro
        caja(d, 40, 5, 58, 6, '#3a3049')
        d.arc((50, 6, 60, 16), 90, 270, fill=(*rgb('#3a3049'), 255))
        poli(d, [(48, 11), (57, 19), (39, 19)], '#3a3049')
        linea(d, 48, 11, 40, 18, '#6d6084')
        poli(d, [(40, 20), (56, 20), (53, 44), (43, 44)], '#ffc45c')
        poli(d, [(43, 22), (53, 22), (51, 42), (45, 42)], '#ffe19a')
        alto = (9, 11, 8, 10)[n]
        poli(d, [(48 + (0, 1, 0, -1)[n], 38 - alto), (51, 36), (48, 41), (45, 36)], '#ffffff')
        poli(d, [(48, 40 - alto // 2), (49, 37), (48, 40), (47, 37)], '#ffd23d')
        for a, b in (((40, 20), (43, 44)), ((56, 20), (53, 44)), ((48, 20), (48, 27))):
            linea(d, *a, *b, '#2b2338')
        caja(d, 41, 45, 55, 47, '#3a3049')
        caja(d, 41, 45, 55, 45, '#6d6084')
        caja(d, 46, 48, 50, 50, '#3a3049')
        caja(d, 47, 51, 49, 53, '#8a6a3a')
        helecho(im, 14, 28, 9, ('#1d4632', '#2f7a48', '#6ab860'), 11, 18)
        for lado in (-1, 1):                             # las plumas y la mascara
            for k, c in enumerate(('#e0a52e', '#3fa36a', '#8a4fc0')):
                linea(d, 81 + lado * 3, 24, 81 + lado * (4 + k * 3), 10 + k * 3, c, 2)
        elipse(d, 71, 22, 91, 36, '#7a3fb0')
        caja(d, 71, 22, 91, 25, '#9a5fd0')
        elipse(d, 73, 25, 79, 31, '#171022')
        elipse(d, 83, 25, 89, 31, '#171022')
        poli(d, [(78, 37), (81, 32), (84, 37)], (0, 0, 0), 0)
        for x in range(72, 91, 3):
            caja(d, x, 22, x, 22, '#ffd873')
        for radio, c in ((9, '#3fa36a'), (6, '#e0a52e')):
            for k in range(13):
                a = math.pi * k / 12
                x, y = 81 + math.cos(a) * radio, 37 + math.sin(a) * radio * 2.1
                caja(d, round(x), round(y), round(x), round(y), c)
                caja(d, round(x), round(y) - 1, round(x), round(y) - 1, mezcla(c, '#ffffff', .5)) if k % 3 == 0 else None
        cuadros.append(contorno(im))
    return cuadros


# ---------- No Mercy: el pasillo del hospital ----------

def no_mercy():
    im = nueva('#26384b')
    d = pincel(im)
    for y in filas(8):
        for x in range(0, PARED, 8):
            q = igual(y, x, 3).random()
            c = '#2d4257' if q < .2 else '#223244' if q < .42 else '#26384b'
            caja(d, x, y, x + 7, y + 7, c)
            linea(d, x, y, x + 6, y, mezcla(c, '#8fb6cc', .16))
            linea(d, x + 7, y, x + 7, y + 7, '#192637')
            linea(d, x, y + 7, x + 7, y + 7, '#192637')
    pintar(im, (manchas(14, 30, 17, 3) > .74) & (tramado() > .5), '#1f2f40')
    d = pincel(im)
    for x, y in ((24, 64), (104, 88), (136, 136), (56, 120)):   # azulejos que faltan
        caja(d, x, y, x + 6, y + 6, '#17222f')
        caja(d, x, y, x + 6, y, '#0f1822')
    caja(d, 0, 33, PARED - 1, 37, '#1f7f86')           # la franja de urgencias
    caja(d, 0, 33, PARED - 1, 33, '#58c4c2')
    caja(d, 0, 37, PARED - 1, 37, '#124d58')
    caja(d, 0, 0, PARED - 1, 5, '#5d7688')             # el fluorescente
    caja(d, 0, 0, PARED - 1, 0, '#8fa9b8')
    caja(d, 0, 2, PARED - 1, 3, '#eafcff')
    caja(d, 0, 6, PARED - 1, 6, '#0f1822')
    for x in range(44, PARED, 76):
        caja(d, x, 1, x + 5, 5, '#3c5364')
        caja(d, x, 1, x + 5, 1, '#7e98a8')
    zocalo(im, '#1a2a3a', '#4f8f98', '#0f1822')
    canto(im, ('#0f1822', '#c3d6df', '#8aa4b2', '#4b6373'), 32,
          lambda d, y: [caja(d, PARED + 1, y + 4, PARED + 2, y + 9, '#3c5364'), caja(d, PARED + 1, y + 4, PARED + 1, y + 9, '#eafcff')])
    luz = resplandor((PARED, LUZ), 60, 4, 160, 58, '#bfefff', 1, True)
    return im, luz


def cosa_no_mercy():
    """El monitor del pulso (la linea la dibuja la aplicacion), el botiquin de pared, un suero que gotea y un extintor."""
    cuadros = []
    for n in range(4):
        im, d = cosa()
        caja(d, 45, 2, 50, 8, '#5d7688')
        caja(d, 32, 8, 63, 34, '#9fb4c0')               # el monitor
        caja(d, 32, 8, 63, 8, '#d3e2ea')
        caja(d, 63, 9, 63, 34, '#6c8391')
        caja(d, 34, 11, 61, 28, '#06201f')
        for x in range(37, 61, 6):
            linea(d, x, 11, x, 28, '#0b302d')
        for y in range(14, 28, 5):
            linea(d, 34, y, 61, y, '#0b302d')
        caja(d, 35, 31, 37, 32, '#ff5a5a' if n % 2 else '#7a2a30')
        for x in (41, 45, 49):
            caja(d, x, 31, x + 1, 32, '#5d7688')
        caja(d, 54, 30, 60, 33, '#33424e')
        caja(d, 36, 42, 59, 62, '#e6eef2')              # el botiquin
        caja(d, 36, 42, 59, 42, '#ffffff')
        caja(d, 58, 43, 59, 62, '#a9bcc7')
        caja(d, 36, 61, 59, 62, '#b9cad3')
        caja(d, 45, 45, 50, 58, '#e03c48')
        caja(d, 41, 49, 54, 54, '#e03c48')
        caja(d, 57, 51, 57, 53, '#4b6373')
        linea(d, 13, 6, 13, 66, '#8fa9b8')              # el suero
        linea(d, 14, 6, 14, 66, '#4b6373')
        caja(d, 7, 6, 20, 6, '#8fa9b8')
        caja(d, 6, 66, 21, 67, '#4b6373')
        poli(d, [(5, 9), (12, 9), (12, 25), (9, 28), (8, 28), (5, 25)], '#cfeef4')
        caja(d, 5, 14, 12, 25, '#7fc6da')
        caja(d, 6, 10, 6, 24, '#f4ffff')
        caja(d, 8, 29, 9, 30, '#dfeef2')
        caja(d, 8, 31 + n * 2, 8, 32 + n * 2, '#7fd8ee')
        linea(d, 8, 39, 8, 58, '#a9d8e4')
        caja(d, 76, 24, 87, 58, '#d2303c')              # el extintor
        elipse(d, 76, 20, 87, 30, '#d2303c')
        caja(d, 77, 25, 78, 57, '#ff7a78')
        caja(d, 86, 25, 87, 58, '#8f1d2a')
        caja(d, 78, 36, 85, 46, '#f2e8d8')
        caja(d, 79, 38, 84, 38, '#8f1d2a')
        caja(d, 79, 41, 84, 41, '#8f1d2a')
        caja(d, 80, 15, 83, 20, '#2b3640')
        caja(d, 76, 13, 87, 15, '#2b3640')
        linea(d, 87, 16, 91, 22, '#2b3640', 2)
        linea(d, 91, 22, 91, 40, '#2b3640', 2)
        cuadros.append(contorno(im))
    return cuadros


# ---------- El metro ----------

def el_metro():
    im = nueva('#2a3a40')
    d = pincel(im)
    for y in filas(8):
        for x in range(-8 if ((y - TOPE) // 8) % 2 else 0, PARED, 16):
            q = igual(y, x, 11).random()
            c = '#31444b' if q < .22 else '#253338' if q < .46 else '#2a3a40'
            caja(d, x, y, x + 15, y + 7, c)
            linea(d, x + 1, y + 1, x + 13, y + 1, mezcla(c, '#9fc0c4', .2))
            linea(d, x, y, x, y + 7, '#192428')
            linea(d, x, y, x + 15, y, '#192428')
    mugre = manchas(10, 34, 19, 3)
    pintar(im, (mugre > .68) & (tramado() > .5), '#212d31')
    pintar(im, (mugre > .78) & (tramado() > .3), '#1b2528')
    d = pincel(im)
    for x in range(0, PARED, 4):                       # la cenefa de mosaico
        caja(d, x, 32, x + 3, 38, ('#1d6d6a', '#247f7a')[x // 4 % 2])
        caja(d, x, 34, x + 1, 36, ('#d9cfa8', '#4fb0a6')[x // 4 % 2])
        caja(d, x + 3, 32, x + 3, 38, '#134645')
    caja(d, 0, 31, PARED - 1, 31, '#7fd0c4')
    caja(d, 0, 39, PARED - 1, 39, '#10302f')
    for y, c, luz, som in ((0, '#59686d', '#94a7ab', '#2f3b3f'), (6, '#6d5140', '#a88468', '#3c2b24')):   # las tuberias
        caja(d, 0, y, PARED - 1, y + 4, c)
        caja(d, 0, y + 1, PARED - 1, y + 1, luz)
        caja(d, 0, y + 4, PARED - 1, y + 4, som)
    for x in range(28, PARED, 52):
        caja(d, x, 0, x + 3, 11, '#39474b')
        caja(d, x, 0, x, 11, '#8a9ca0')
    caja(d, 0, 11, PARED - 1, 11, '#141d20')
    zocalo(im, '#1a2326', '#d2a53a', '#0f1618')
    for x in range(0, PARED, 6):
        caja(d, x, ALTO - 28, x + 3, ALTO - 27, '#8a6d2c')
    canto(im, ('#0f1618', '#5fb7ad', '#2f7a76', '#1a4746'), 16, lambda d, y: clavo(d, PARED + 2, y + 6, '#a5e6dc', '#123433'))
    luz = resplandor((PARED, LUZ), 80, 6, 150, 50, '#ffeebc', .55, True)
    return im, luz


def cosa_el_metro():
    """El reloj del anden (las agujas las pone la aplicacion: es la hora de verdad), el plano de la linea y la salida."""
    im, d = cosa()
    caja(d, 46, 0, 49, 8, '#39474b')
    caja(d, 46, 0, 46, 8, '#8a9ca0')
    elipse(d, 32, 7, 63, 38, '#39474b')
    elipse(d, 33, 8, 62, 37, '#8a9ca0')
    elipse(d, 34, 9, 61, 36, '#1d292d')
    elipse(d, 35, 10, 60, 35, '#f3ead0')
    for k in range(12):
        a = k * math.pi / 6
        x, y = 47.5 + math.sin(a) * 10.4, 22.5 - math.cos(a) * 10.4
        caja(d, round(x), round(y), round(x) + (k % 3 == 0), round(y) + (k % 3 == 0), '#2a2620' if k % 3 == 0 else '#8f8468')
    caja(d, 32, 44, 63, 56, '#e9dcb4')
    caja(d, 32, 44, 63, 44, '#fff6d8')
    caja(d, 33, 45, 62, 55, '#1f7f7a')
    texto(im, 48, 45, 'MERCY', '#fff6d8', centro=True)
    caja(d, 3, 8, 24, 64, '#e9dcb4')                    # el plano de la linea
    caja(d, 3, 8, 24, 8, '#fff6d8')
    caja(d, 24, 9, 24, 64, '#a89c78')
    caja(d, 5, 10, 22, 14, '#c4392f')
    caja(d, 9, 18, 10, 60, '#c4392f')
    for y in range(19, 62, 8):
        elipse(d, 7, y - 2, 12, y + 3, '#2a2620')
        elipse(d, 8, y - 1, 11, y + 2, '#fffaf0')
        caja(d, 15, y, 15 + (y * 7) % 6, y + 1, '#8f8468')
    caja(d, 70, 20, 93, 32, '#0f5a3c')                  # la salida
    caja(d, 70, 20, 93, 20, '#3fae7a')
    texto(im, 82, 21, 'EXIT', '#e9fff2', centro=True)
    linea(d, 76, 14, 76, 19, '#59686d')
    linea(d, 88, 14, 88, 19, '#59686d')
    poli(d, [(82, 38), (88, 45), (84, 45), (84, 54), (80, 54), (80, 45), (76, 45)], '#e9dcb4')
    return [contorno(im)]


# ---------- Dead Air: el hangar ----------

def dead_air():
    im = nueva('#3b2f3d')
    d = pincel(im)
    for y in filas(32):
        for x in range(0, PARED, 32):
            q = igual(y, x, 23).random()
            c = '#443645' if q < .34 else '#342936' if q < .6 else '#3b2f3d'
            caja(d, x, y, x + 31, y + 31, c)
            linea(d, x + 1, y + 1, x + 30, y + 1, mezcla(c, '#c8948a', .24))
            linea(d, x + 1, y + 1, x + 1, y + 30, mezcla(c, '#c8948a', .12))
            linea(d, x, y, x + 31, y, '#241b28')
            linea(d, x, y, x, y + 31, '#241b28')
            for a, b in ((3, 3), (28, 3), (3, 28), (28, 28), (15, 3), (15, 28)):
                clavo(d, x + a, y + b, '#6f575e', '#241b28')
    hollin = manchas(20, 26, 29, 3)
    pintar(im, (hollin > .66) & (tramado() > .55), '#30252f')
    pintar(im, (hollin < .26) & (tramado() > .6), '#4c3a42')
    d = pincel(im)
    caja(d, 0, 0, PARED - 1, 7, '#1b151e')             # la franja de peligro
    for x in range(-8, PARED, 12):
        poli(d, [(x + 5, 1), (x + 10, 1), (x + 5, 6), (x, 6)], '#d99a2b')
        linea(d, x + 5, 1, x + 10, 1, '#ffcf5c')
    zocalo(im, '#291f2b', '#a8703f', '#19121c')
    canto(im, ('#19121c', '#d08a52', '#9a5f3c', '#553428'), 16, lambda d, y: elipse(d, PARED + 1, y + 5, PARED + 3, y + 8, '#2e1d1c'))
    luz = resplandor((PARED, LUZ), 80, 8, 80, 60, '#ffb02e', 1, True)
    return im, luz


def cosa_dead_air():
    """El radar de la torre (el barrido lo mueve la aplicacion), la puerta de embarque y el hacha de emergencia."""
    cuadros = []
    for n in range(2):
        im, d = cosa()
        caja(d, 31, 10, 64, 47, '#6a5560')              # el radar
        caja(d, 31, 10, 64, 10, '#a08590')
        caja(d, 64, 11, 64, 47, '#43353f')
        elipse(d, 33, 12, 62, 41, '#1a1f1c')
        elipse(d, 34, 13, 61, 40, '#0b2e20')
        for radio in (13, 9, 5):
            d.ellipse((47.5 - radio, 26.5 - radio, 47.5 + radio, 26.5 + radio), outline=(*rgb('#1c6a44'), 255))
        linea(d, 48, 14, 48, 39, '#1c6a44')
        linea(d, 35, 27, 60, 27, '#1c6a44')
        caja(d, 34, 43, 36, 44, '#ff5a4a' if n else '#6a2a2a')
        caja(d, 39, 43, 41, 44, '#7dff9a')
        for x in (52, 56, 60):
            caja(d, x, 43, x + 1, 44, '#c7b0b8')
        caja(d, 36, 48, 59, 52, '#4c3c48')
        caja(d, 40, 53, 55, 60, '#5b4854')
        caja(d, 40, 53, 40, 60, '#8a707c')
        caja(d, 3, 18, 26, 44, '#f0b92c')               # la puerta de embarque
        caja(d, 3, 18, 26, 18, '#ffe08a')
        caja(d, 26, 19, 26, 44, '#b0801c')
        texto(im, 15, 17, 'GATE', '#1b151e', centro=True)
        texto(im, 15, 25, '4', '#1b151e', 16, centro=True)
        for x in (8, 21):
            linea(d, x, 8, x, 17, '#6a5560')
        caja(d, 72, 16, 90, 58, '#b82f2c')              # el hacha
        caja(d, 72, 16, 90, 16, '#ef6a58')
        caja(d, 90, 17, 90, 58, '#7a1c20')
        caja(d, 74, 19, 88, 55, '#5a1a20')
        for k in range(28):
            caja(d, 78 + k * .2, 24 + k, 79 + k * .2, 24 + k, '#c9955a')
        poli(d, [(76, 23), (82, 21), (87, 22), (87, 30), (82, 28), (78, 30)], '#c9d3da')
        poli(d, [(84, 21), (88, 22), (88, 31), (85, 29)], '#e24a3c')
        linea(d, 75, 48, 84, 20, '#e6b8b0', 1, 90)
        cuadros.append(contorno(im))
    return cuadros


# ---------- Blood Harvest: las tablas del granero ----------

def blood_harvest():
    im = nueva('#4a2023')
    d = pincel(im)
    xs = 0
    for k in range(20):
        r = random.Random(60 + k)
        w = r.choice((9, 10, 11, 12))
        c = r.choice(('#4a2023', '#54262a', '#421b20', '#4e2325', '#5a2a2b'))
        caja(d, xs, 0, xs + w - 1, ALTO, c)
        caja(d, xs, 0, xs, ALTO, mezcla(c, '#d07a5c', .22))
        caja(d, xs + w - 1, 0, xs + w - 1, ALTO, '#200e11')
        caja(d, xs + w - 2, 0, xs + w - 2, ALTO, mezcla(c, '#200e11', .4))
        for _ in range(5):                              # la veta
            gx, gy, largo = xs + r.randint(2, w - 4), r.randint(0, BALDOSA), r.randint(9, 26)
            for q in range(largo):
                for y in range((TOPE + gy + q) % BALDOSA, ALTO, BALDOSA):
                    caja(d, gx, y, gx, y, mezcla(c, '#200e11', .35))
        if r.random() < .35:                            # un nudo
            for y in range((TOPE + r.randint(0, BALDOSA - 4)) % BALDOSA, ALTO, BALDOSA):
                caja(d, xs + w // 2 - 1, y, xs + w // 2 + 1, y + 2, '#2c1315')
                caja(d, xs + w // 2, y + 1, xs + w // 2, y + 1, '#6d3a34')
        for y in filas(32):
            clavo(d, xs + w // 2, y + 6, '#a07a6a', '#200e11')
        xs += w
    gastada = manchas(7, 30, 37, 3)
    pintar(im, (gastada > .72) & (tramado() > .5), '#66332f')
    d = pincel(im)
    caja(d, 0, 0, PARED - 1, 8, '#5f4229')             # la viga, con paja encima
    caja(d, 0, 0, PARED - 1, 1, '#94693f')
    caja(d, 0, 8, PARED - 1, 9, '#200e11')
    r = random.Random(5)
    for _ in range(9):
        gx = r.randint(0, PARED)
        linea(d, gx, 4, gx + r.randint(8, 22), 4 + r.randint(-1, 1), '#4a3220')
    for x in range(0, PARED, 3):
        if r.random() < .6:
            linea(d, x, 0, x + r.randint(-3, 3), r.randint(2, 6), r.choice(('#c79a3c', '#e6bd5c', '#8f6a26')))
    zocalo(im, '#33191b', '#c79a3c', '#1c0c0f')
    canto(im, ('#200e11', '#d8c4ae', '#ab9582', '#6a5650'), 32, lambda d, y: clavo(d, PARED + 2, y + 6, '#5a4a48', '#8a7668'))
    luz = resplandor((PARED, LUZ), 60, 8, 130, 52, '#ff9a4a', .55, True)
    return im, luz


def cosa_blood_harvest():
    """Un farol que se mece, la horca y la herradura, y un cuervo que mira."""
    cuadros = []
    for n in range(8):
        im, d = cosa()
        a = math.sin(n * math.tau / 8) * .16
        cos, sen = math.cos(a), math.sin(a)

        def gira(x, y):
            return 48 + (x - 48) * cos - (y - 4) * sen, 4 + (x - 48) * sen + (y - 4) * cos

        def figura(puntos, c):
            poli(d, [gira(*p) for p in puntos], c)

        for y in range(4, 20, 3):
            p = gira(48, y)
            caja(d, round(p[0]) - (y // 3) % 2, round(p[1]), round(p[0]), round(p[1]) + 1, '#a08a78')
        figura([(42, 20), (54, 20), (52, 25), (44, 25)], '#7a3a2a')
        figura([(45, 17), (51, 17), (52, 20), (44, 20)], '#a85a3c')
        figura([(41, 25), (55, 25), (55, 28), (41, 28)], '#8f4a34')
        figura([(42, 28), (54, 28), (56, 36), (54, 44), (42, 44), (40, 36)], '#ffb648')
        figura([(44, 29), (52, 29), (53, 36), (52, 43), (44, 43), (43, 36)], '#ffdc86')
        figura([(48 + (n % 3 - 1), 30), (51, 38), (48, 42), (45, 38)], '#fffbe6')
        for x in (41, 55):
            p, q = gira(x, 27), gira(x, 45)
            linea(d, *p, *q, '#5a2c22')
        figura([(41, 44), (55, 44), (57, 50), (39, 50)], '#8f4a34')
        figura([(39, 50), (57, 50), (57, 52), (39, 52)], '#5a2c22')
        p, q = gira(41, 45), gira(55, 45)
        linea(d, *p, *q, '#d08a5c')
        caja(d, 7, 26, 8, 68, '#9a7244')                # la horca
        caja(d, 7, 26, 7, 68, '#c79a62')
        for x in (2, 7, 12):
            linea(d, x, 8, x, 24, '#b9c2c9')
            linea(d, x + 1, 9, x + 1, 24, '#6d7880')
        caja(d, 2, 23, 13, 25, '#8a959d')
        d.arc((14, 24, 27, 42), 125, 415, fill=(*rgb('#8f9aa2'), 255), width=3)   # la herradura
        for x, y in ((15, 29), (15, 34), (26, 29), (26, 34), (20, 25)):
            caja(d, x, y, x, y, '#2b3036')
        caja(d, 20, 21, 21, 24, '#c9b48a')
        caja(d, 72, 48, 92, 50, '#7a5a38')              # el cuervo en su percha
        caja(d, 72, 48, 92, 48, '#a8804f')
        gira_cabeza = n in (3, 4)
        poli(d, [(76, 40), (80, 32), (88, 34), (90, 42), (86, 47), (79, 47)], '#1b1a2c')
        poli(d, [(86, 40), (94, 46), (87, 47)], '#1b1a2c')
        poli(d, [(81, 36), (88, 37), (89, 44), (84, 45)], '#2d2c46')
        elipse(d, 75, 26, 84, 35, '#1b1a2c')
        if gira_cabeza:
            poli(d, [(83, 29), (89, 31), (83, 33)], '#c98f3a')
            caja(d, 81, 29, 81, 30, '#ffe9a0')
        else:
            poli(d, [(76, 29), (70, 31), (76, 33)], '#c98f3a')
            caja(d, 78, 29, 78, 30, '#ffe9a0')
        caja(d, 80, 47, 80, 48, '#c98f3a')
        caja(d, 84, 47, 84, 48, '#c98f3a')
        cuadros.append(contorno(im))
    return cuadros


# ---------- The Last Stand: la caseta del faro ----------

def last_stand():
    im = nueva('#21384a')
    d = pincel(im)
    for y in filas(8):
        r = igual(y, 0, 41)
        c = r.choice(('#21384a', '#1e3343', '#253e50', '#203646'))
        caja(d, 0, y, PARED - 1, y + 7, c)
        linea(d, 0, y, PARED - 1, y, mezcla(c, '#8fc0c8', .26))
        linea(d, 0, y + 6, PARED - 1, y + 6, mezcla(c, '#101d28', .45))
        linea(d, 0, y + 7, PARED - 1, y + 7, '#101d28')
        x = r.randint(20, 90)
        while x < PARED:
            linea(d, x, y + 1, x, y + 6, '#162734')
            clavo(d, x - 3, y + 3, '#7d9aa3', '#162734')
            clavo(d, x + 3, y + 3, '#7d9aa3', '#162734')
            x += r.randint(60, 110)
    sal = manchas(12, 10, 43, 3)
    pintar(im, (sal > .72) & (tramado() > .55), '#2d4a5c')
    pintar(im, (sal < .24) & (tramado() > .6), '#1a2e3c')
    d = pincel(im)
    caja(d, 0, 0, PARED - 1, 3, '#2c4657')             # el alero y la cuerda
    caja(d, 0, 0, PARED - 1, 0, '#6d99a3')
    caja(d, 0, 4, PARED - 1, 4, '#101d28')
    for x in range(PARED):
        t = (x % 40) / 40
        y = 4 + round(5 * 4 * t * (1 - t))
        caja(d, x, y, x, y + 1, '#c9ab74' if (x // 2) % 2 else '#8f7648')
        caja(d, x, y + 2, x, y + 2, '#101d28')
    for x in range(0, PARED, 40):
        caja(d, x - 1, 2, x + 1, 5, '#e3c88e')
    zocalo(im, '#172a38', '#5f8f98', '#0d1822')
    canto(im, ('#0d1822', '#d6e0de', '#aebdbf', '#66787f'))
    a = np.array(im)                                   # las franjas del faro
    for y in range(ALTO):
        if ((y - TOPE) // 16) % 2:
            for x, c in zip(range(PARED + 1, ANCHO), ('#d8525a', '#a8323e', '#5e2130')):
                a[y, x] = (*rgb(c), 255)
    luz = resplandor((PARED, LUZ), 80, 0, 170, 64, '#fff0b8', .8, True)
    return Image.fromarray(a), luz


def cosa_last_stand():
    """Un salvavidas con una gaviota encima, el ancla y la campana."""
    cuadros = []
    for n in range(8):
        im, d = cosa()
        caja(d, 46, 14, 49, 20, '#8a6a42')
        for y in range(20, 54):                          # el salvavidas, en cuatro franjas
            for x in range(31, 65):
                r2 = math.hypot(x - 47.5, y - 36.5)
                if 8 <= r2 <= 16.3:
                    a = math.degrees(math.atan2(y - 36.5, x - 47.5)) % 90
                    rojo = 26 < a < 64
                    luz = (x - 47.5) * -.6 + (y - 36.5) * -.8
                    borde = r2 > 14.8 or r2 < 9
                    c = ('#a82a3a' if borde and luz < 0 else '#ff7a78' if luz > 9 and not borde else '#dc3f4c') if rojo else \
                        ('#a9bcc2' if borde and luz < 0 else '#ffffff' if luz > 6 else '#dfe9ea')
                    caja(d, x, y, x, y, c)
        for k in range(4):                               # la cuerda
            a = math.radians(k * 90)
            x, y = 47.5 + math.cos(a) * 17, 36.5 + math.sin(a) * 17
            caja(d, round(x) - 1, round(y) - 1, round(x) + 1, round(y) + 1, '#d9b878')
        cabeza = 1 if n in (5, 6) else 0                 # la gaviota
        poli(d, [(43, 8), (54, 9), (59, 12), (52, 15), (44, 14), (41, 11)], '#e9f2f2')
        poli(d, [(47, 9), (59, 12), (51, 13)], '#8fa6ae')
        caja(d, 57, 11, 61, 12, '#2b3a44')
        elipse(d, 38, 3 + cabeza, 45, 10 + cabeza, '#ffffff')
        caja(d, 34, 6 + cabeza, 38, 7 + cabeza, '#f0a52e')
        caja(d, 40, 5 + cabeza, 40, 5 + cabeza, '#14202a')
        caja(d, 46, 15, 46, 17, '#f0a52e')
        caja(d, 50, 15, 50, 17, '#f0a52e')
        d.ellipse((10, 6, 18, 14), outline=(*rgb('#8fa9b2'), 255), width=2)   # el ancla
        caja(d, 13, 14, 15, 58, '#6d8791')
        caja(d, 13, 14, 13, 58, '#a9c3cb')
        caja(d, 7, 20, 21, 22, '#6d8791')
        caja(d, 7, 20, 21, 20, '#a9c3cb')
        d.arc((3, 36, 25, 60), 15, 165, fill=(*rgb('#6d8791'), 255), width=3)
        poli(d, [(2, 44), (8, 47), (3, 53)], '#6d8791')
        poli(d, [(26, 44), (20, 47), (25, 53)], '#6d8791')
        va = round(math.sin(n * math.tau / 8) * 1.2)     # la campana
        caja(d, 74, 14, 90, 16, '#6a5236')
        caja(d, 74, 14, 90, 14, '#977850')
        poli(d, [(79 + va, 18), (85 + va, 18), (87 + va, 28), (90 + va, 33), (74 + va, 33), (77 + va, 28)], '#d99a2b')
        caja(d, 79 + va, 19, 80 + va, 29, '#ffe08a')
        caja(d, 74 + va, 33, 90 + va, 34, '#9a6a1c')
        caja(d, 81 + va * 2, 35, 83 + va * 2, 37, '#6a4a18')
        linea(d, 82 + va * 2, 38, 82 + va, 56, '#d9c39a')
        caja(d, 81 + va, 57, 83 + va, 60, '#c9ab74')
        cuadros.append(contorno(im))
    return cuadros


PAREDES = {'dead_center': (dead_center, cosa_dead_center), 'dark_carnival': (dark_carnival, cosa_dark_carnival), 'swamp_fever': (swamp_fever, cosa_swamp_fever),
           'hard_rain': (hard_rain, cosa_hard_rain), 'the_parish': (the_parish, cosa_the_parish), 'no_mercy': (no_mercy, cosa_no_mercy),
           'el_metro': (el_metro, cosa_el_metro), 'dead_air': (dead_air, cosa_dead_air), 'blood_harvest': (blood_harvest, cosa_blood_harvest),
           'last_stand': (last_stand, cosa_last_stand)}


def claridad(c):
    """Luminancia relativa (WCAG) de colores 0-255."""
    v = np.asarray(c, float) / 255
    v = np.where(v <= .04045, v / 12.92, ((v + .055) / 1.055) ** 2.4)
    return v @ np.array([.2126, .7152, .0722])


def oscura(nombre, im):
    """El menu se escribe en blanco sobre la parte que se repite: ahi el contraste no baja de 5.5 a 1 (el minimo accesible es 4.5)."""
    zona = np.array(im)[TOPE:TOPE + BALDOSA, :PARED, :3]
    peor = np.percentile(claridad(zona), 99.5)
    contraste = (claridad(np.array(rgb('#f4f7fd'))) + .05) / (peor + .05)
    assert contraste >= 5.5, f'{nombre}: el texto del menu se queda en {contraste:.1f}:1'
    return contraste


def montar(pared, luz, colgado, ancho, alto):
    """Como se ve en la aplicacion: remate, baldosas y zocalo, y lo que cuelga."""
    r = nueva('#0c111b', (ancho, alto))
    for y in range(TOPE, alto, BALDOSA):
        r.paste(pared.crop((0, TOPE, ancho, TOPE + BALDOSA)), (0, y))
    r.paste(pared.crop((0, 0, ancho, TOPE)), (0, 0))
    r.paste(pared.crop((0, ALTO - PIE, ancho, ALTO)), (0, alto - PIE))
    capa = nueva(tam=(ancho, alto))
    capa.paste(luz.crop((0, 0, ancho, LUZ)), (0, 0))
    r.alpha_composite(capa)
    for y in range(0, alto, BALDOSA):
        r.paste(pared.crop((PARED, TOPE, ANCHO, TOPE + BALDOSA)), (ancho - CANTO, y))
    c = colgado[0] if ancho > 90 else colgado[0].crop(((COSA[0] - CENTRO) // 2, 0, (COSA[0] + CENTRO) // 2, COSA[1]))
    r.alpha_composite(c, ((ancho - CANTO - c.width) // 2, alto - 170))
    return r


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument('--solo', nargs='*', choices=PAREDES)
    p.add_argument('--hoja', type=pathlib.Path)
    a = p.parse_args()
    vistas = []
    for nombre, (pared, cuelga) in PAREDES.items():
        if a.solo and nombre not in a.solo:
            continue
        im, luz = pared()
        cuadros = cuelga()
        destino = SALIDA / nombre
        im.convert('RGB').save(destino / 'pared.png', optimize=True)
        luz.save(destino / 'pared-luz.png', optimize=True)
        tira(cuadros).save(destino / 'colgado.png', optimize=True)
        print(f'{nombre}: texto {oscura(nombre, im):.1f}:1, {len(cuadros)} cuadros')
        vistas += [montar(im, luz, cuadros, 122, 360), montar(im, luz, cuadros, 36, 360)]
    if a.hoja:
        ancho = sum(v.width + 6 for v in vistas[:10])
        hoja = Image.new('RGB', (ancho * 2, -(-len(vistas) // 10) * 366 * 2), '#05070d')
        x = y = 0
        for i, v in enumerate(vistas):
            if i % 10 == 0 and i:
                x, y = 0, y + 732
            hoja.paste(v.convert('RGB').resize((v.width * 2, v.height * 2), 0), (x, y))
            x += (v.width + 6) * 2
        hoja.save(a.hoja)


if __name__ == '__main__':
    main()
