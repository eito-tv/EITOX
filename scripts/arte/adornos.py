"""Botones, separadores, instalador animado y pie de la portada del repositorio (README.md).

uso: python scripts/arte/adornos.py [foto del instalador]

Todo sale de los dibujos de la aplicación, así que se renueva solo volviendo a ejecutarlo. La foto es la ventana de
instalar sin su barra de título (900x540); sin ella no se rehace `instalador.gif`. Escribe en docs/portada/.
"""
import sys
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageFont, ImageStat

RAIZ = Path(__file__).resolve().parents[2]
ASSETS = RAIZ / 'src' / 'ModLoader.App' / 'Assets'
SALIDA = RAIZ / 'docs' / 'portada'
NEAREST = Image.Resampling.NEAREST

ARCO = ['#ff5cc8', '#ff4d5e', '#ff8a3d', '#ffc83d', '#3ddc84', '#00e5ff', '#60a5fa', '#8b7bff']      # el borde de «Jugar»
BAJA = ['..###..', '..###..', '..###..', '#######', '.#####.', '..###..', '...#...', '.......', '#######']
CHARLA = ['#########', '#########', '##.###.##', '#########', '#########', '..###....', '..##.....', '..#......', '.........']
EQUIS = {(0, 0): '#fb923c', (0, 4): '#fb923c', (1, 1): '#ffc83d', (1, 3): '#ffc83d', (2, 2): '#3ddc84',
         (3, 1): '#00e5ff', (3, 3): '#00e5ff', (4, 0): '#60a5fa', (4, 4): '#60a5fa'}


def guarda(nombre, cuadros, tiempo, colores=128):
    """Una sola paleta para todos los cuadros: pesa menos y no parpadea."""
    ancho, alto = cuadros[0].size
    hoja = Image.new('RGB', (ancho, alto * len(cuadros)))
    for n, c in enumerate(cuadros):
        hoja.paste(c.convert('RGB'), (0, n * alto))
    paleta = hoja.quantize(colores, method=Image.Quantize.MEDIANCUT, kmeans=2, dither=Image.Dither.NONE)
    planos = [paleta.crop((0, n * alto, ancho, (n + 1) * alto)) for n in range(len(cuadros))]
    planos[0].save(SALIDA / nombre, save_all=True, append_images=planos[1:], duration=tiempo, loop=0, optimize=False, disposal=1)
    print(f'{nombre}: {ancho}x{alto}, {len(cuadros)} cuadros, {(SALIDA / nombre).stat().st_size // 1024} KB')


def separador(lugar, capas, cuantos, tiempo):
    """La cabecera de esa página en EITOX, con sus luces, su noria o su tormenta en movimiento."""
    tiras = [Image.open(ASSETS / 'Pixel' / 'escenas' / f'{n}.png').convert('RGBA') for n in capas]
    cuadros = []
    for t in range(cuantos):
        c = Image.new('RGBA', (320, 44))
        for tira in tiras:
            x = t % (tira.width // 320) * 320
            c.alpha_composite(tira.crop((x, 0, x + 320, 44)))
        ImageDraw.Draw(c).rectangle((0, 0, 319, 43), outline='#232d3f')
        cuadros.append(c.resize((960, 132), NEAREST))
    guarda(f'separador-{lugar}.gif', cuadros, tiempo, 64)


def boton(nombre, texto, dibujo, principal):
    """Los botones de la aplicación, a 1 px y agrandados: el principal lleva el borde arcoíris dando la vuelta."""
    letra = ImageFont.truetype(str(ASSETS / 'Fonts' / 'Silkscreen-Regular.ttf'), 8)
    largo = round(letra.getlength(texto))
    ancho, alto = largo + 32, 26
    ancho += -(2 * (ancho + alto) - 4) % 64 // 2      # el borde mide un número entero de vueltas de colores
    fondo, tinta, sombra = ('#e8edf5', '#05070d', '#a1a8b4') if principal else ('#121927', '#f4f7fd', '#080b13')
    base = Image.new('RGBA', (ancho, alto), (0, 0, 0, 0))
    d = ImageDraw.Draw(base)
    d.fontmode = '1'
    d.rectangle((1, 1, ancho - 2, alto - 2), fill=fondo)
    d.rectangle((1, alto - 3, ancho - 2, alto - 2), fill=sombra)
    x = (ancho - largo - 12) // 2
    if dibujo is EQUIS:
        for (cx, cy), color in EQUIS.items():
            d.point((x + 1 + cx, 10 + cy), fill=color)
    else:
        for cy, fila in enumerate(dibujo):
            for cx, punto in enumerate(fila):
                if punto == '#':
                    d.point((x + cx, 8 + cy), fill=tinta)
    d.text((x + 12, 7), texto, font=letra, fill=tinta)
    borde = [(i, 0) for i in range(ancho)] + [(ancho - 1, i) for i in range(1, alto)]
    borde += [(i, alto - 1) for i in range(ancho - 2, -1, -1)] + [(0, i) for i in range(alto - 2, 0, -1)]
    esquinas = {(0, 0), (ancho - 1, 0), (0, alto - 1), (ancho - 1, alto - 1)}
    if not principal:
        for p in borde:
            base.putpixel(p, (0, 0, 0, 0) if p in esquinas else (100, 113, 138, 255))
        base.resize((ancho * 4, alto * 4), NEAREST).save(SALIDA / f'{nombre}.png', optimize=True)
        print(f'{nombre}.png: {ancho * 2}x{alto * 2} en la página')
        return
    # En SVG y no en GIF: GitHub pone un control de reproducir encima de los GIF y tapaba el texto.
    puntos = {}
    for y in range(1, alto - 1):
        x = 1
        while x < ancho - 1:
            color, desde = base.getpixel((x, y))[:3], x
            while x < ancho - 1 and base.getpixel((x, y))[:3] == color:
                x += 1
            puntos.setdefault('#%02x%02x%02x' % color, []).append(f'M{desde} {y}h{x - desde}v1h-{x - desde}z')
    dibujos = ''.join(f'<path fill="{c}" d="{"".join(p)}"/>' for c, p in puntos.items())
    vuelta = ''.join(f'<use href="#b" stroke="{c}" style="--d:{-8 * k}px"/>' for k, c in enumerate(ARCO))
    svg = (f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {ancho} {alto}" width="{ancho * 3}" height="{alto * 3}" shape-rendering="crispEdges" role="img" aria-label="Descargar EITOX">'
           '<style>use{stroke-dashoffset:var(--d);animation:v 3.2s steps(32) infinite}@keyframes v{to{stroke-dashoffset:calc(var(--d) - 64px)}}'
           '@media(prefers-reduced-motion:reduce){use{animation:none}}</style>'
           f'<defs><path id="b" fill="none" stroke-dasharray="8 56" d="M.5 .5H{ancho - .5}V{alto - .5}H.5z"/>'
           f'<clipPath id="e"><path d="M1 0H{ancho - 1}V1H{ancho}V{alto - 1}H{ancho - 1}V{alto}H1V{alto - 1}H0V1H1z"/></clipPath></defs>'
           f'<g clip-path="url(#e)">{dibujos}{vuelta}</g></svg>')
    (SALIDA / f'{nombre}.svg').write_text(svg + '\n', encoding='utf-8', newline='\n')
    print(f'{nombre}.svg: {ancho * 3}x{alto * 3} en la página, {len(svg) // 1024} KB')


def aviso_azul():
    """Dónde pulsar en el aviso de Windows. Es un dibujo, no una captura."""
    letra = lambda n, t='segoeui': ImageFont.truetype(f'C:/Windows/Fonts/{t}.ttf', n)
    im = Image.new('RGB', (640, 636), '#0d1117')
    d = ImageDraw.Draw(im)

    def panel(y, alto):
        d.rectangle((0, y, 639, y + alto), fill='#0a4fa8')
        d.text((32, y + 22), 'Windows protegió su PC', font=letra(34, 'segoeuil'), fill='white')
        d.multiline_text((32, y + 80), 'SmartScreen de Microsoft Defender impidió el inicio de\nuna aplicación desconocida. Si la ejecuta, podría poner\nen riesgo su PC.', font=letra(21), fill='white', spacing=5)
        return y + 80 + 3 * 33

    def marca(caja, n):
        x0, y0, x1, y1 = caja
        d.rectangle((x0 - 8, y0 - 6, x1 + 8, y1 + 6), outline='#ffc83d', width=4)
        d.rectangle((x1 + 18, y0 - 6, x1 + 18 + 34, y0 + 28), fill='#ffc83d')
        d.text((x1 + 35, y0 + 11), str(n), font=letra(22, 'segoeuib'), fill='#05070d', anchor='mm')

    y = panel(0, 262)
    d.text((32, y + 10), 'Más información', font=letra(21), fill='white')
    caja = d.textbbox((32, y + 10), 'Más información', font=letra(21))
    d.line((caja[0], caja[3] + 2, caja[2], caja[3] + 2), fill='white', width=1)
    marca(caja, 1)
    y = panel(276, 359)
    d.multiline_text((32, y + 6), 'Aplicación:  EITOX-Setup.exe\nEditor:  Editor desconocido', font=letra(21), fill='white', spacing=5)
    for x, ancho, texto in ((176, 262, 'Ejecutar de todas formas'), (496, 122, 'No ejecutar')):
        d.rectangle((x, 566, x + ancho, 608), fill='white')
        d.text((x + ancho / 2, 586), texto, font=letra(20), fill='#0a3d80', anchor='mm')
    d.rectangle((166, 556, 448, 618), outline='#ffc83d', width=4)
    d.rectangle((126, 570, 160, 604), fill='#ffc83d')
    d.text((143, 587), '2', font=letra(22, 'segoeuib'), fill='#05070d', anchor='mm')
    im.quantize(64, dither=Image.Dither.NONE).save(SALIDA / 'aviso-azul.png', optimize=True)


def instalador(foto):
    """La ventana de instalar: la luz pasa a verde, la puerta se abre y vuelve a empezar."""
    ventana = Image.open(foto).convert('RGB')
    assert ventana.size == (900, 540), ventana.size
    tira = {n: Image.open(RAIZ / 'installer' / 'assets' / f'{n}.bmp').convert('RGB') for n in ('cerrada', 'abre', 'abierta')}
    cuadro = lambda n, k: tira[n].crop((0, k * 270, 300, k * 270 + 270))
    # La escena mide 300 y la ventana enseña 280: se busca en la foto qué parte.
    real = ventana.crop((340, 0, 900, 540)).resize((280, 270), NEAREST).crop((60, 180, 220, 240))
    dif = lambda x: sum(ImageStat.Stat(ImageChops.difference(real, cuadro('cerrada', 0).crop((x + 60, 180, x + 220, 240)))).sum)
    corte = min(range(21), key=dif)
    cuadros, tiempos = [], []
    for nombre, cuales, tiempo in (('cerrada', range(0, 96, 12), 200), ('abre', range(0, 38, 3), 90), ('abierta', range(0, 72, 6), 200)):
        for k in cuales:
            c = ventana.copy()
            c.paste(cuadro(nombre, k).crop((corte, 0, corte + 280, 270)).resize((560, 540), NEAREST), (340, 0))
            cuadros.append(c)
            tiempos.append(tiempo)
    guarda('instalador.gif', cuadros, tiempos, 160)


def pie():
    """Las figuras de «Contornos», con su arcoíris, en la feria de Dark Carnival."""
    capas = [Image.open(ASSETS / 'Escenas' / 'dark_carnival' / f'{n}.png').convert('RGBA') for n in ('cielo', 'fondo', 'frente')]
    escena = Image.new('RGBA', (480, 270))
    for capa in capas:
        escena.alpha_composite(capa.crop((0, 0, 480, 270)))
    ARRIBA, SUELO = 132, 126                          # desde dónde se recorta la escena y dónde pisan las figuras
    escena = Image.blend(escena.crop((0, ARRIBA, 480, ARRIBA + 134)), Image.new('RGBA', (480, 134), '#05070d'), 0.34)
    figuras = [('survivor', 4, 12), ('health_med', 4, 112), ('hurt', 8, 178), ('infected', 12, 256), ('witch_idle', 12, 346), ('ghost', 12, 410)]
    cuadros = []
    for t in range(24):
        c = escena.copy()
        for k, (nombre, n, x) in enumerate(figuras):
            tira = Image.open(ASSETS / 'Contornos' / f'{nombre}.png').convert('RGBA')
            ancho = tira.width // n
            uno = tira.crop((t % n * ancho, 0, (t % n + 1) * ancho, tira.height))
            color = Image.new('RGBA', uno.size, ARCO[(t // 3 + k * 2) % 8])
            solido = uno.getchannel('A').point(lambda a: 255 if a > 127 else 0)
            y = SUELO - tira.height
            for dx, dy in ((-2, 0), (2, 0), (0, -2), (0, 2), (-1, -1), (1, -1), (-1, 1), (1, 1)):
                c.paste(color, (x + dx, y + dy), solido)
            c.alpha_composite(uno, (x, y))
        cuadros.append(c.resize((960, 268), NEAREST))
    guarda('pie.gif', cuadros, 130, 160)


if __name__ == '__main__':
    SALIDA.mkdir(parents=True, exist_ok=True)
    separador('paquetes', ['paquetes', 'paquetes-frente'], 4, 500)
    separador('fondos', ['fondos', 'fondos-noria', 'fondos-frente'], 24, 160)
    separador('reparar', ['reparar', 'reparar-frente'], 4, 500)
    separador('ajustes', ['ajustes', 'ajustes-frente'], 8, [2600, 90, 400, 90, 1800, 400, 400, 400])
    boton('boton-descargar', 'DESCARGAR', BAJA, True)
    boton('boton-pagina', 'VER LA PÁGINA', EQUIS, False)
    boton('boton-discord', 'DISCORD', CHARLA, False)
    aviso_azul()
    pie()
    if len(sys.argv) > 1:
        instalador(sys.argv[1])
