"""Las siluetas de infectados comunes de los escenarios de Inicio (arte original de EITO, dibujado por este archivo).

Son gente cualquiera a contraluz: solo la forma, sin caras, heridas ni ningun personaje del juego (DU7 y DU36). La aplicacion
les pone el color del sitio y el filo de luz (Infrastructure/Scenes/Commons.cs).

Cada tamano es una tira de una sola fila (comunes-<alto>.png): por cada cuerpo de CUERPOS, los cuadros de ACCIONES en ese orden. Miran a la derecha y
los pies tocan la ultima fila.

Uso:  python scripts/arte/comunes.py [--hoja hoja.png]
"""
import argparse
import math
import pathlib

import numpy as np
from PIL import Image, ImageDraw

SALIDA = pathlib.Path(__file__).resolve().parents[2] / 'src/ModLoader.App/Assets/Escenas/cosas'
TAMANOS = (8, 11, 17, 22, 27, 44)                          # altura de un adulto en pixeles, segun lo lejos que este
ACCIONES = dict(camina=8, espera=4, golpea=4, corre=8)
CUERPOS = 5
FINO = 12                                                  # se dibuja asi de grande y se reduce sin suavizar


def hacia(p, angulo, largo):
    """Desde p, `largo` en la direccion `angulo` (grados: 0 hacia abajo, 90 hacia delante)."""
    a = math.radians(angulo)
    return p[0] + math.sin(a) * largo, p[1] + math.cos(a) * largo


def onda(f, desfase=0.0):
    return math.sin(2 * math.pi * (f + desfase))


def pose(cuerpo, accion, f):
    """Angulos del cuerpo en el momento f (0-1): inclinacion, cabeza, dos brazos y dos piernas (cada uno, arriba y codo o rodilla)."""
    s, c = onda(f), onda(f, .25)
    if accion == 'camina':
        paso = [(22, 30), (20, 24), (16, 34), (21, 28), (15, 20)][cuerpo]
        arrastra = [.55, .9, .4, .95, .8][cuerpo]
        piernas = [(paso[0] * s, 6 + paso[1] * max(0, c)), (-paso[0] * arrastra * s, 6 + paso[1] * arrastra * max(0, -c))]
        lean = [20, 9, 14, 12, 6][cuerpo] + 3 * onda(2 * f)
        cabeza = [44, 16, -14, 30, 20][cuerpo] + 5 * onda(f, .1)
        brazos = [[(16 - 8 * s, 14), (6 + 8 * s, 10)], [(84 + 6 * s, 8), (72 - 7 * s, 14)], [(78 + 9 * s, 26), (-4, 8)],
                  [(30 - 12 * s, 38), (14 + 12 * s, 34)], [(20 - 10 * s, 10), (-6 + 10 * s, 12)]][cuerpo]
    elif accion == 'corre':
        a = 40
        piernas = [(a * s + 6, 14 + 66 * max(0, c)), (-a * s + 6, 14 + 66 * max(0, -c))]
        lean, cabeza = 24, 14 + 6 * onda(2 * f)
        brazos = [[(86 + 14 * s, 18), (62 - 16 * s, 34)], [(96, 6), (80 + 10 * s, 8)], [(70 + 20 * s, 50), (-34 * s, 60)],
                  [(-38 * s + 8, 70), (38 * s + 8, 70)], [(60 + 16 * s, 40), (40 - 16 * s, 40)]][cuerpo]
    else:                                                    # espera: se balancea sin mover los pies
        piernas = [(15, 8), (-13, 9)]
        lean = [18, 6, 12, 10, 4][cuerpo] + 4 * s
        cabeza = [48, 22, -20, 34, 26][cuerpo] + 8 * onda(f, .15)
        brazos = [[(12 + 3 * s, 12), (3 - 3 * s, 8)], [(24 + 4 * s, 20), (10 - 3 * s, 12)], [(20 + 6 * s, 34), (-2, 6)],
                  [(22 - 4 * s, 40), (12, 30)], [(12 + 3 * s, 10), (-4 - 3 * s, 10)]][cuerpo]
    return lean, cabeza, brazos, piernas


def trazo(d, puntos, grueso):
    for a, b in zip(puntos, puntos[1:]):
        d.line((*a, *b), fill=255, width=max(1, round(grueso)))
    for x, y in puntos:
        r = grueso / 2
        d.ellipse((x - r, y - r, x + r, y + r), fill=255)


def silueta(alto, cuerpo, accion, f):
    """Un cuadro: que pixeles son cuerpo."""
    lado = celda(alto)
    n = lado * FINO
    im = Image.new('L', (n, n), 0)
    d = ImageDraw.Draw(im)
    h = alto * FINO * [1, 1.02, .97, .93, 1.0][cuerpo]
    gordo = [1, .95, 1, .86, 1.45][cuerpo]
    piel = 1.18 if alto < 14 else 1                          # de lejos, los miembros finos se perderian
    muslo, canilla, tronco, braza, ante = .25 * h, .25 * h, .31 * h, .165 * h, .17 * h
    if accion == 'golpea':
        return de_frente(im, d, h, gordo, piel, f, cuerpo, lado)

    lean, cabeza, brazos, piernas = pose(cuerpo, accion, f)
    cadera = (0, 0)
    pies = []
    for a, rodilla in piernas:
        r = hacia(cadera, a, muslo)
        pies.append((r, hacia(r, a - rodilla, canilla)))
    suelo = max(t[1] for _, t in pies) + .03 * h
    ox, oy = n * .44, n - FINO * .5 - suelo

    def m(p):
        return p[0] + ox, p[1] + oy

    hombro = (math.sin(math.radians(lean)) * tronco, -math.cos(math.radians(lean)) * tronco)
    for (r, t) in pies:
        trazo(d, [m(cadera), m(r)], .098 * h * piel * (1.1 if gordo > 1.2 else 1))
        trazo(d, [m(r), m(t)], .078 * h * piel)
        trazo(d, [m(t), m((t[0] + .06 * h, t[1] + .008 * h))], .055 * h * piel)
    for a, codo in brazos[1:] + brazos[:1]:
        e = hacia((hombro[0], hombro[1] + .02 * h), a, braza)
        w = hacia(e, a + codo, ante)
        trazo(d, [m(hombro), m(e)], .07 * h * piel)
        trazo(d, [m(e), m(w)], .058 * h * piel)
    nx, ny = math.cos(math.radians(lean)), math.sin(math.radians(lean))
    ancho_h, ancho_c = .095 * h * gordo, .08 * h * gordo
    d.polygon([m((hombro[0] - nx * ancho_h, hombro[1] - ny * ancho_h)), m((hombro[0] + nx * ancho_h * .8, hombro[1] + ny * ancho_h * .8)),
               m((nx * ancho_c * (1.35 if gordo > 1.2 else 1), ny * ancho_c + .01 * h)), m((-nx * ancho_c, -ny * ancho_c + .01 * h))], fill=255)
    trazo(d, [m(hombro)], ancho_h * 1.7)
    trazo(d, [m(cadera)], ancho_c * 1.9)
    if cuerpo == 3:                                           # falda
        d.polygon([m((-.08 * h, -.05 * h)), m((.08 * h, -.05 * h)), m((.13 * h, .15 * h)), m((-.13 * h, .15 * h))], fill=255)
    if cuerpo == 1:                                           # la camisa rota, por fuera
        d.polygon([m((-.09 * h, -.04 * h)), m((.08 * h, -.02 * h)), m((.05 * h, .07 * h)), m((-.01 * h, .03 * h)), m((-.1 * h, .1 * h))], fill=255)
    k = math.radians(lean + cabeza * .6)
    cuello = (hombro[0] + math.sin(k) * .075 * h, hombro[1] - math.cos(k) * .075 * h)
    crane = (cuello[0] + math.sin(k) * .062 * h + .012 * h, cuello[1] - math.cos(k) * .062 * h)
    trazo(d, [m(hombro), m(cuello)], .07 * h * piel)
    r = .073 * h * (1.08 if alto < 14 else 1)
    cx, cy = m(crane)
    d.ellipse((cx - r, cy - r * 1.12, cx + r, cy + r * 1.05), fill=255)
    if cuerpo == 3:                                           # melena
        d.polygon([(cx - r * 1.05, cy - r * .5), (cx + r * .2, cy - r * 1.1), (cx - r * .3, cy + r * 1.4), (cx - r * 1.8, cy + r * 2.4)], fill=255)
    if cuerpo == 4:                                           # gorra
        d.rectangle((cx - r, cy - r * 1.1, cx + r * 1.8, cy - r * .55), fill=255)
    return reduce(im, lado)


def de_frente(im, d, h, gordo, piel, f, cuerpo, lado):
    """De espaldas o de frente, da igual: golpea con las dos manos."""
    n = lado * FINO
    ox, base = n * .5, n - FINO * .5
    s = onda(f)
    vaiven = .02 * h * onda(f, .1)
    cadera, hombros = base - .5 * h, base - .81 * h
    for lado_ in (-1, 1):
        trazo(d, [(ox + lado_ * .05 * h, cadera), (ox + lado_ * .085 * h, base - .26 * h), (ox + lado_ * .09 * h, base - .03 * h)], .09 * h * piel)
        golpe = max(0, s * lado_)
        hx, hy = ox + vaiven + lado_ * .115 * h * gordo, hombros + .015 * h
        codo = (hx + lado_ * .09 * h, hy - .05 * h + .06 * h * golpe)
        mano = (hx + lado_ * .02 * h, hy - .25 * h + .15 * h * golpe)
        trazo(d, [(hx, hy), codo, mano], .062 * h * piel)
    d.polygon([(ox + vaiven - .13 * h * gordo, hombros), (ox + vaiven + .13 * h * gordo, hombros), (ox + .095 * h * gordo, cadera + .04 * h), (ox - .095 * h * gordo, cadera + .04 * h)], fill=255)
    if cuerpo == 3:
        d.polygon([(ox - .09 * h, cadera), (ox + .09 * h, cadera), (ox + .14 * h, cadera + .18 * h), (ox - .14 * h, cadera + .18 * h)], fill=255)
    r = .075 * h
    cx, cy = ox + vaiven * 1.6 + .02 * h * (cuerpo - 2), hombros - .085 * h
    trazo(d, [(ox + vaiven, hombros), (cx, cy)], .07 * h)
    d.ellipse((cx - r, cy - r * 1.15, cx + r, cy + r * 1.05), fill=255)
    if cuerpo == 3:
        d.polygon([(cx - r * 1.2, cy - r * .3), (cx, cy - r * 1.2), (cx + r * 1.2, cy - r * .3), (cx + r * 1.3, cy + r * 1.8), (cx - r * 1.3, cy + r * 1.8)], fill=255)
    if cuerpo == 4:
        d.rectangle((cx - r * 1.25, cy - r * .75, cx + r * 1.25, cy - r * .3), fill=255)
    return reduce(im, lado)


def celda(alto):
    return round(alto * 1.32)


def reduce(im, lado):
    a = np.asarray(im, dtype=float).reshape(lado, FINO, lado, FINO).mean((1, 3))
    return a > 255 * .44


def tira(alto):
    cuadros = [silueta(alto, c, accion, k / n) for c in range(CUERPOS) for accion, n in ACCIONES.items() for k in range(n)]
    m = np.concatenate(cuadros, axis=1)
    a = np.zeros((*m.shape, 4), np.uint8)
    a[m] = (0, 0, 0, 255)
    return Image.fromarray(a)


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument('--hoja', type=pathlib.Path)
    a = p.parse_args()
    tiras = {}
    for alto in TAMANOS:
        tiras[alto] = tira(alto)
        tiras[alto].save(SALIDA / f'comunes-{alto}.png', optimize=True)
        print(alto, tiras[alto].size, (SALIDA / f'comunes-{alto}.png').stat().st_size)
    if a.hoja:
        por = sum(ACCIONES.values())
        filas = []
        for nombre, k in ((44, 1), (27, 2), (22, 2), (17, 3), (11, 4), (8, 5)):
            t = tiras[nombre]
            lado = t.height
            for c in range(CUERPOS):
                f = t.crop((c * por * lado, 0, (c + 1) * por * lado, lado))
                fondo = Image.new('RGBA', f.size, (232, 160, 110, 255))
                fondo.alpha_composite(f)
                filas.append(fondo.convert('RGB').resize((f.width * k, f.height * k), 0))
        hoja = Image.new('RGB', (max(f.width for f in filas), sum(f.height + 3 for f in filas)))
        y = 0
        for f in filas:
            hoja.paste(f, (0, y))
            y += f.height + 3
        hoja.save(a.hoja)


if __name__ == '__main__':
    main()
