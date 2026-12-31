"""Arte del refugio para la interfaz de EITOX en pixel art (arte original de EITO).

Escribe en src/ModLoader.App/Assets/Pixel/ tiras PNG (cuadros de izquierda a derecha) a tamano nativo:
  menu/     iconos de 16x16 de las secciones, con su animacion
  temas/    iconos de 16x16 de lo que se cambia en Personalizar
  objetos/  objetos del refugio con un reflejo que pasa de vez en cuando (22 cuadros)
            y lo que hacen cuando se les acerca el puntero (-accion)
  escenas/  los escenarios de EITO Studio en capas: cielo, lo que se mueve y edificios
  vida/     lo que pasa por ellos: cuervos, un avion, el helicoptero; y los casquillos que celebran un paquete
  ladrillo.png  pared muy oscura para el fondo de la ventana

Uso:  python scripts/arte/refugio.py --studio "<biblioteca>/Pixel art/EITO_Studio" [--hoja hoja.png]

Reglas: solo objetos y escenarios (DU7: sin personajes, infectados especiales ni logos del juego); la aplicacion
los dibuja a escala entera y al vecino mas cercano (Infrastructure/PixelArt.cs); nada de suavizados.
"""
import argparse
import math
import pathlib
import random

from PIL import Image, ImageChops, ImageDraw

RAIZ = pathlib.Path(__file__).resolve().parents[2]
SALIDA = RAIZ / 'src/ModLoader.App/Assets/Pixel'
BAYER = [[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]
COLORES = dict(k='#05070d', w='#f4f7fd', g='#a3b0c2', d='#64718a', m='#35415a', r='#ff4d5e', R='#a32633', y='#ffb020', Y='#a86a10',
               c='#00e5ff', C='#0b7f92', G='#3ddc84', V='#1f8a50', b='#9a6236', B='#5e3a20', e='#d9c9a3', E='#a08f69', l='#fff0c0')

# La pantalla con la portada, para "L4D2 en Steam"
CUADRO = """
................ .GGGGGGGGGGGGGG. .GbbbbbbbbbbbbG. .GbbbbbbbbbbbbG. .GbwwbbbbbrrbbG. .GbwwbbbbrrrrbG. .GbbbbkbbbrrbbG. .GbbbkkkbbbbbbG.
.GbbkkkkkbbkbbG. .GbkkkkkkkkkkbG. .GkkkkkkkkkkkkG. .GGGGGGGGGGGGGG. ......GGGG...... ....vvvvvvvv.... ....vvvvvvvv.... ................"""
# Cada portada: el cielo, la luna, la montana y el sello
PORTADAS = (('#2f5fa8', '#f4f7fd', '#10182c', '#ff4d5e'), ('#7a2f5c', '#ffd166', '#1d0f24', '#00e5ff'), ('#1f6f5b', '#fff0c0', '#0d201c', '#ffb020'),
            ('#a8552f', '#fff0c0', '#2a120d', '#3ddc84'))


def cuadro(n):
    return dibujo(CUADRO, dict(zip('bwkr', PORTADAS[n]), G='#a3b0c2', v='#3ddc84'))


# La linterna del menu, con la luz calida
LUZ = dict(k='#0c111b', g='#64718a', G='#a3b0c2', w='#f4f7fd', y='#ffd65a', r='#ff4d5e')


def rgb(texto):
    return tuple(int(texto[i:i + 2], 16) for i in (1, 3, 5))


def trama(x, y, t):
    """Tramado ordenado: verdadero en una fraccion t de los puntos."""
    return t > (BAYER[y % 4][x % 4] + .5) / 16


def tira(cuadros):
    w, h = cuadros[0].size
    im = Image.new('RGBA', (w * len(cuadros), h))
    for n, c in enumerate(cuadros):
        im.paste(c, (n * w, 0))
    return im


def guardar(im, nombre):
    ruta = SALIDA / nombre
    ruta.parent.mkdir(parents=True, exist_ok=True)
    im.save(ruta, optimize=True)


# ---------- Menu: 16x16 ----------

def rejilla(texto, colores=COLORES):
    filas = texto.split()
    assert len(filas) == 16 and all(len(f) == 16 for f in filas), filas
    im = Image.new('RGBA', (16, 16))
    for y, fila in enumerate(filas):
        for x, c in enumerate(fila):
            if c != '.':
                im.putpixel((x, y), rgb(colores[c]) + (255,))
    return im


def con(im, *puntos):
    """Copia con rectangulos pintados encima: (x0, y0, x1, y1, color); '.' borra."""
    im = im.copy()
    d = ImageDraw.Draw(im)
    for x0, y0, x1, y1, c in puntos:
        d.rectangle((x0, y0, x1, y1), fill=(0, 0, 0, 0) if c == '.' else rgb(COLORES[c]) + (255,))
    return im


def mover(im, dx, dy):
    r = Image.new('RGBA', im.size)
    r.paste(im, (dx, dy))
    return r


PUERTA = rejilla("""
...dddddddddd... ...dykykykykd... ...dgrrrrrrgd... ...dgkgkkgkgd... ...dgkgkkgkgd... ...dggggggggd... ...dgkgkkgkgd... ...dwwwwwwwwd...
...dgrrrrrrgd... ...dgrwwwwrgd... ...dgrrrrrrgd... ...dggggggggd... ...dgrrRRrrgd... ...dgRrrrrRgd... ..gggggggggggg.. ................""")
MUNICION = rejilla("""
................ ...y...y...y.... ..yey.yey.yey... ..yyy.yyy.yyy... ..yYy.yYy.yYy... ..yYy.yYy.yYy... ..yYy.yYy.yYy... .ddddddddddddd..
.dgggggggggggd.. .dmmmmmmmmmmmd.. .dmGGGmmmmmmmd.. .dmmmmmmmmmmmd.. .dmmmmmmmmmmmd.. .ddddddddddddd.. ................ ................""")
CAJA = rejilla("""
................ ................ ..bbbbbbbbbbbb.. .beeeeeeeeeeeeb. .bEEEEEEEEEEEEb. .bbbbbbbbbbbbbb. .bBbBBBBBBBBbBb. .bBbbBBBBBBbbBb.
.bBBbbBBBBbbBBb. .bBBBbbBBbbBBBb. .bBBBBbbbbBBBBb. .bBBBbbBBbbBBBb. .bBBbbBBBBbbBBb. .bbbbbbbbbbbbbb. ................ ................""")
LATA = rejilla("""
......ww........ ......ww........ .....gggg....... .....gggg....... ....dddddd...... ....cccccc...... ....cwcccC...... ....cwcccC......
....wwwwww...... ....wrrrrg...... ....wwwwww...... ....cwcccC...... ....cwcccC...... ....cccccC...... ....dddddd...... ................""")
TELE = rejilla("""
....g......g.... .....g....g..... ......g..g...... .bbbbbbbbbbbbbb. .bkkkkkkkkkbbBb. .bkCCCCCCCkbyBb. .bkCcCCCCCkbbBb. .bkCcCCyCCkbyBb.
.bkCCCyyyCkbbBb. .bkGGGGGGGkbgBb. .bkGGGGGGGkbgBb. .bkkkkkkkkkbbBb. .bbbbbbbbbbbbbb. ...B........B... ...B........B... ................""")
MIRA = rejilla("""
................ .......rr....... .......rr....... ....gggrrggg.... ...g...rr...g... ..g..........g.. ..g..........g.. .rrrr..ww..rrrr.
.rrrr..ww..rrrr. ..g..........g.. ..g..........g.. ...g...rr...g... ....gggrrggg.... .......rr....... .......rr....... ................""")
MIRA_ANCHA = rejilla("""
.......rr....... .......rr....... ................ ....ggg..ggg.... ...g........g... ..g..........g.. ..g..........g.. rr.....ww.....rr
rr.....ww.....rr ..g..........g.. ..g..........g.. ...g........g... ....ggg..ggg.... ................ .......rr....... .......rr.......""")
PERILLAS = rejilla("""
................ ..gg....gg....gg ..gg....gg....gg ..gg....cc....gg ..gg...cwwc...gg ..gg...cwwc...gg ..gg....cc....gg ..rr....gg....gg
.rwwr...gg....gg .rwwr...gg...yy. ..rr....gg..ywwy ..gg....gg..ywwy ..gg....gg...yy. ..gg....gg....gg ..gg....gg....gg ................""")
BOTIQUIN = rejilla("""
................ .....gggggg..... .....g....g..... .rrrrrrrrrrrrrr. .rrrrrrwwrrrrrR. .rrrrrrwwrrrrrR. .rrrrwwwwwwrrrR. .rrrrwwwwwwrrrR.
.rrrrrrwwrrrrrR. .rrrrrrwwrrrrrR. .rrrrrrrrrrrrrR. .rRRRRRRRRRRRRR. .dd..........dd. ................ ................ ................""")
ENGRANE = rejilla("""
................ ......gggg...... ......gggg...... ..gg.gggggg.gg.. ..gggggggggggg.. ...gggddddggg... ..gggdd..ddggg.. gggggd....dggggg
gggggd....dggggg ..gggdd..ddggg.. ...gggddddggg... ..gggggggggggg.. ..gg.gggggg.gg.. ......gggg...... ......gggg...... ................""")
ENGRANE_GIRO = rejilla("""
................ ....gg....gg.... ....ggg..ggg.... ...gggggggggg... .ggggggggggggggg .gggggddddgggg.. ..gggdd..ddggg.. ...ggd....dgg...
...ggd....dgg... ..gggdd..ddggg.. .gggggddddggggg. .gggggggggggggg. ...gggggggggg... ....ggg..ggg.... ....gg....gg.... ................""".replace('.ggggggggggggggg', '.gggggggggggggg.'))
RADIO = rejilla("""
...........g.... ..........g..... .........g...... .dddddddddddddd. .dmmmmmmmmmmmmd. .dmgggmmyyyyymd. .dgkkkgmyYYYymd. .dgkdkgmyyyyymd.
.dgkkkgmmmmmmmd. .dmgggmmgmgmgmd. .dmmmmmmmmmmmmd. .dmmmmmmrrmGGmd. .dddddddddddddd. ..kk........kk.. ................ ................""")

NOTA = rejilla("""
................ .....cccccccccc. .....cccccccccc. .....CC......CC. .....cc......cc. .....cc......cc. .....cc......cc. .....cc......cc.
.....cc......cc. ..ccccc...ccccc. .cwcccc..cwcccc. .cccccC..cccccC. ..cccC....cccC.. ................ ................ ................""")
ESTRELLA = rejilla("""
................ .......yy....... ......ylly...... ......ylly...... .....yllyyy..... yyyyyllllyyyyyyy .yllllllyyyyyyY. ..yyllllyyyyYY..
...yyyyyyyyYY... ...yyyyyyyyyY... ...yyyyyyyyyY... ..yyyyyYYyyyyY.. ..yyyYY..YYyyY.. ..yYY......YYY.. ..Y..........Y.. ................""")
MODOS = rejilla("""
................ .dddddd..dddddd. .drrrrd..dccccd. .drwwrd..dcwCcd. .drwwrd..dccwcd. .drrrrd..dccccd. .dddddd..dddddd. ................
................ .dddddd..dddddd. .dyyyyd..dGGGGd. .dywyyd..dGwwGd. .dyywyd..dGwwGd. .dyyyyd..dGGGGd. .dddddd..dddddd. ................""")
PORTADA = rejilla("""
................ dddddddddddddddd dyyyyyyyyyyyyyyd dyyyyyllllyyyyyd dyyyyllllllyyyyd dykyyllkllykyyyd dkkkylkkkllkkyyd dykyyllkllykyyyd
dkkkykkkkkkkkkyd dkkkykkkkkkkkkyd dkkkkkkkkkkkkkkd dkkkkkkkkkkkkkkd dkkwwwwkkkkkkkkd dkkkkkkkkkkkkkkd dddddddddddddddd ................""")
# Altura de las cinco barras en cada cuadro, como las luces de un equipo de musica.
BARRAS = [(6, 10, 4, 8, 5), (9, 7, 6, 11, 3), (12, 4, 9, 7, 6), (8, 6, 12, 4, 9), (5, 9, 8, 6, 12), (3, 12, 5, 9, 8), (7, 8, 3, 12, 6), (10, 5, 7, 10, 4)]


def barras(alturas):
    im = Image.new('RGBA', (16, 16))
    d = ImageDraw.Draw(im)
    for n, alto in enumerate(alturas):
        for y in range(alto):
            d.rectangle((1 + n * 3, 14 - y, 2 + n * 3, 14 - y), fill=rgb(COLORES['G' if y < 6 else 'y' if y < 10 else 'r']) + (255,))
    return im


def tachada(im):
    """La nota apagada: en gris y con una raya roja."""
    gris = {rgb(COLORES[a]): rgb(COLORES[b]) for a, b in (('c', 'd'), ('C', 'm'), ('w', 'd'))}
    r = Image.new('RGBA', im.size)
    for y in range(16):
        for x in range(16):
            p = im.getpixel((x, y))
            if p[3]:
                r.putpixel((x, y), gris[p[:3]] + (255,))
    return con(r, *[(n, n, n + 1, n, 'r') for n in range(1, 14)])


MANDO = rejilla("""
................ ................ ................ ..dddd....dddd.. .dwwwwddddwwwwd. .dwwwwwwwwwwwwd. dwwddwwwwwwwrwwd dwddddwggwwywGwd
dwwddwwwwwwwcwwd dwwwwwwwwwwwwwwd dwwwwwddddwwwwwd dgwwwd....dwwwgd dggwd......dwggd .dgd........dgd. ..d..........d.. ................""")
CARPETA = rejilla("""
................ ................ .YYYYYY......... YyyyyyyY........ YyyyyyyyYYYYYYY. YyyyyyyyyyyyyyyY YllllllllllllllY YlyyyyyyyyyyyyyY
YlyyyyyyyyyyyyyY YlyyyyyyyyyyyyyY YlyyyyyyyyyyyyyY YlyyyyyyyyyyyyyY YyyyyyyyyyyyyyyY .YYYYYYYYYYYYYY. ................ ................""")
MONITOR = rejilla("""
................ dddddddddddddddd dCCCCCCCCCCCCCCd dCCCCCCCCCCCCCCd dCCCCCCCCCCCCCCd dCCCCCCCCCCCCCCd dCCCCCCCCCCCCCCd dCCCCCCCCCCCCCCd
dCCCCCCCCCCCCCCd dCCCCCCCCCCCCCCd dddddddddddddddd dggggggggggggggd dddddddddddddddd ......dggd...... ....dddddddd.... ................""")


def carpeta(sube):
    """El papel asoma por detras de la tapa."""
    im = con(CARPETA, (4, 5 - sube, 11, 5, 'w'), *([(5, 5 - sube + 1, 9, 5 - sube + 1, 'g')] if sube > 1 else [])) if sube else CARPETA
    return im


def monitor(x):
    """Un paisaje con el sol que cruza."""
    im = con(MONITOR, (1, 7, 14, 9, 'V'), (3, 6, 6, 6, 'V'), (10, 5, 12, 6, 'V'))
    return con(im, (x, 3, x + 1, 4, 'y'))

LINTERNA = rejilla("""
................ ..............yy ............yyyy .......gg.yyyyyy ......gGgyyyyyyw .kkkkkgGwyyyyyww kggggggGwyyyywww kGGGrrgGwyyywwww
kGGGrrgGwyyywwww kggggggGwyyyywww .kkkkkgGwyyyyyww ......gGgyyyyyyw .......gg.yyyyyy ............yyyy ..............yy ................""", LUZ)


def perilla(im, x, sube):
    """Mueve la perilla de una de las tres barras (0, 6 o 11): lo que deja libre vuelve a ser barra."""
    tramo = im.crop((x + 1, 1, x + 5, 15)) if x < 11 else im.crop((12, 1, 16, 15))
    fila = [y for y in range(14) if any(p[3] and p[:3] != rgb(COLORES['g']) for p in (tramo.getpixel((c, y)) for c in range(4)))]
    boton = tramo.crop((0, fila[0], 4, fila[-1] + 1))
    r = im.copy()
    izq = x + 1 if x < 11 else 12
    r.paste((0, 0, 0, 0), (izq, 1, izq + 4, 15))
    barra = 2 + x if x == 0 else 8 if x == 6 else 14
    r.paste(rgb(COLORES['g']) + (255,), (barra, 1, barra + 2, 15))
    r.paste(boton, (izq, 1 + fila[0] + sube), boton)
    return r


def haz(n):
    """La linterna apagada (0) y como se abre su luz hasta la derecha (4)."""
    im = LINTERNA.copy()
    im.paste((0, 0, 0, 0), (9 + n * 2, 0, 16, 16))
    return con(im, (9, 5, 9, 10, 'g')) if n == 0 else im


def menu():
    chorro = [(11, 1, 'r'), (13, 0, 'r'), (12, 3, 'y'), (14, 2, 'c'), (15, 4, 'r'), (13, 5, 'c'), (15, 1, 'y')]
    return {
        'inicio': [PUERTA, con(PUERTA, (10, 1, 11, 13, 'l'), (9, 1, 9, 13, 'g')), con(PUERTA, (8, 1, 11, 13, 'l'), (7, 1, 7, 13, 'g')),
                   con(PUERTA, (6, 1, 11, 13, 'l'), (5, 1, 5, 13, 'g')), con(PUERTA, (6, 1, 11, 13, 'l'), (5, 1, 5, 13, 'g'), (8, 9, 10, 13, 'y')),
                   con(PUERTA, (8, 1, 11, 13, 'l'), (7, 1, 7, 13, 'g'))],
        'mods': [MUNICION, con(MUNICION, (3, 0, 3, 0, 'y'), (3, 2, 3, 4, 'w')), con(MUNICION, (7, 0, 7, 0, 'y'), (7, 2, 7, 4, 'w')),
                 con(MUNICION, (11, 0, 11, 0, 'y'), (11, 2, 11, 4, 'w')), MUNICION],
        'paquetes': [CAJA] + [abrir_caja(n) for n in (1, 2, 3, 3, 2, 1)],
        'sprays': [LATA] + [con(LATA, *[(x, y, x, y, c) for i, (x, y, c) in enumerate(chorro) if (i + n) % 3 != 0 and i < n * 3])
                            for n in (1, 2, 3, 4, 5)],
        'linterna': [LINTERNA] + [haz(n) for n in (0, 0, 1, 2, 3)],
        'steam': [cuadro(n) for n in (0, 1, 2, 3, 0)],
        'fondos': [TELE] + [estatica(n) for n in (1, 2, 3, 4)],
        'iconos': [MODOS] + [con(MODOS, (x, y, x + 5, y, 'w'), (x, y + 5, x + 5, y + 5, 'w'), (x, y, x, y + 5, 'w'), (x + 5, y, x + 5, y + 5, 'w'))
                             for x, y in ((1, 1), (9, 1), (9, 9), (1, 9))],
        'abrir': [con(PORTADA, (3, 12, 3 + n, 12, 'c')) if n else PORTADA for n in (0, 2, 4, 6, 8, 9)],
        'mira': [MIRA, MIRA_ANCHA, MIRA_ANCHA, MIRA, con(MIRA, (7, 7, 8, 8, 'y'))],
        'personalizar': [PERILLAS, perilla(PERILLAS, 0, -2), perilla(perilla(PERILLAS, 0, -4), 6, 3), perilla(perilla(PERILLAS, 6, 5), 11, -3), perilla(PERILLAS, 11, -4)],
        'reparar': [BOTIQUIN, mover(BOTIQUIN, 0, -1), con(mover(BOTIQUIN, 0, -1), (7, 3, 8, 8, 'G'), (5, 5, 10, 6, 'G')),
                    con(BOTIQUIN, (7, 4, 8, 9, 'G'), (5, 6, 10, 7, 'G')), BOTIQUIN],
        'ajustes': [ENGRANE, ENGRANE_GIRO, ENGRANE, ENGRANE_GIRO],
        'opinar': [RADIO, con(RADIO, (8, 11, 9, 11, 'w'), (13, 0, 13, 0, 'c')), con(RADIO, (13, 0, 13, 1, 'c'), (15, 0, 15, 2, 'c'), (8, 6, 12, 6, 'l')),
                   con(RADIO, (8, 11, 9, 11, 'w'), (15, 0, 15, 2, 'c'))],
        'estrella': [ESTRELLA, ESTRELLA, con(ESTRELLA, (13, 1, 13, 3, 'w'), (12, 2, 14, 2, 'w')), con(ESTRELLA, (13, 2, 13, 2, 'w'), (7, 6, 8, 7, 'w')),
                     con(ESTRELLA, (1, 11, 1, 13, 'w'), (0, 12, 2, 12, 'w')), con(ESTRELLA, (1, 12, 1, 12, 'w'))],
        'juego': [MANDO, con(MANDO, (12, 6, 12, 6, 'w')), con(MANDO, (11, 7, 11, 7, 'w')), con(MANDO, (12, 8, 12, 8, 'w')), con(MANDO, (13, 7, 13, 7, 'w'))],
        'carpetas': [carpeta(n) for n in (0, 1, 2, 3, 3, 2, 1)],
        'pantalla': [monitor(x) for x in (2, 4, 6, 8, 11)],
        'musica': [NOTA],
        'musica-suena': [barras(a) for a in BARRAS],
        'musica-no': [tachada(NOTA)],
    }


# ---------- Personalizar: 16x16 ----------

OJO = rejilla("""
................ ................ .....dddddd..... ...ddwwwwwwdd... ..dwwwccccwwwd.. .dwwwccCCccwwwd. dwwwwcCkkCcwwwwd dwwwwcCkkCcwwwwd
.dwwwccCCccwwwd. ..dwwwccccwwwd.. ...ddwwwwwwdd... .....dddddd..... ................ ................ ................ ................""")
PERSONA = """
......oooo...... .....oBBBBo..... .....oeeeeo..... .....oekeko..... ......oeeo...... ....oorrrroo.... ...orrrrrrrro... ...oerrrrrreo...
...oeorrrroeo... ....oorRRroo.... .....ommmmo..... .....omoomo..... .....omoomo..... .....omoomo..... .....okookko.... ......oo.oo....."""
RAYO = rejilla("""
.........yyyyy.. ........yllyy... .......yllyy.... ......yllyy..... .....yllyy...... ....yllyyyyy.... ...yllllllyy.... ...YYYYyllyy....
......yllyy..... .....yllyy...... .....ylyy....... ....ylyy........ ....yyy......... ...yyY.......... ...yY........... ................""")
GLOBO = rejilla("""
................ ..wwwwwwwwwwww.. .wwwwwwwwwwwwww. .wwwwwwwwwwwwww. .wwwwwwwwwwwwww. .wwwwwwwwwwwwww. .wwwwwwwwwwwwww. .wwwwwwwwwwwwww.
.gwwwwwwwwwwwwg. ..gggwwwgggggg.. ....wwwg........ ....wwg......... ....wg.......... ....g........... ................ ................""")
RATON = rejilla("""
......dddd...... ....ddwwwwdd.... ...dwwwddwwwd... ...dwwwccwwwd... ...dwwwccwwwd... ...dwwwddwwwd... ...dddddddddd... ...dwwwwwwwwd...
...dwwwwwwwwd... ...dwwwwwwwwd... ...dgwwwwwwgd... ...dggwwwwggd... ....ddggggdd.... ......dddd...... ................ ................""")
BOCINA = rejilla("""
................ ......gg........ .....gwg........ ....gwwg........ .gggwwwg........ .gwwwwwg........ .gwwwwwg........ .gwwwwwg........
.gwwwwwg........ .gwwwwwg........ .gggwwwg........ ....gwwg........ .....gwg........ ......gg........ ................ ................""")
ONDAS = [[(9, 5), (10, 6), (10, 7), (10, 8), (9, 9)], [(11, 3), (12, 4)] + [(12, y) for y in range(5, 10)] + [(12, 10), (11, 11)],
         [(13, 1), (14, 2)] + [(14, y) for y in range(3, 12)] + [(14, 12), (13, 13)]]
CALLE = rejilla("""
dddddddddddddddd dCCCCCCCCCCCCCCd dCClllCCCCCCCCCd dCClllCCCCmmmmmd dCClllCCCCmgmgmd dCCCCCCCCCmmmmmd dCCmmmmmCCmgmgmd dCCmgmgmCCmmmmmd
dCCmmmmmCCmgmgmd dCCmgmgmCCmmmmmd dVVmmmmmVVmmmmmd dGVVVVGVVVVGVVVd dVVVVVVVVVVVVVVd dddddddddddddddd ................ ................""")


def temas():
    def parpado(filas):
        im = OJO.copy()
        for y in range(3, 3 + filas):
            for x in range(16):
                if OJO.getpixel((x, y))[3] and OJO.getpixel((x, y))[:3] != rgb(COLORES['d']):
                    im.putpixel((x, y), rgb(COLORES['m']) + (255,))
        return im

    def naranja(hasta):
        """La calle como la ve un infectado, y desde una columna, con sus colores."""
        im = CALLE.copy()
        cambio = {rgb(COLORES[a]): rgb(COLORES[b]) for a, b in (('C', 'Y'), ('l', 'y'), ('m', 'B'), ('g', 'y'), ('V', 'b'), ('G', 'Y'))}
        for y in range(1, 13):
            for x in range(hasta, 15):
                p = im.getpixel((x, y))
                im.putpixel((x, y), cambio[p[:3]] + (255,))
        return con(im, (hasta, 1, hasta, 12, 'w')) if 1 < hasta < 15 else im

    cruz = lambda a, centro: con(Image.new('RGBA', (16, 16)), (7, 5 - a - 3, 8, 5 - a, 'c'), (7, 10 + a, 8, 13 + a, 'c'), (5 - a - 3, 7, 5 - a, 8, 'c'),
                                 (10 + a, 7, 13 + a, 8, 'c'), (7, 7, 8, 8, centro))
    senal = lambda n: con(Image.new('RGBA', (16, 16)), *[(1 + k * 4, 13 - k * 3 - 2, 3 + k * 4, 14, 'G' if k < n else 'm') for k in range(4)])
    puntos = lambda n: con(GLOBO, *[(4 + k * 3, 5, 5 + k * 3, 6, 'C') for k in range(n)])
    estela = lambda im, *lineas: con(im, *[(x, y, x + 1, y, 'c') for x, y in lineas])
    return {
        'mira': [cruz(0, 'y'), cruz(1, 'r'), cruz(2, 'y'), cruz(1, 'y'), cruz(0, 'y')],
        'contornos': [rejilla(PERSONA.replace('o', c)) for c in 'cGyrc'],
        'vista': [OJO, OJO, OJO, parpado(4), parpado(8), parpado(4)],
        'frases': [puntos(3), puntos(0), puntos(1), puntos(2), puntos(3)],
        'raton': [RATON, mover(RATON, -1, 0), mover(RATON, -2, 0), mover(RATON, -1, 0), RATON, mover(RATON, 1, 0), mover(RATON, 2, 0), mover(RATON, 1, 0)],
        'sonido': [con(BOCINA, *[(x, y, x, y, 'c') for onda in ONDAS[:n] for x, y in onda]) for n in (3, 0, 1, 2, 3)],
        'fluidez': [RAYO, estela(mover(RAYO, 1, 0), (1, 4), (0, 9)), estela(mover(RAYO, 2, 0), (2, 2), (1, 7), (0, 12)), estela(mover(RAYO, 1, 0), (0, 5), (1, 11))],
        'linea': [senal(4), senal(1), senal(2), senal(3), senal(4)],
        'filtro': [naranja(8), naranja(5), naranja(3), naranja(5), naranja(8), naranja(11), naranja(13), naranja(11)],
    }


def abrir_caja(n):
    im = Image.new('RGBA', (16, 16))
    im.paste(CAJA.crop((0, 5, 16, 16)), (0, 5))
    d = ImageDraw.Draw(im)
    d.rectangle((3, 5 - n + 1, 12, 5), fill=rgb(COLORES['l']) + (255,))
    d.rectangle((3, 5, 12, 5), fill=rgb(COLORES['y']) + (255,))
    im.alpha_composite(mover(CAJA.crop((0, 0, 16, 5)).crop((0, 0, 16, 16)), 0, -min(n, 2)))
    return im


def estatica(n):
    random.seed(n)
    im = TELE.copy()
    for y in range(5, 11):
        for x in range(3, 10):
            im.putpixel((x, y), rgb(COLORES[random.choice('kmdgw')]) + (255,))
    return im


# ---------- Que cambia cada mod: un dibujo por categoria (Infrastructure/ModGroupLook.cs) ----------

CLASES = {
    'armas': """
................ ................ ................ .............g.. .ddddddddddddggg .dggggggggggggg. .dgggggggggdddd. .ddddddddddbbb..
.bbbbddddmmd.... bbbbb.dd.mmm.... bbbb..dd..mmm... bbb..........mm. ................ ................ ................ ................""",
    'personajes': """
................ .....bbbbbb..... ....bbbbbbbb.... ....beeeeeeb.... ....ekeeeeke.... ....eeeeeeee.... ....eeerreee.... .....eeeeee.....
......EEEE...... ...rrrreerrrr... ..rrrrrrrrrrrr.. ..rrRrwwwwrRrr.. ..rrRrwwwwrRrr.. ..eeRrrrrrrRee.. ..eeRrrrrrrRee.. ................""",
    'infectados': """
................ ....GGGGGGGG.... ...GGGGGGGGGG... ..GGGGGGGGGGGG.. ..GGGGGGGGGGGG.. ..GrrGGGGGGrrG.. ..GrkGGGGGGkrG.. ..GGGGGVVGGGGG..
..VGGGGGGGGGGV.. ...GkkkkkkkkG... ...GwkwkwkwkG... ...GkkkkkkkkG... ....GkwkwkwG.... ....VGGGGGGV.... .....VVVVVV..... ................""",
    'aspecto': """
................ .....eeeeee..... ...eeeeeeeeee... ..eerreeeyyeeee. ..eerreeeyyeeee. .eeeeeeeeeeeeeee .eGGeeeeeeeeccee .eGGeeeeeeeeccee
.eeeeeeeE..Eeeee .eeeeeee....eee. ..errreeE..Eee.. ..errreeeeeee... ...eeeeeeee..... ....EEEEE....... ................ ................""",
    'objetos': """
................ .......yy....... .....yyyyyy..... ...yyyyyyyyyy... .yyyyyyyyyyyyyy. .YYyyyyyyyyyybb. .YYYYyyyyyybbbb. .YYYYYYyybbbbbb.
.YYYYYYYbbbbbbb. .YYYYYYYbbbbbbb. .YYYYYYYbbbbbbb. ..YYYYYYbbbbbb.. ....YYYYbbbb.... ......YYbb...... ................ ................""",
    'pantalla': """
................ .gggggggggggggg. .gmmmmmmmmmmmmg. .gmrrrrrrmmmmmg. .gmrrrrrrmmmmmg. .gmmmmmmmmmmmmg. .gmmmmmccmmmmmg. .gmmmmccccmmmmg.
.gmmmmmccmmmmmg. .gmmmmmmmmmmmmg. .gmyyymmmmGGGmg. .gmyyymmmmGGGmg. .gmmmmmmmmmmmmg. .gggggggggggggg. ................ ................""",
    'efectos': """
.......y........ .r.....y.....r.. ..yy..yyy..yy... ..yyyyylyyyyy... ...yylllllyy.... ...yllwwwlly.... .yyyllwwwllyyy.. yyylllwwwlllyyy.
.yyyllwwwllyyy.. ...yllwwwlly.... ...yylllllyy.... ..yyyyylyyyyy... ..yy..yyy..yy... .r.....y.....r.. .......y........ ................""",
    'mapas': """
................ .GGGG......GGGG. .GGGGeeeeeeGGGG. .GcGGeeeeeeGrGG. .GccGeeeeeerrrG. .GGccceeeeeGrGG. .GGGGcceeeeGYGG. .GGGGeccceeGYGG.
.GVGGeeeccyYYGG. .VVVGeeeeeeGGGG. .GVGGeeeeeeGGcG. .GGGGeeeeeeGccG. .GGGGeeeeeecccG. .GGGG......GGGG. ................ ................""",
}


def clases():
    r = {nombre: [rejilla(filas)] for nombre, filas in CLASES.items()}
    r['sonidos'] = [con(BOCINA, *[(x, y, x, y, 'c') for onda in ONDAS for x, y in onda])]
    r['reglas'], r['otros'] = [ENGRANE], [CAJA]
    return r


# ---------- Las herramientas de los editores (Infrastructure/ToolTile.cs) ----------

VACIO = Image.new('RGBA', (16, 16))
EDITOR = {
    'imagen': ((1, 2, 14, 13, 'w'), (2, 3, 13, 12, 'c'), (10, 4, 11, 5, 'y'), (4, 8, 6, 12, 'V'), (3, 9, 7, 12, 'V'), (2, 11, 9, 12, 'V'), (9, 9, 10, 12, 'G'),
               (8, 10, 12, 12, 'G'), (7, 11, 13, 12, 'G')),
    'texto': ((1, 2, 11, 4, 'y'), (1, 5, 2, 6, 'y'), (10, 5, 11, 6, 'y'), (5, 5, 7, 13, 'y'), (4, 12, 8, 13, 'y'), (1, 4, 4, 4, 'Y'), (8, 4, 11, 4, 'Y'), (7, 5, 7, 12, 'Y'),
              (13, 2, 15, 2, 'c'), (14, 3, 14, 12, 'c'), (13, 13, 15, 13, 'c')),
    'formas': ((5, 1, 6, 1, 'r'), (9, 1, 10, 1, 'r'), (4, 2, 11, 3, 'r'), (5, 4, 10, 4, 'r'), (6, 5, 9, 5, 'r'), (7, 6, 8, 6, 'r'), (5, 2, 5, 2, 'w'), (1, 9, 6, 14, 'c'),
               (1, 14, 6, 14, 'C'), (6, 9, 6, 14, 'C'), (10, 8, 13, 8, 'y'), (9, 9, 14, 13, 'y'), (10, 14, 13, 14, 'Y')),
    'marco': ((1, 1, 7, 2, 'r'), (8, 1, 14, 2, 'y'), (13, 3, 14, 8, 'y'), (13, 9, 14, 12, 'G'), (8, 13, 14, 14, 'G'), (1, 13, 7, 14, 'c'), (1, 9, 2, 12, 'c'), (1, 3, 2, 8, 'r'),
              (5, 5, 10, 10, 'm'), (6, 6, 7, 7, 'w'), (7, 9, 10, 10, 'g'), (8, 8, 9, 8, 'g')),
    'varita': (*((n, 15 - n, n + 1, 15 - n, 'b') for n in range(1, 8)), (8, 7, 9, 7, 'w'), (9, 6, 10, 6, 'w'), (12, 1, 12, 5, 'y'), (10, 3, 14, 3, 'y'), (12, 3, 12, 3, 'w'),
               (4, 1, 4, 3, 'c'), (3, 2, 5, 2, 'c'), (13, 9, 13, 11, 'r'), (12, 10, 14, 10, 'r'), (7, 3, 7, 3, 'w'), (14, 7, 14, 7, 'w')),
    'pintura': ((4, 1, 8, 1, 'g'), (3, 2, 3, 4, 'g'), (9, 2, 9, 4, 'g'), (1, 4, 11, 13, 'g'), (1, 4, 11, 5, 'r'), (2, 6, 3, 8, 'r'), (2, 9, 10, 12, 'w'), (4, 6, 10, 8, 'w'),
                (6, 6, 7, 7, 'r'), (11, 6, 11, 13, 'd'), (2, 13, 11, 13, 'd'), (12, 5, 14, 6, 'r'), (13, 7, 14, 11, 'r'), (13, 13, 14, 14, 'r')),
    'colores': ((1, 3, 14, 4, 'd'), (1, 3, 9, 4, 'r'), (9, 2, 11, 5, 'w'), (1, 7, 14, 8, 'd'), (1, 7, 4, 8, 'G'), (4, 6, 6, 9, 'w'), (1, 11, 14, 12, 'd'), (1, 11, 11, 12, 'c'),
                (11, 10, 13, 13, 'w')),
    'cambiar': ((3, 3, 10, 4, 'c'), (2, 4, 3, 7, 'c'), (10, 1, 10, 6, 'c'), (11, 2, 11, 5, 'c'), (12, 3, 12, 4, 'c'), (5, 11, 12, 12, 'y'), (12, 8, 13, 11, 'y'), (5, 9, 5, 14, 'y'),
                (4, 10, 4, 13, 'y'), (3, 11, 3, 12, 'y')),
    'tijeras': (*((n, n - 2, n + 1, n - 2, 'w') for n in range(3, 10)), *((n, 12 - n, n + 1, 12 - n, 'g') for n in range(5, 12)), (1, 8, 5, 9, 'r'), (0, 10, 1, 12, 'r'), (1, 13, 4, 14, 'r'),
                (5, 10, 6, 12, 'r'), (9, 8, 13, 9, 'r'), (8, 10, 9, 12, 'r'), (10, 13, 13, 14, 'r'), (13, 10, 14, 12, 'r'), (7, 6, 7, 6, 'k')),
    'animado': ((1, 2, 14, 13, 'm'), *((n, y, n + 1, y, 'w') for n in (2, 6, 9, 13) for y in (3, 12) if n < 13), (13, 3, 13, 3, 'w'), (13, 12, 13, 12, 'w'), (2, 5, 5, 10, 'r'), (6, 5, 9, 10, 'y'),
                (10, 5, 13, 10, 'c')),
    'distancia': ((1, 6, 6, 12, 'w'), (2, 7, 5, 11, 'c'), (3, 10, 4, 11, 'G'), (9, 1, 14, 4, 'd'), (10, 2, 13, 3, 'y'), (8, 10, 8, 10, 'g'), (9, 8, 10, 9, 'g'), (11, 6, 12, 7, 'g')),
    'lista': ((1, 3, 13, 13, 'Y'), (1, 2, 6, 3, 'Y'), (2, 5, 14, 13, 'y'), (7, 6, 8, 6, 'w'), (6, 7, 9, 8, 'w'), (4, 8, 11, 9, 'w'), (5, 10, 10, 10, 'w'), (5, 11, 6, 11, 'w'), (9, 11, 10, 11, 'w')),
    'piezas': ((7, 1, 8, 5, 'c'), (7, 10, 8, 14, 'c'), (1, 7, 5, 8, 'c'), (10, 7, 14, 8, 'c'), (7, 7, 8, 8, 'r'), (12, 1, 13, 4, 'G'), (11, 2, 14, 3, 'G')),
    'corazon': ((3, 3, 5, 3, 'r'), (10, 3, 12, 3, 'r'), (2, 4, 6, 4, 'r'), (9, 4, 13, 4, 'r'), (1, 5, 14, 7, 'r'), (2, 8, 13, 8, 'r'), (3, 9, 12, 9, 'r'), (4, 10, 11, 10, 'r'), (5, 11, 10, 11, 'R'), (6, 12, 9, 12, 'R'),
                (7, 13, 8, 13, 'R'), (13, 5, 14, 7, 'R'), (12, 8, 13, 8, 'R'), (11, 9, 12, 9, 'R'), (10, 10, 11, 10, 'R'), (3, 5, 4, 6, 'w')),
    'alarma': ((6, 1, 9, 9, 'r'), (6, 1, 6, 9, 'R'), (7, 10, 8, 10, 'r'), (6, 12, 9, 14, 'r'), (6, 14, 9, 14, 'R'), (7, 2, 7, 4, 'w')),
}


# ---------- Objetos grandes (60-80 px): mismo estilo que los de EITO Studio ----------

def objeto(tam, partes):
    """Partes (mascara, rampa de claro a oscuro, sentido): cada una con su borde oscuro; el conjunto, con contorno negro."""
    w, h = tam
    im = Image.new('RGBA', tam)
    for forma, rampa, sentido in partes:
        m = Image.new('1', tam)
        forma(ImageDraw.Draw(m))
        x0, y0, x1, y1 = m.getbbox()
        p, q = m.load(), im.load()
        for y in range(y0, y1):
            for x in range(x0, x1):
                if not p[x, y]:
                    continue
                t = {'x': (x - x0) / max(1, x1 - x0 - 1), 'y': (y - y0) / max(1, y1 - y0 - 1), 'd': (x - x0 + y - y0) / max(1, x1 - x0 + y1 - y0 - 2)}[sentido]
                borde = any(not (0 <= x + a < w and 0 <= y + b < h) or not p[x + a, y + b] for a, b in ((1, 0), (0, 1)))
                n = min(len(rampa) - 1, int(t * len(rampa) + (.5 if trama(x, y, .35) else 0) * .4))
                q[x, y] = rgb(rampa[-1] if borde else rampa[n]) + (255,)
    alfa = im.getchannel('A')
    fuera = Image.new('L', tam)
    for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, -1), (1, -1), (-1, 1)):
        fuera = ImageChops.lighter(fuera, ImageChops.offset(alfa, a, b))
    r = Image.new('RGBA', tam)
    r.paste((0, 0, 0, 255), (0, 0), fuera)
    r.alpha_composite(im)
    return r


def rect(x0, y0, x1, y1, corte=0):
    if corte == 0:
        return lambda d: d.rectangle((x0, y0, x1, y1), fill=1)
    c = corte
    return lambda d: d.polygon([(x0 + c, y0), (x1 - c, y0), (x1, y0 + c), (x1, y1 - c), (x1 - c, y1), (x0 + c, y1), (x0, y1 - c), (x0, y0 + c)], fill=1)


def poli(*p):
    return lambda d: d.polygon(p, fill=1)


def oval(x0, y0, x1, y1):
    return lambda d: d.ellipse((x0, y0, x1, y1), fill=1)


METAL = ['#e9eef6', '#c3ccd9', '#94a0b3', '#5b667c']
OSCURO = ['#5b667c', '#434d62', '#313a4d', '#1d2433']
ROJO = ['#ff6a5e', '#e23b34', '#b8261f', '#7a1613']
CIAN = ['#6ff2ff', '#16c9e0', '#0b93a8', '#075a6b']
MADERA = ['#c98a52', '#a86a3a', '#80502b', '#54331b']
PAPEL = ['#fbf3dc', '#efe1bd', '#dcc997', '#a08f69']
CARTON = ['#e0b27a', '#c4935a', '#a37543', '#6f4d2a']
VERDE = ['#8fa24a', '#6d7f36', '#515f28', '#363f1a']


def objetos():
    lata = objeto((52, 74), [
        (rect(18, 3, 29, 9), METAL, 'x'), (rect(20, 8, 27, 12), OSCURO, 'x'), (poli((12, 18), (17, 11), (30, 11), (35, 18)), METAL, 'x'),
        (rect(9, 18, 38, 68, 2), CIAN, 'x'), (rect(9, 30, 38, 50), ['#ffffff', '#eef2f8', '#c9d1dd', '#8f9aac'], 'x'),
        (poli((13, 40), (18, 34), (23, 40), (28, 33), (35, 41), (30, 46), (17, 46)), ROJO, 'x'), (rect(9, 66, 38, 70), METAL, 'x')])
    tele = objeto((84, 76), [
        (poli((28, 3), (30, 2), (41, 14), (38, 14)), METAL, 'y'), (poli((54, 2), (56, 3), (46, 14), (43, 14)), METAL, 'y'),
        (rect(4, 14, 79, 69, 2), MADERA, 'y'), (rect(7, 17, 76, 58, 2), OSCURO, 'd'), (rect(9, 19, 74, 56, 2), ['#1c3a52', '#173248', '#11263a', '#0b1a29'], 'd'),
        (oval(63, 60, 70, 67), METAL, 'd'), (oval(53, 60, 60, 67), METAL, 'd'), (rect(12, 62, 34, 63), OSCURO, 'x'), (rect(12, 65, 34, 66), OSCURO, 'x'),
        (rect(14, 70, 20, 73), OSCURO, 'x'), (rect(63, 70, 69, 73), OSCURO, 'x')])
    d = ImageDraw.Draw(tele)
    for y in range(23, 54, 3):  # barras de colores en la pantalla
        for n, c in enumerate(('#ff4d5e', '#ffb020', '#3ddc84', '#00e5ff', '#8b7bff')):
            d.rectangle((14 + n * 11, y, 23 + n * 11, y + 1), fill=rgb(c) + (255,))
    linterna = objeto((62, 34), [  # acostada en el suelo; alumbra hacia la izquierda
        (rect(26, 10, 57, 23), OSCURO, 'y'), (rect(33, 10, 35, 23), METAL, 'y'), (rect(47, 10, 49, 23), METAL, 'y'), (rect(56, 11, 59, 22, 1), METAL, 'y'),
        (poli((8, 4), (15, 4), (27, 9), (27, 24), (15, 29), (8, 29)), METAL, 'y'), (rect(4, 3, 8, 30, 1), ['#fff6dc', '#ffe08a', '#ffd166', '#ffb020'], 'y'),
        (rect(38, 7, 44, 11, 1), ROJO, 'y')])
    libreta = objeto((64, 76), [
        (rect(6, 8, 52, 70, 1), MADERA, 'd'), (rect(10, 14, 48, 66), PAPEL, 'd'), (rect(20, 4, 38, 13, 2), METAL, 'x'), (rect(25, 2, 33, 6, 1), METAL, 'x')])
    d = ImageDraw.Draw(libreta)
    for n, (largo, c) in enumerate(((22, '#a32633'), (30, '#5b667c'), (26, '#5b667c'), (31, '#5b667c'), (18, '#5b667c'), (28, '#5b667c'))):
        d.rectangle((14, 21 + n * 7, 14 + largo, 22 + n * 7), fill=rgb(c) + (255,))
    hoja = libreta.copy()
    ImageDraw.Draw(hoja).rectangle((14, 49, 46, 57), fill=rgb(PAPEL[1]) + (255,))  # sin los dos ultimos renglones: los escribe el lapiz
    lapiz = objeto((64, 76), [
        (poli((57, 26), (62, 30), (44, 58), (39, 55)), ['#ffd166', '#ffb020', '#d98a10', '#8f5a0a'], 'd'), (poli((39, 55), (44, 58), (38, 63)), PAPEL, 'd')])
    libreta.alpha_composite(lapiz)
    diana = objeto((74, 74), [
        (oval(3, 3, 70, 70), ROJO, 'd'), (oval(11, 11, 62, 62), ['#ffffff', '#eef2f8', '#c9d1dd', '#8f9aac'], 'd'), (oval(19, 19, 54, 54), ROJO, 'd'),
        (oval(28, 28, 45, 45), ['#ffffff', '#eef2f8', '#c9d1dd', '#8f9aac'], 'd'), (oval(33, 33, 40, 40), ROJO, 'd')])
    d = ImageDraw.Draw(diana)
    for x, y in ((24, 30), (44, 22), (50, 48)):  # impactos
        d.rectangle((x, y, x + 3, y + 3), fill=(10, 10, 14, 255))
        d.point([(x, y), (x + 3, y), (x, y + 3), (x + 3, y + 3)], fill=(60, 60, 70, 255))
    caja = objeto((80, 68), [
        (poli((4, 22), (22, 10), (76, 10), (60, 22)), CARTON, 'y'), (rect(4, 22, 60, 62), CARTON, 'y'), (poli((60, 22), (76, 10), (76, 50), (60, 62)), ['#a37543', '#8a6138', '#6f4d2a', '#54391f'], 'y'),
        (rect(26, 22, 37, 62), ['#efd3a2', '#e0bd84', '#c9a46a', '#a08050'], 'y'), (poli((26, 22), (42, 10), (52, 10), (37, 22)), ['#efd3a2', '#e0bd84', '#c9a46a', '#a08050'], 'y')])
    d = ImageDraw.Draw(caja)
    for x, y0, y1 in ((44, 46, 56), (49, 46, 56), (54, 46, 56)):  # tres balas estampadas
        d.rectangle((x, y0 + 2, x + 2, y1), fill=rgb('#54331b') + (255,))
        d.point((x + 1, y0 + 1), fill=rgb('#54331b') + (255,))

    return {'spray': lata, 'tele': tele, 'libreta': libreta, 'libreta-hoja': hoja, 'libreta-lapiz': lapiz, 'diana': diana, 'caja': caja, 'linterna': linterna}


def arma():
    """La escopeta como la ve quien la lleva: apunta al centro de la pantalla."""
    guante, manga = ['#8a6a4a', '#6d5138', '#523b29', '#33241a'], ['#4a5a78', '#3a4762', '#2b354b', '#1a2130']
    acero = ['#8d99ad', '#66728a', '#475166', '#262e3f']
    partes = [
        (poli((22, 112), (47, 68), (68, 78), (62, 112)), manga, 'x'),                                     # antebrazo izquierdo
        (poli((29, 17), (33, 13), (92, 53), (84, 62)), acero, 'd'),                                       # canon
        (poli((31, 23), (34, 19), (84, 58), (77, 66)), OSCURO, 'd'),                                      # deposito, debajo
        (poli((52, 38), (62, 31), (88, 51), (76, 65)), MADERA, 'd'),                                      # guardamanos
        (poli((78, 56), (90, 44), (104, 46), (152, 88), (152, 112), (112, 112)), acero, 'd'),             # cajon de mecanismos
        (poli((92, 50), (103, 49), (120, 65), (112, 70)), OSCURO, 'd'),                                   # ventana de expulsion
        (poli((104, 88), (120, 82), (138, 112), (112, 112)), OSCURO, 'd'),                                # guardamonte
        (poli((44, 60), (50, 50), (64, 52), (78, 66), (74, 78), (62, 82), (49, 77)), guante, 'd'),        # palma izquierda, por debajo
        (poli((49, 53), (53, 44), (58, 43), (62, 47), (60, 58), (54, 60)), guante, 'd'),                  # pulgar
        (poli((62, 54), (67, 49), (72, 53), (69, 62), (64, 62)), guante, 'd'),                            # y los dedos, que abrazan la madera
        (poli((70, 60), (75, 55), (80, 59), (77, 68), (72, 68)), guante, 'd'),
        (poli((112, 78), (126, 72), (142, 82), (150, 92), (150, 112), (118, 112)), guante, 'd'),          # mano derecha
        (poli((116, 88), (128, 81), (140, 88), (134, 95), (120, 97)), guante, 'd'),                       # el dedo del gatillo
    ]
    quieta = objeto((156, 116), partes).crop((0, 0, 150, 100))                                            # lo que sobra: que el borde de abajo no lleve contorno
    d = ImageDraw.Draw(quieta)
    for x, y in ((56, 41), (61, 45), (66, 49), (71, 53)):                                                 # estrias de la madera
        d.line((x + 6, y - 6, x, y + 2), fill=rgb(MADERA[3]) + (255,))
    d.rectangle((30, 11, 32, 13), fill=rgb('#ffb020') + (255,))                                           # punto de mira
    disparo = Image.new('RGBA', quieta.size)
    disparo.alpha_composite(mover(quieta, 5, 4))
    fuego = ImageDraw.Draw(disparo)
    for radio, tono in ((15, '#fb923c'), (11, '#ffd166'), (6, '#fff6dc')):
        puntas = [(33 + math.cos(a * math.pi / 5) * (radio if a % 2 == 0 else radio * .45), 19 + math.sin(a * math.pi / 5) * (radio if a % 2 == 0 else radio * .45)) for a in range(10)]
        fuego.polygon(puntas, fill=rgb(tono) + (255,))
    return {'arma': quieta, 'arma-disparo': disparo}


def ventana_de(im):
    """Celda cuadrada, como las de EITO Studio: el numero de cuadros de una tira es ancho / alto. El objeto apoya abajo."""
    x0, y0, x1, y1 = im.getbbox()
    lado = max(x1 - x0, y1 - y0)
    x = x0 - (lado - (x1 - x0)) // 2
    return x, y1 - lado, x + lado, y1


def emergencia():
    """Los dos botones de «Reparar»: la alarma que late en rojo y el disco del juego, como recien salido de la caja."""
    lado = 84
    señal = objeto((lado, lado), [
        (poli((30, 12), (53, 12), (71, 30), (71, 53), (53, 71), (30, 71), (12, 53), (12, 30)), ['#eef2f8', '#c9d1dd', '#8f9aac', '#5b667c'], 'd'),
        (poli((32, 16), (51, 16), (67, 32), (67, 51), (51, 67), (32, 67), (16, 51), (16, 32)), ROJO, 'd'),
        (rect(37, 24, 46, 47), ['#ffffff', '#ffffff', '#eef2f8', '#c9d1dd'], 'y'), (rect(37, 52, 46, 60), ['#ffffff', '#eef2f8', '#c9d1dd', '#c9d1dd'], 'y')])
    alarma = []
    for n in range(16):
        brillo = (1 - math.cos(n / 16 * 2 * math.pi)) / 2
        c = Image.new('RGBA', señal.size)
        q = c.load()
        for y in range(lado):
            for x in range(lado):
                dx, dy = abs(x - 41.5), abs(y - 41.5)
                lejos = max(dx, dy, (dx + dy) * .7072) - 30
                if 0 <= lejos <= 11 and trama(x, y, brillo * (1 - lejos / 12)):
                    q[x, y] = rgb('#ff4d5e' if lejos < 6 else '#a32633') + (255,)
        c.alpha_composite(señal)
        alarma.append(c)
    disco = objeto((lado, lado), [
        (rect(8, 12, 60, 72, 1), ['#3ddc84', '#2bb56a', '#1d8a50', '#125c35'], 'd'), (rect(14, 18, 56, 54), ['#1c3a52', '#173248', '#11263a', '#0b1a29'], 'd'), (rect(14, 59, 44, 65), PAPEL, 'x'),
        (oval(28, 26, 78, 76), METAL, 'd'), (oval(45, 43, 61, 59), ['#ffffff', '#eef2f8', '#c9d1dd', '#8f9aac'], 'd'), (oval(50, 48, 56, 54), OSCURO, 'd')])
    d = ImageDraw.Draw(disco)
    for n, tono in enumerate(('#ff5cc8', '#8b7bff', '#00e5ff', '#3ddc84')):
        d.arc((32 + n * 2, 30 + n * 2, 74 - n * 2, 72 - n * 2), 205, 250, fill=rgb(tono) + (255,), width=2)
    return {'alarma': alarma, 'disco': con_reflejo(cuadrado(disco))}


def cuadrado(im):
    return im.crop(ventana_de(im))


# ---------- Lo que hace cada objeto de la mesa cuando se le acerca el puntero ----------

def manchar(im, cx, cy, radio, cuanto, tonos):
    p = im.load()
    for y in range(max(0, cy - radio), min(im.height, cy + radio + 1)):
        for x in range(max(0, cx - radio), min(im.width, cx + radio + 1)):
            lejos = math.hypot(x - cx, y - cy) / radio
            if lejos <= 1 and trama(x, y, cuanto * (1.2 - lejos * .7)):
                p[x, y] = rgb(tonos[int(lejos * len(tonos)) % len(tonos)]) + (255,)


def acciones(objetos_, municion, studio):
    m = 24  # margen para lo que se sale del objeto

    def amplio(im):
        r = Image.new('RGBA', (im.width + m * 2, im.height + m * 2))
        r.paste(im, (m, m))
        return r

    def recortar(cuadros, im):
        x0, y0, x1, y1 = ventana_de(im)
        return [c.crop((x0 + m, y0 + m, x1 + m, y1 + m)) for c in cuadros]

    # La lata se agita y suelta una nube de colores
    lata, nubes = objetos_['spray'], ['#ff4d9d', '#ffd166', '#3ddc84', '#00e5ff', '#8b7bff']
    pulsada = lata.copy()
    pulsada.paste((0, 0, 0, 0), (0, 0, lata.width, 10))
    pulsada.alpha_composite(lata.crop((0, 0, lata.width, 10)), (0, 1))
    spray = [mover(amplio(lata), dx, dy) for dx, dy in ((-2, 0), (2, -1), (-2, 0), (2, -1))]
    for n, (radio, cuanto) in enumerate(((4, 1), (6, 1), (8, .95), (10, .85), (11, .7), (12, .5), (13, .3), (13, .12))):
        im = Image.new('RGBA', (lata.width + m * 2, lata.height + m * 2))
        manchar(im, m + 32 + radio, m + 8 + n // 3, radio, cuanto, nubes[n % 3:] + nubes[:n % 3])
        im.alpha_composite(amplio(pulsada if n < 6 else lata))
        spray.append(im)

    # La tele cambia de canal: nieve, el carnaval, nieve, el hospital
    tele = objetos_['tele']
    cristal = Image.new('1', tele.size)
    rect(10, 20, 73, 55, 2)(ImageDraw.Draw(cristal))  # la misma medida, en Infrastructure/TvScreen.cs
    canales = [Image.open(studio / f'fondos/{f}.png').convert('RGB').crop((x, y, x + 64, y + 36)) for f, x, y in (('dark_carnival', 184, 28), ('no_mercy', 172, 48))]

    def en_pantalla(que):
        im = tele.copy()
        im.paste(que, (10, 20), cristal.crop((10, 20, 74, 56)))
        return im

    def nieve(n):
        random.seed(n)
        im = Image.new('RGB', (64, 36))
        im.putdata([rgb(random.choice(('#1b2230', '#5b667c', '#94a0b3', '#e9eef6'))) for _ in range(64 * 36)])
        return im

    tele_ = [en_pantalla(c) for c in [nieve(1), nieve(2)] + [canales[0]] * 7 + [nieve(3), nieve(4)] + [canales[1]] * 7 + [nieve(5)]]

    # El lapiz escribe los dos ultimos renglones
    hoja_, lapiz = objetos_['libreta-hoja'], objetos_['libreta-lapiz']
    libreta = []
    for n in range(12):
        im = amplio(hoja_)
        d = ImageDraw.Draw(im)
        for y, largo, desde in ((49, 20, 0), (56, 20, 6)):
            avance = min(largo, max(0, (n - desde + 1) * 4))
            if avance:
                d.rectangle((m + 14, m + y, m + 14 + avance, m + y + 1), fill=rgb('#5b667c') + (255,))
                pluma = (m + 14 + avance, m + y)
        im.alpha_composite(lapiz, (max(0, pluma[0] - 38), max(0, pluma[1] - 62 + n % 2)))
        libreta.append(im)

    # Tres disparos a la diana; el ultimo, en el centro
    diana, tiros, blanco = objetos_['diana'], [], amplio(objetos_['diana'])
    for x, y, grande in ((27, 47, 4), (47, 38, 4), (36, 36, 7)):
        for paso, dx in enumerate((2, -1, 0, 0)):
            im = mover(blanco, dx, 0)
            d = ImageDraw.Draw(im)
            cx, cy = m + x + dx, m + y
            if paso < 2:  # el golpe: una estrella que se encoge
                r = grande - paso * 2
                for a, b in ((r, 0), (0, r)):
                    d.rectangle((cx - a, cy - b, cx + a, cy + b), fill=rgb('#fff6dc') + (255,))
                d.rectangle((cx - r // 2, cy - r // 2, cx + r // 2, cy + r // 2), fill=rgb('#ffd166') + (255,))
            else:
                d.rectangle((cx - 1, cy - 1, cx + 2, cy + 2), fill=(10, 10, 14, 255))
            tiros.append(im)
        ImageDraw.Draw(blanco).rectangle((m + x - 1, m + y - 1, m + x + 2, m + y + 2), fill=(10, 10, 14, 255))

    # Tres balas saltan de las cajas y vuelven a caer dentro
    bala = dibujo("""
..k.. .kck. kccCk kccCk kyyYk kyyYk kyyYk kyyYk kyyYk kyyYk kyyYk kdddk .kkk.""", dict(k='#05070d', c='#e8a06a', C='#b06a3a', y='#ffd166', Y='#c98a1c', d='#7a4a10'))
    balas = []
    for n in range(12):
        im = Image.new('RGBA', municion.size)
        for k, x in enumerate((24, 38, 51)):
            t = (n - k * 2) / 7
            if 0 < t < 1:
                im.alpha_composite(bala, (x + round((k - 1) * 4 * t), round(30 - 4 * 27 * t * (1 - t))))
        im.alpha_composite(municion)
        balas.append(im)

    return {'spray': recortar(spray, lata), 'tele': [c.crop(ventana_de(tele)) for c in tele_], 'libreta': recortar(libreta, objetos_['libreta']),
            'diana': recortar(tiros, diana), 'municion': balas}


def con_reflejo(im, cuadros=22):
    """La banda de luz que cruza el objeto, como en los de EITO Studio; el resto del tiempo se queda quieto."""
    w, h = im.size
    r = []
    for n in range(cuadros):
        c = im.copy()
        if 3 <= n <= 14:
            p = c.load()
            centro = -10 + (n - 3) / 11 * (w + h / 2 + 14)
            for y in range(h):
                for x in range(w):
                    v = p[x, y]
                    if v[3] and sum(v[:3]) > 40 and 0 <= x + y / 2 - centro < 9:
                        p[x, y] = tuple(int(a + (255 - a) * .5) for a in v[:3]) + (255,)
        r.append(c)
    return r


# ---------- Escenas de cabecera: capas que la aplicacion mueve (Infrastructure/PixelScene.cs) ----------

ALTO_ESCENA = 44
NOCHE = .82  # algo mas oscuras que en los videos: encima van textos y botones
ESCENAS = {  # seccion: (fondo de EITO Studio, primera fila, colores del cielo)
    'mods': ('blood_harvest', 24, ('#5b375a', '#b45150')),
    'paquetes': ('the_parish', 40, ('#657da0', '#ed955a', '#ffdb89')),
    'reparar': ('no_mercy', 42, ('#2b294a', '#484370', '#736988')),
    'ajustes': ('hard_rain', 40, ('#233853', '#314d65', '#536888')),
    'opinar': ('swamp_fever', 44, ('#276068', '#449281')),
}
AMARILLO, CREMA, ROJA = rgb('#ffcd53'), rgb('#fff0c4'), rgb('#ec5055')


def noche(im, f=NOCHE):
    canales = im.split()
    return Image.merge(im.mode, [c.point(lambda v: int(v * f)) for c in canales[:3]] + list(canales[3:]))


def franja(studio, fondo, fila):
    return Image.open(studio / f'fondos/{fondo}.png').convert('RGB').crop((0, fila, 320, fila + ALTO_ESCENA))


def sin_lluvia(im):
    """Quita las gotas dibujadas: cada una toma el color que mas se repite a su lado. La lluvia de verdad la pone la aplicacion."""
    gota = rgb('#638297')
    for _ in range(3):
        p, copia = im.load(), im.copy()
        q = copia.load()
        for y in range(im.height):
            for x in range(im.width):
                if p[x, y] == gota:
                    cerca = [p[a, b] for a in range(max(0, x - 2), min(im.width, x + 3)) for b in (y, max(0, y - 1), min(im.height - 1, y + 1)) if p[a, b] != gota]
                    if cerca:
                        q[x, y] = max(set(cerca), key=cerca.count)
        im = copia
    return im


def frente(base, cielo):
    """Lo que esta delante del cielo: edificios y arboles. El cielo, la luna y las estrellas quedan transparentes."""
    cielo = {rgb(c) for c in cielo}
    p = base.load()

    def al_aire(g):
        """Luna o estrella si toca el cielo; ventana si esta dentro de un edificio."""
        borde = [p[a, b] for x, y in g for a, b in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)) if 0 <= a < base.width and 0 <= b < base.height and (a, b) not in g]
        return sum(c in cielo for c in borde) > len(borde) / 4

    fuera = {xy for color in (AMARILLO, CREMA) for g in grupos(base, lambda c, color=color: c == color) if al_aire(set(g)) for xy in g}
    r = base.convert('RGBA')
    q = r.load()
    for y in range(base.height):
        for x in range(base.width):
            if q[x, y][:3] in cielo or (x, y) in fuera:
                q[x, y] = (0, 0, 0, 0)
    return r


def con_luces(capa, semilla, cuadros=4):
    """Ventanas que se apagan un momento y las luces rojas de las antenas, que laten."""
    random.seed(semilla)
    ventanas = [g for g in grupos(capa, lambda c: c[3] and c[:3] == AMARILLO) if len(g) <= 14]
    antenas = [g for g in grupos(capa, lambda c: c[3] and c[:3] == ROJA) if len(g) <= 4]
    r = []
    for n in range(cuadros):
        im = capa.copy()
        p = im.load()
        for g in random.sample(ventanas, len(ventanas) // 6) if n else []:
            for x, y in g:
                p[x, y] = rgb('#463a50') + (255,)
        for x, y in (xy for g in antenas for xy in g) if n % 2 else []:
            p[x, y] = rgb('#5a2730') + (255,)
        r.append(im)
    return r


def con_rayo(base, cielo):
    """El mismo cielo encendido por un relampago."""
    im = base.copy()
    p = im.load()
    claros = {rgb(c): rgb(k) for c, k in zip(cielo, ('#8fb0cf', '#a9c6dd', '#c3d9e8'))}
    for y in range(im.height):
        for x in range(im.width):
            p[x, y] = claros.get(p[x, y], p[x, y])
    d = ImageDraw.Draw(im)
    x = 196
    for y0, dx in ((0, -5), (7, 4), (13, -6), (21, 3), (27, -4)):
        d.line((x, y0, x + dx, y0 + 7), fill=rgb('#ffffff'), width=2)
        x += dx
    return im


def metro(fondo):
    """Tres ventanas del vagon, la de en medio encendida: repetidas forman un tren que no se acaba. Y los pilares, que no se mueven."""
    base = Image.new('RGB', (320, ALTO_ESCENA))  # las ventanas, mas bajas: la cabecera de Sprays solo ensena las 32 filas de abajo
    base.paste(fondo.crop((0, 60, 320, 76)), (0, 0))
    base.paste(fondo.crop((0, 86, 320, 114)), (0, 16))
    modulo = base.crop((86, 0, 140, ALTO_ESCENA))
    tren = Image.new('RGB', (162, ALTO_ESCENA))
    for n in range(3):
        tren.paste(modulo, (n * 54, 0))
    p = tren.load()
    for y in range(ALTO_ESCENA):
        for x in range(81, 135):
            if p[x, y] == rgb('#24213d'):
                p[x, y] = rgb('#ffcd53' if trama(x, y, .7 - y / 60) else '#c98f3f')
    pilares = Image.new('RGBA', base.size)
    for x0, x1 in ((15, 32), (271, 288)):
        pilares.paste(base.crop((x0, 0, x1, ALTO_ESCENA)), (x0, 0))
    return tren, pilares


def noria(base, fila):
    """Separa el carnaval: cielo con su luna, la noria en 8 posiciones (cada una, un poco mas de giro) y la guirnalda, cuyas luces corren."""
    tinta, sombra = rgb('#141226'), rgb('#24213d')
    luna, radio = (222.4, 49 - fila), 21
    rombo = [(a, b) for a in range(-2, 3) for b in range(-2, 3) if abs(a) + abs(b) <= 2]
    p = base.load()
    bombillas = []
    for y in range(2, 30):
        for x in range(2, 318):
            c = p[x, y]
            if c in (AMARILLO, ROJA) and all(p[x + a, y + b] == c for a, b in rombo) and all(p[x + a, y + b] != c for a in (-2, 2) for b in (-2, 2)):
                bombillas.append((x, y, c))
    bandas = [max({c for c in fila_ if c not in (tinta, sombra, AMARILLO, ROJA, CREMA)}, key=fila_.count)
              for fila_ in ([p[x, y] for x in range(320)] for y in range(ALTO_ESCENA))]
    cielo = Image.new('RGB', base.size)
    q = cielo.load()
    for y in range(ALTO_ESCENA):
        for x in range(320):
            en_luna = (x - luna[0]) ** 2 + (y - luna[1]) ** 2 <= radio ** 2
            nube = (y + fila in (29, 30, 31) and x < 230) or (y + fila == 37 and 204 < x < 222) or (y + fila == 46 and x < 208) or (y + fila in (60, 61, 62) and 231 < x < 238)
            q[x, y] = AMARILLO if en_luna and not nube else CREMA if p[x, y] == CREMA else bandas[y]
    giros = []
    for n in range(8):
        im = Image.new('RGBA', base.size)
        d = ImageDraw.Draw(im)
        cx, cy = 192, 64 - fila
        d.ellipse((cx - 46, cy - 46, cx + 46, cy + 46), outline=tinta + (255,), width=3)
        angulos = [(k + n / 8) * math.pi / 8 for k in range(16)]
        for a in angulos:
            d.line((cx + round(9 * math.cos(a)), cy + round(9 * math.sin(a)), cx + round(44 * math.cos(a)), cy + round(44 * math.sin(a))), fill=sombra + (255,))
        d.ellipse((cx - 8, cy - 8, cx + 8, cy + 8), fill=ROJA + (255,))
        d.ellipse((cx - 4, cy - 4, cx + 4, cy + 4), fill=AMARILLO + (255,))
        for a in angulos:  # las cabinas cuelgan siempre derechas
            x, y = cx + round(46 * math.cos(a)), cy + round(46 * math.sin(a))
            d.rectangle((x - 4, y - 2, x + 4, y + 3), fill=tinta + (255,))
            d.rectangle((x - 3, y - 1, x + 3, y), fill=AMARILLO + (255,))
        giros.append(im)
    bombillas.sort()
    carpas = Image.new('RGBA', base.size)
    q = carpas.load()
    for y in range(26, ALTO_ESCENA):
        for x in list(range(0, 60)) + list(range(100, 126)):
            if p[x, y] not in (bandas[y], CREMA) and all(abs(x - a) + abs(y - b) > 2 for a, b, _ in bombillas):
                q[x, y] = p[x, y] + (255,)
    luces = []
    for n in range(3):
        im = carpas.copy()
        d = ImageDraw.Draw(im)
        cable = [(x, y - 3) for x, y, _ in bombillas]
        cable = [(-1, cable[0][1] - 1)] + cable + [(320, cable[-1][1] - 1)]
        d.line(cable, fill=tinta + (255,))
        for k, (x, y, c) in enumerate(bombillas):
            tono = c if k % 3 == n else tuple(int(v * .5) for v in c)
            d.point([(x + a, y + b) for a, b in rombo], fill=tono + (255,))
        luces.append(im)
    return cielo, giros, luces


def escalera(base):
    """Los peldanos de la escalera mecanica, que suben; solo ellos: lo demas no se mueve."""
    p = base.load()
    r = []
    for n in range(4):
        im = Image.new('RGBA', base.size)
        for y in range(base.height):
            for x in range(base.width):
                if p[x, y] == rgb('#689cb1'):
                    im.putpixel((x, y), rgb('#c4e6f2' if (x + n * 2) % 8 < 4 else '#4c7f96') + (255,))
        r.append(im)
    return r


BLANCOS = (150, 208, 272)  # donde se paran los blancos de «Mira» (PixelScene los sigue)
CARTELES = (126, 162, 198, 234, 270)  # donde empieza cada cartel de "steam" (tambien en PixelScene.cs)


def tunel():
    """La pared del metro: a oscuras y, la misma, bajo la linterna. Ladrillo, una tuberia, una caja de luz y la flecha del refugio."""
    random.seed(11)
    im = Image.new('RGB', (320, ALTO_ESCENA), rgb('#4b2f2b'))
    d = ImageDraw.Draw(im)
    for fila in range(ALTO_ESCENA // 6 + 1):
        for n in range(-1, 24):
            x = n * 14 + (7 if fila % 2 else 0)
            c = rgb(random.choice(('#a5604a', '#9a5745', '#b06a50', '#8f4f40')))
            d.rectangle((x + 1, fila * 6 + 1, x + 13, fila * 6 + 5), fill=c)
            d.line((x + 1, fila * 6 + 1, x + 13, fila * 6 + 1), fill=tuple(min(255, v + 22) for v in c))
    for x0, y0, x1, y1, c in ((0, 13, 319, 13, '#d9c9a3'), (0, 14, 319, 15, '#8d9bb0'), (0, 16, 319, 16, '#4a5568')):  # tuberia
        d.rectangle((x0, y0, x1, y1), fill=rgb(c))
    for x in range(20, 320, 60):
        d.rectangle((x, 12, x + 3, 17), fill=rgb('#64718a'))
    d.rectangle((268, 20, 288, 36), fill=rgb('#64718a'))  # caja de luz
    d.rectangle((269, 21, 287, 35), fill=rgb('#a3b0c2'))
    d.rectangle((271, 23, 285, 29), fill=rgb('#ffb020'))
    for x, y in ((279, 24), (278, 25), (277, 26), (278, 26), (279, 26), (280, 26), (279, 27), (278, 28)):
        d.point((x, y), fill=rgb('#05070d'))
    casa, rojo = ((150, 27), (158, 20), (166, 27)), rgb('#f4f7fd')  # la casa y la flecha pintadas a mano
    d.line(casa, fill=rojo, width=2)
    d.rectangle((152, 28, 164, 37), outline=rojo, width=2)
    d.line((172, 31, 192, 31), fill=rojo, width=2)
    d.line((187, 26, 192, 31, 187, 36), fill=rojo, width=2)
    luz = im.copy()
    p = luz.load()
    for y in range(luz.height):
        for x in range(luz.width):
            r, g, b = p[x, y]
            p[x, y] = (min(255, int(r * 1.05)), min(255, int(g * .98)), int(b * .82))
    return im.point(lambda v: int(v * .16) + 6), luz


def cartelera():
    """La pared de un cine de barrio con sus carteles: uno se ilumina cada vez (PixelScene)."""
    random.seed(11)
    im = Image.new('RGB', (320, ALTO_ESCENA), rgb('#1a1626'))
    d = ImageDraw.Draw(im)
    for fila in range(10):
        for n in range(-1, 28):
            x = n * 12 + (6 if fila % 2 else 0)
            d.rectangle((x, fila * 4, x + 10, fila * 4 + 2), fill=rgb(random.choice(('#2c2438', '#30283d', '#292134', '#342b40'))))
    d.rectangle((0, 38, 319, 43), fill=rgb('#221f33'))
    d.line((0, 38, 319, 38), fill=rgb('#4a4160'))
    for n, x in enumerate(CARTELES):
        cielo, luna, monte, sello = (rgb(c) for c in PORTADAS[n % len(PORTADAS)])
        d.rectangle((x - 2, 2, x + 23, 35), fill=rgb('#0b0e16'))
        d.rectangle((x - 1, 3, x + 22, 34), fill=rgb('#6b5a48'))
        d.rectangle((x, 4, x + 21, 33), fill=cielo)
        d.ellipse((x + 3 + n * 2 % 9, 7, x + 8 + n * 2 % 9, 12), fill=luna)
        for k in range(22):
            alto = 20 + abs((k * (3 + n % 2)) % 16 - 8) // 2 - (3 if (k // 5 + n) % 2 else 0)
            d.line((x + k, alto, x + k, 33), fill=monte)
        d.rectangle((x + 5, 27, x + 16, 29), fill=sello)
        d.rectangle((x + 7, 31, x + 14, 31), fill=luna)
    return im


def tiro():
    """La cerca donde practican: tablas, tres blancos de papel y botellas."""
    random.seed(5)
    im = Image.new('RGB', (320, ALTO_ESCENA), rgb('#15131f'))
    d = ImageDraw.Draw(im)
    for n in range(0, 320, 11):
        c = rgb(random.choice(('#4a3a34', '#54413a', '#403230', '#4d3b32')))
        alto = random.choice((0, 0, 1, 2))
        d.rectangle((n, alto, n + 9, 36), fill=c)
        d.line((n, alto, n, 36), fill=tuple(v + 16 for v in c))
        for _ in range(3):
            y = random.randrange(4, 34)
            d.line((n + 3, y, n + 3 + random.randrange(1, 5), y), fill=tuple(v - 12 for v in c))
    for y in (7, 27):  # travesanos
        d.rectangle((0, y, 319, y + 2), fill=rgb('#6b5145'))
        d.line((0, y, 319, y), fill=rgb('#80624f'))
        d.line((0, y + 3, 319, y + 3), fill=rgb('#2c2226'))
    d.rectangle((0, 37, 319, 43), fill=rgb('#262338'))
    for _ in range(40):
        x, y = random.randrange(320), random.randrange(38, 44)
        d.line((x, y, x + random.randrange(2, 9), y), fill=rgb(random.choice(('#322e49', '#1d1a2c'))))
    for x in BLANCOS:
        d.rectangle((x - 13, 4, x + 13, 31), fill=rgb('#c9bc9a'))
        d.rectangle((x - 13, 30, x + 13, 31), fill=rgb('#8f8468'))
        for r, c in ((11, '#a8423f'), (8, '#e0d5b4'), (5, '#a8423f'), (2, '#f4e9c8')):
            d.ellipse((x - r, 17 - r, x + r, 17 + r), fill=rgb(c))
        for a, b in ((-6, 12), (4, 22), (-9, 24), (8, 9)):  # agujeros de bala
            d.point((x + a + x % 3, b), fill=rgb('#1a1722'))
    for x, c in ((172, '#4f8f6a'), (178, '#8a5a33'), (236, '#4f8f6a'), (243, '#5b86a8')):  # botellas
        d.rectangle((x, 30, x + 2, 36), fill=rgb(c))
        d.rectangle((x + 1, 27, x + 1, 30), fill=rgb(c))
        d.line((x, 31, x, 34), fill=rgb('#d9e4d4'))
    return im


def velo():
    """La escena se funde con el panel por la izquierda y por abajo, con trama."""
    im = Image.new('RGBA', (320, ALTO_ESCENA))
    for y in range(ALTO_ESCENA):
        for x in range(320):
            if not (trama(x, y, min(1, x / 150)) and (y < ALTO_ESCENA - 6 or trama(x, y, (ALTO_ESCENA - y) / 7))):
                im.putpixel((x, y), (0, 0, 0, 255))  # la aplicacion lo pinta del color del panel de cada seccion
    return im


def escenas(studio):
    r = {'velo': [velo()]}
    for n, (seccion, (fondo, fila, cielo)) in enumerate(ESCENAS.items()):
        base = franja(studio, fondo, fila)
        if seccion == 'ajustes':
            base = sin_lluvia(base)
        r[seccion] = [noche(base)] + ([noche(con_rayo(base, cielo))] if seccion == 'ajustes' else [])
        r[seccion + '-frente'] = [noche(c) for c in con_luces(frente(base, cielo), n)]
    tren, pilares = metro(Image.open(studio / 'fondos/subway.png').convert('RGB'))
    r['sprays'], r['sprays-frente'] = [noche(tren)], [noche(pilares)]
    r['linterna'], r['linterna-luz'] = ([capa] for capa in tunel())
    r['mira'] = [noche(tiro(), .8)]
    r['steam'], r['steam-luz'] = [noche(cartelera(), .55)], [cartelera()]
    cielo, giros, luces = noria(franja(studio, 'dark_carnival', 18), 18)
    r['fondos'], r['fondos-noria'], r['fondos-frente'] = [noche(cielo)], [noche(c) for c in giros], [noche(c) for c in luces]
    centro = franja(studio, 'dead_center', 40).transpose(Image.Transpose.FLIP_LEFT_RIGHT)  # asi la escalera queda a la derecha, sin velo
    r['personalizar'], r['personalizar-frente'] = [noche(centro)], [noche(c) for c in escalera(centro)]
    return r


# ---------- Lo que pasa por las escenas ----------

def dibujo(filas, colores):
    filas = filas.split()
    im = Image.new('RGBA', (len(filas[0]), len(filas)))
    for y, fila in enumerate(filas):
        assert len(fila) == im.width, fila
        for x, c in enumerate(fila):
            if c != '.':
                im.putpixel((x, y), rgb(colores[c]) + (255,))
    return im


def vida():
    ave = dict(k='#151327')
    alto = dibujo('k.....k .k...k. ..k.k.. ...k... .......', ave)
    medio = dibujo('....... ....... kkkkkkk ...k... .......', ave)
    bajo = dibujo('....... ....... ..kkk.. .k.k.k. k.....k', ave)
    aparato = dict(k='#100e1f', m='#34304b', v='#5b9bb5', r='#ff4d5e', R='#5a2730', g='#5e566f')
    cuerpo = """
...........k................ ........kkkkkkk............. ......kvvkkkkkkkk.........k. .....kvvvkkkkkkkkkkkkkkkkkkk .....kkkkkkkkkkkkkkkkkkkk.k. ......mkkkkkkkkk............
........m...m............... ......mmmmmmmmm............."""
    aspas = ('..ggggggggggggggggggg.......', '......kkkkkkkkkkk...........', '..ggggggggggggggggggg.......', '........kkkkkkk.............')
    helicoptero = []
    for n, aspa in enumerate(aspas):
        im = dibujo(aspa + cuerpo, aparato)
        d = ImageDraw.Draw(im)
        d.point((26, 2 if n % 2 else 6), fill=rgb('#5e566f') + (255,))  # la helice de cola
        d.point((14, 6), fill=rgb(aparato['r' if n < 2 else 'R']) + (255,))
        helicoptero.append(im)
    avion = dibujo("""
k................ kk............... kkk....kkk....... .kkkkkkkkkkkkkk.. ..kkkkkkkkkkkkkkk ....kkkkk........ ...kkk...........""", dict(k='#1d1b32'))
    vacio = dibujo('.kkk. kdddk kwyok kyyok kyyok kyyok kyyok kyyok kyyok .kdk. kwyok .kkk.', dict(k='#05070d', d='#7a4a10', w='#fff0c0', y='#ffd166', o='#c98a1c'))
    grande = vacio.resize((vacio.width * 8, vacio.height * 8), Image.Resampling.NEAREST)
    casquillo = []
    for giro in range(8):  # una vuelta entera, girado en grande para que los bordes queden limpios
        im = Image.new('RGBA', (13 * 8, 13 * 8))
        im.paste(grande, ((im.width - grande.width) // 2, (im.height - grande.height) // 2))
        casquillo.append(im.rotate(-45 * giro, Image.Resampling.NEAREST).resize((13, 13), Image.Resampling.NEAREST))
    return {'cuervo': [alto, medio, bajo, medio], 'helicoptero': helicoptero, 'avion': [avion], 'casquillo': casquillo}


def grupos(im, elegir):
    p, (w, h), vistos, r = im.load(), im.size, set(), []
    for y in range(h):
        for x in range(w):
            if (x, y) in vistos or not elegir(p[x, y]):
                continue
            pila, g = [(x, y)], []
            vistos.add((x, y))
            while pila:
                a, b = pila.pop()
                g.append((a, b))
                for c in ((a + 1, b), (a - 1, b), (a, b + 1), (a, b - 1)):
                    if 0 <= c[0] < w and 0 <= c[1] < h and c not in vistos and elegir(p[c]):
                        vistos.add(c)
                        pila.append(c)
            r.append(g)
    return r


# ---------- La pared de ladrillo ----------

def ladrillo():
    random.seed(7)
    im = Image.new('RGB', (112, 48), rgb('#04060b'))
    d = ImageDraw.Draw(im)
    for fila in range(6):
        for n in range(-1, 5):
            x = n * 28 + (14 if fila % 2 else 0)
            c = rgb(random.choices(('#070a12', '#080b14', '#06090f', '#0a0d17'), (6, 4, 4, 1))[0])
            d.rectangle((x + 1, fila * 8 + 1, x + 27, fila * 8 + 7), fill=c)
    # Lo que se sale por la derecha entra por la izquierda: la baldosa no tiene costura
    for fila in range(1, 6, 2):
        im.paste(im.crop((99, fila * 8 + 1, 112, fila * 8 + 8)).resize((13, 7)), (0, fila * 8 + 1))
    return im


def main():
    args = argparse.ArgumentParser()
    args.add_argument('--studio', required=True, help='carpeta EITO_Studio de la biblioteca de EITO')
    args.add_argument('--hoja')
    args = args.parse_args()
    studio = pathlib.Path(args.studio)
    iconos = menu()
    for nombre, cuadros in iconos.items():
        guardar(tira(cuadros), f'menu/{nombre}.png')
    for nombre, cuadros in temas().items():
        guardar(tira(cuadros), f'temas/{nombre}.png')
    for nombre, cuadros in clases().items():
        guardar(tira(cuadros), f'clases/{nombre}.png')
    for nombre, puntos in EDITOR.items():
        guardar(tira([con(VACIO, *puntos)]), f'editor/{nombre}.png')
    piezas_ = objetos()
    propios = {n: con_reflejo(cuadrado(im)) for n, im in piezas_.items() if '-' not in n}
    for nombre, cuadros in propios.items():
        guardar(tira(cuadros), f'objetos/{nombre}.png')
    for nombre, archivo in (('botiquin', 'medkit'), ('municion', 'ammo_pile'), ('pastillas', 'pills'), ('molotov', 'molotov'), ('bomba', 'pipe_bomb')):
        guardar(Image.open(studio / f'objetos/items/items_{archivo}.png').convert('RGBA'), f'objetos/{nombre}.png')
    for nombre, cuadros in emergencia().items():
        guardar(tira(cuadros), f'objetos/{nombre}.png')
    for nombre, im in arma().items():
        guardar(im, f'objetos/{nombre}.png')
    municion = Image.open(studio / 'objetos/items/items_ammo_pile.png').convert('RGBA')
    for nombre, cuadros in acciones(piezas_, municion.crop((0, 0, municion.height, municion.height)), studio).items():
        guardar(tira(cuadros), f'objetos/{nombre}-accion.png')
    for carpeta, piezas in (('escenas', escenas(studio)), ('vida', vida())):
        for nombre, cuadros in piezas.items():
            guardar(tira(cuadros), f'{carpeta}/{nombre}.png')
    guardar(ladrillo(), 'ladrillo.png')
    total = sum(f.stat().st_size for f in SALIDA.rglob('*.png'))
    print(f'{len(list(SALIDA.rglob("*.png")))} archivos, {total / 1024:.0f} KB')
    if args.hoja:
        g = Image.new('RGB', (1500, 1500), (12, 17, 27))
        y = 4
        for cuadros in iconos.values():
            t = tira(cuadros).resize((len(cuadros) * 16 * 4, 64), 0)
            g.paste(t, (4, y), t)
            y += 68
        x = 480
        for n, c in enumerate(list(propios.values()) + []):
            t = c[0].resize((c[0].width * 4, c[0].height * 4), 0)
            g.paste(t, (480 + n % 3 * 340, 4 + n // 3 * 310), t)
        g.save(args.hoja)


if __name__ == '__main__':
    main()
