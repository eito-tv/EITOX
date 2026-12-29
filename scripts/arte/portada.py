"""Dibujos y capturas de la portada del repositorio (README.md).

uso: python scripts/arte/portada.py <capturas> <capturas de Personalizar> <capturas de los fondos> [Assets/Pixel]

Las capturas salen de `EITOX.exe --screenshots` con datos de prueba (ver docs/screenshots/LEEME.md). La tercera carpeta
lleva un PNG de Inicio por fondo, con el nombre del fondo. Escribe en docs/screenshots/ y docs/portada/.
"""
import sys
from pathlib import Path

from PIL import Image

RAIZ = Path(__file__).resolve().parents[2]
FOTOS = RAIZ / 'docs' / 'screenshots'
ADORNOS = RAIZ / 'docs' / 'portada'
PIXEL = RAIZ / 'src' / 'ModLoader.App' / 'Assets' / 'Pixel'

PANTALLAS = {
    'mis-mods': 'library-selected', 'paquetes': 'package-editor', 'sprays': '4-SprayCreator', 'menu-del-juego': 'menu-musica',
    'reparar': '7-Repair', 'volver-atras': 'repair-1', 'ajustes': 'settings-Pantalla',
}
PERSONALIZAR = {'contornos': 'tools-glows-Easy', 'mira': 'tools-crosshair-Easy', 'frases': 'tools-binds-Easy'}
FONDOS = ['the_parish', 'dark_carnival', 'dead_center', 'swamp_fever', 'no_mercy', 'dead_air', 'hard_rain', 'blood_harvest', 'last_stand', 'el_metro']
ICONOS = ['inicio', 'mods', 'paquetes', 'sprays', 'fondos', 'personalizar', 'reparar', 'ajustes', 'estrella']


def ligera(im):
    """256 colores bastan para la interfaz y pesa la tercera parte."""
    return im.convert('RGB').quantize(256, method=Image.Quantize.MAXCOVERAGE, kmeans=4, dither=Image.Dither.NONE)


def icono(nombre, pixel):
    """La tira de cuadros del menú, al triple y con transparencia."""
    tira = Image.open(pixel / 'menu' / f'{nombre}.png').convert('RGBA')
    lado = tira.height
    cuadros = [tira.crop((x, 0, x + lado, lado)).resize((lado * 3, lado * 3), Image.Resampling.NEAREST) for x in range(0, tira.width, lado)]
    cuadros[0].save(ADORNOS / f'{nombre}.gif', save_all=True, append_images=cuadros[1:], duration=[900] + [130] * (len(cuadros) - 1), loop=0, disposal=2)


def animacion(destino, cuadros, tiempos, ancho=None):
    if ancho:
        cuadros = [c.resize((ancho, round(c.height * ancho / c.width)), Image.Resampling.LANCZOS) for c in cuadros]
    cuadros = [c.convert('RGB').quantize(256, method=Image.Quantize.MAXCOVERAGE, kmeans=4, dither=Image.Dither.NONE) for c in cuadros]
    cuadros[0].save(destino, save_all=True, append_images=cuadros[1:], duration=tiempos, loop=0, optimize=True)


def main(app, personalizar, fondos, pixel=PIXEL):
    FOTOS.mkdir(parents=True, exist_ok=True)
    ADORNOS.mkdir(parents=True, exist_ok=True)
    abre = lambda p: Image.open(p).convert('RGB')
    for destino, origen in PANTALLAS.items():
        ligera(abre(app / f'{origen}.png')).save(FOTOS / f'{destino}.png', optimize=True)
    for destino, origen in PERSONALIZAR.items():
        ligera(abre(personalizar / f'{origen}.png')).save(FOTOS / f'{destino}.png', optimize=True)
    lugares = [abre(fondos / f'{n}.png') for n in FONDOS]
    puerta = [abre(app / f'door-{n}.png') for n in ('cerrada', 'verde', 'abriendo', 'abierta')]
    animacion(ADORNOS / 'entrada.gif', puerta + lugares[:1], [1800, 700, 250, 700, 3500])
    animacion(ADORNOS / 'campanas.gif', lugares, [1700] * len(lugares), 960)
    for n in ICONOS:
        icono(n, pixel)


if __name__ == '__main__':
    main(*(Path(a) for a in sys.argv[1:5]))
