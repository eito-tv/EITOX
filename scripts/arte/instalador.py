"""Arte del instalador (installer/assets/), a partir de la puerta del refugio.

uso: dotnet run scripts/arte/puerta-instalador.cs -- <carpeta>
     python scripts/arte/instalador.py <carpeta>
     (en ingles) dotnet run scripts/arte/puerta-instalador.cs -- <otra carpeta> en
     python scripts/arte/instalador.py <otra carpeta> en

Cada pelicula queda como una tira vertical de cuadros de 300x270 con 256 colores: el instalador solo
tiene que copiar el cuadro que toca. Tambien salen el rotulo EITOX y el arcoiris del boton principal.
En ingles solo cambia el cartel de la salida: sale una tira con ese trozo de cada cuadro, que se pone encima.
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

RAIZ = Path(__file__).resolve().parents[2]
SALIDA = RAIZ / 'installer' / 'assets'
ANCHO, ALTO = 300, 270
FUENTES = RAIZ / 'src/ModLoader.App/Assets/Fonts'
PANEL = '#0C111B'
ARCO = ('#FF4D5E', '#FFB020', '#3DDC84', '#00E5FF', '#8B7BFF')
PELICULAS = ('cerrada', 'abre', 'abierta')
CARTEL = (123, 46, 163, 60)      # el de la salida (CartelX… en installer/escena.iss)


def cuadros(carpeta, nombre):
    crudo = np.fromfile(carpeta / f'{nombre}.raw', np.uint8).reshape(-1, ALTO, ANCHO, 4)
    return crudo[..., 2::-1]


def paleta(peliculas):
    """Los mismos 256 colores para todo, o se notaria el paso de una pelicula a otra."""
    muestra = np.concatenate([p[::max(1, len(p) // 12)] for p in peliculas]).reshape(-1, ANCHO, 3)
    return Image.fromarray(muestra).quantize(256, method=Image.Quantize.MAXCOVERAGE, kmeans=3, dither=Image.Dither.NONE)


def rotulo():
    """EITOX como en la aplicacion: Silkscreen a su tamano (8 pixeles) y la X con el arcoiris."""
    letra = ImageFont.truetype(str(FUENTES / 'Silkscreen-Regular.ttf'), 8)
    lienzo = Image.new('RGB', (26, 5), PANEL)
    pluma = ImageDraw.Draw(lienzo)
    pluma.fontmode = '1'
    pluma.text((0, -4), 'EITO', '#F4F7FD', font=letra)
    x = round(letra.getlength('EITO'))
    molde = Image.new('1', lienzo.size)
    pluma = ImageDraw.Draw(molde)
    pluma.fontmode = '1'
    pluma.text((x, -4), 'X', 1, font=letra)
    ancho = lienzo.width - x
    lienzo.paste(arco(ancho, 5, 1), (x, 0), molde.crop((x, 0, lienzo.width, 5)))
    return lienzo


def arco(ancho, alto, vueltas):
    """El arcoiris de «Jugar». Con vueltas=2 da la vuelta sin que se note la union."""
    colores = np.array([[int(c[i:i + 2], 16) for i in (1, 3, 5)] for c in ARCO], float)
    if vueltas > 1:
        colores = np.concatenate([np.concatenate([colores, colores[:1]])[:-1]] * vueltas + [colores[:1]])
    donde = np.linspace(0, len(colores) - 1, ancho)
    fila = np.stack([np.interp(donde, range(len(colores)), colores[:, c]) for c in range(3)], 1).round().astype(np.uint8)
    return Image.fromarray(np.repeat(fila[None], alto, 0))


def en_ingles(carpeta):
    x0, y0, x1, y1 = CARTEL
    for nombre in PELICULAS:
        p = cuadros(carpeta, nombre)
        tira = Image.open(SALIDA / f'{nombre}.bmp')
        antes = np.asarray(tira.convert('RGB')).reshape(p.shape)
        nueva = np.asarray(Image.fromarray(p.reshape(-1, ANCHO, 3)).quantize(palette=tira, dither=Image.Dither.NONE).convert('RGB')).reshape(p.shape)
        fuera = (antes != nueva).any(-1)
        fuera[:, y0:y1, x0:x1] = False
        print(nombre, len(p), 'cuadros;', fuera.sum(), 'pixeles distintos fuera del cartel')
        trozo = p[:, y0:y1, x0:x1].reshape(-1, x1 - x0, 3)
        Image.fromarray(trozo).quantize(palette=tira, dither=Image.Dither.NONE).save(SALIDA / f'cartel-{nombre}.bmp')


def main(carpeta):
    SALIDA.mkdir(parents=True, exist_ok=True)
    peliculas = {n: cuadros(carpeta, n) for n in PELICULAS}
    colores = paleta(list(peliculas.values()))
    for nombre, p in peliculas.items():
        tira = Image.fromarray(p.reshape(-1, ANCHO, 3)).quantize(palette=colores, dither=Image.Dither.NONE)
        tira.save(SALIDA / f'{nombre}.bmp')
        print(nombre, len(p), 'cuadros')
    rotulo().save(SALIDA / 'rotulo.bmp')
    arco(512, 1, 2).save(SALIDA / 'arco.bmp')


if __name__ == '__main__':
    (en_ingles if sys.argv[2:] == ['en'] else main)(Path(sys.argv[1]))
