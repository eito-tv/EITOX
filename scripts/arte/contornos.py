"""Figuras de los contornos para «Personalizar» (arte original de EITO, biblioteca EITO Studio).

Recorta de sus tiras lo que cada situacion necesita y lo deja en src/ModLoader.App/Assets/Contornos/<situacion>.png:
cuadros de izquierda a derecha, a tamano nativo, con aire alrededor para el contorno (AIRE) y los pies siempre a la misma
altura desde abajo. El contorno no viene dibujado: lo pinta la aplicacion con el color elegido (Infrastructure/Scenes/GlowCast.cs).

Uso:  python scripts/arte/contornos.py --studio "<biblioteca>/Pixel art/EITO_Studio" [--hoja hoja.png]

DU7 no permite personajes en el arte del programa; Eito pidio los suyos, en pixel art, para esta pantalla (ver DUDAS.md).
"""
import argparse
import json
import pathlib

from PIL import Image

RAIZ = pathlib.Path(__file__).resolve().parents[2]
SALIDA = RAIZ / 'src/ModLoader.App/Assets/Contornos'
AIRE = 5          # sitio para el resplandor
MAXIMO = 12       # cuadros: con mas no se nota y pesa el doble

MANCHA = 60       # puntos: lo suelto mas chico que esto se quita (gotas lejos del cuerpo que ensancharian el dibujo)

# situacion: (carpeta, personaje, animacion, cuadros por segundo o None para los suyos, en grises)
FIGURAS = {
    'survivor': ('supervivientes/coach', 'coach', 'armed_idle', None, False),
    'hurt': ('supervivientes/nick', 'nick', 'incap_idle', None, False),
    'ability': ('supervivientes/rochelle', 'rochelle', 'choked', None, False),
    'survivor_vomit': ('supervivientes/ellis', 'ellis', 'vomited', 7, False),
    'health_high': ('supervivientes/ellis', 'ellis', 'armed_idle', None, False),
    'health_med': ('supervivientes/ellis', 'ellis', 'pistol_idle', None, False),
    'health_low': ('supervivientes/ellis', 'ellis', 'limp', None, False),
    'health_crit': ('supervivientes/ellis', 'ellis', 'scared', 7, False),
    'ghost': ('especiales/hunter', 'hunter', 'idle', None, False),
    'infected': ('especiales/charger', 'charger', 'idle', None, False),
    'infected_vomit': ('supervivientes/louis', 'louis', 'vomited', 7, False),
    'witch_idle': ('especiales/witch', 'witch', 'sit_cry', None, False),
    'witch_angry': ('especiales/witch', 'witch', 'scream', 8, False),
    'item': ('objetos/items', 'items', 'medkit', None, False),
    'item_far': ('objetos/items', 'items', 'pills', None, False),
    'thirdstrike': ('objetos/items', 'items', 'medkit', None, True),
    'corredor': ('especiales/hunter', 'hunter', 'run', 14, False),   # no es una situacion: enseña el retraso de la conexion
}


def gris(im):
    l = im.convert('L')
    return Image.merge('RGBA', (l, l, l, im.getchannel('A')))


def limpia(im):
    """Bordes duros y sin gotas sueltas."""
    alfa = im.getchannel('A').point(lambda v: 255 if v > 127 else 0)
    puntos = alfa.load()
    vistos = set()
    for y in range(im.height):
        for x in range(im.width):
            if puntos[x, y] and (x, y) not in vistos:
                grupo, cola = [], [(x, y)]
                vistos.add((x, y))
                while cola:
                    px, py = cola.pop()
                    grupo.append((px, py))
                    for q in [(px + i, py + j) for i in (-1, 0, 1) for j in (-1, 0, 1)]:
                        if 0 <= q[0] < im.width and 0 <= q[1] < im.height and puntos[q] and q not in vistos:
                            vistos.add(q)
                            cola.append(q)
                if len(grupo) < MANCHA:
                    for q in grupo:
                        puntos[q] = 0
    im = im.copy()
    im.putalpha(alfa)
    return im


def cuadros(studio, datos, carpeta, quien, clave):
    tira = Image.open(studio / carpeta / f'{quien}_{clave}.png').convert('RGBA')
    w = datos['w']
    todos = [tira.crop((n * w, 0, (n + 1) * w, datos['h'])) for n in range(datos['frames'])]
    paso = -(-len(todos) // MAXIMO)
    return [limpia(c) for c in todos[::paso]], datos['fps'] / paso


def main():
    p = argparse.ArgumentParser()
    p.add_argument('--studio', required=True, type=pathlib.Path)
    p.add_argument('--hoja', type=pathlib.Path)
    a = p.parse_args()
    catalogo = {(c['id'], c['key']): c for c in json.loads((a.studio / 'catalogo.json').read_text(encoding='utf-8')) if not c['p'].startswith('duos')}
    SALIDA.mkdir(parents=True, exist_ok=True)
    hechas = []
    for nombre, (carpeta, quien, clave, ritmo, en_gris) in FIGURAS.items():
        lista, fps = cuadros(a.studio, catalogo[quien, clave], carpeta, quien, clave)
        cajas = [c.getchannel('A').getbbox() for c in lista]
        x0, y0 = min(b[0] for b in cajas) - AIRE, min(b[1] for b in cajas) - AIRE
        x1, y1 = max(b[2] for b in cajas) + AIRE, max(b[3] for b in cajas) + AIRE
        tira = Image.new('RGBA', ((x1 - x0) * len(lista), y1 - y0))
        for n, c in enumerate(lista):
            im = Image.new('RGBA', (x1 - x0, y1 - y0))
            im.paste(c, (-x0, -y0))
            tira.paste(gris(im) if en_gris else im, (n * (x1 - x0), 0))
        tira.save(SALIDA / f'{nombre}.png', optimize=True)
        hechas.append(tira)
        print(f'{nombre}: {len(lista)} cuadros a {ritmo or fps:g} por segundo, {x1 - x0}x{y1 - y0}, pies en {y1 - AIRE} de {catalogo[quien, clave]["h"]}')
    if a.hoja:
        hoja = Image.new('RGBA', (max(t.width for t in hechas), sum(t.height for t in hechas)), (24, 30, 44, 255))
        y = 0
        for t in hechas:
            hoja.alpha_composite(t, (0, y))
            y += t.height
        hoja.save(a.hoja)


if __name__ == '__main__':
    main()
