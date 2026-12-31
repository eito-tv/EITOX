"""Ensaya el instalador sin tocar el EITOX de verdad ni ponerse delante de nadie.

uso: python scripts/pruebas/instalador.py [carpeta de capturas]

Compila installer/EITOX.iss con otra identidad (nombre, AppId, carpetas, mutex) y un programa de mentira, y lo recorre en un
escritorio de Windows aparte que no se ve: instalar, repetir, reparar, actualizar en silencio, no ir hacia atras, EITOX
abierto y quitar. Lo hace entero en español y en ingles, y mira la nota del idioma que lee EITOX. Al terminar no queda nada
instalado.
"""
import ctypes
import os
import shutil
import subprocess
import sys
import tempfile
import threading
import time
import winreg
from concurrent.futures import ThreadPoolExecutor
from ctypes import wintypes as w
from pathlib import Path

RAIZ = Path(__file__).resolve().parents[2]
NOMBRE = 'EITOXPrueba'
GUID = '0E170A00-0000-4000-8000-00000000E170'
PESO = 24_000_000
CLAVE = rf'Software\Microsoft\Windows\CurrentVersion\Uninstall\{{{GUID}}}_is1'
LOCAL = Path(os.environ['LOCALAPPDATA'])
APP = LOCAL / 'Programs' / NOMBRE
DATOS = LOCAL / NOMBRE
u, k, g = ctypes.WinDLL('user32', use_last_error=True), ctypes.WinDLL('kernel32', use_last_error=True), ctypes.WinDLL('gdi32')
for f in (u.CreateDesktopW, u.GetWindowDC, g.CreateCompatibleDC, g.CreateCompatibleBitmap, g.SelectObject):
    f.restype = ctypes.c_void_p
u.SetProcessDpiAwarenessContext(ctypes.c_void_p(-4))
AVISO = ctypes.WINFUNCTYPE(w.BOOL, w.HWND, w.LPARAM)
u.SendMessageW.argtypes = (w.HWND, w.UINT, w.WPARAM, w.LPARAM)

MENTIRA = r'''using System; using System.IO; using System.Threading; using System.Windows; using System.Reflection;
[assembly: AssemblyFileVersion("VERSION")]
static class P { [STAThread] static void Main() { bool mio; using (new Mutex(true, @"Local\EITOXPrueba.SingleInstance", out mio)) {
  var d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EITOXPrueba");
  Directory.CreateDirectory(d); File.WriteAllText(Path.Combine(d, "abierto.txt"), "x");
  new Application().Run(new Window { Title = "EITOXPrueba", Width = 300, Height = 200 }); } } }'''


# Lo que se ve en cada idioma. La clave es como se llama en installer/EITOX.iss, o el boton de Windows
DICE = {
    'es': dict(Install='Instalar', NewTitle='Instalar EITOX', License='Al instalar aceptas la licencia', LicenseTitle='Licencia', Back='Volver',
               Shortcut='Crear acceso en el escritorio', DoneTitle='Listo', Close='Cerrar', SameTitle='Ya tienes EITOX', Open='Abrir EITOX',
               UpdateTitle='Actualizar EITOX', Update='Actualizar', BusyTitle='EITOX está abierto', CloseApp='Cerrar EITOX',
               NewerTitle='Tienes una más nueva', RepairTitle='Reparar EITOX', Repair='Reparar', guia='LEEME.txt', licencia='1. Qué es EITOX',
               quitar='¿Quieres quitar', si='Sí', datos='tus datos', borrar='Borrar todo', guardar='Conservar mis datos', adios='se quitó', ok='Aceptar'),
    'en': dict(Install='Install', NewTitle='Install EITOX', License='By installing you accept the license', LicenseTitle='License', Back='Back',
               Shortcut='Create a desktop shortcut', DoneTitle='All set', Close='Close', SameTitle='You already have EITOX', Open='Open EITOX',
               UpdateTitle='Update EITOX', Update='Update', BusyTitle='EITOX is open', CloseApp='Close EITOX',
               NewerTitle='Yours is newer', RepairTitle='Repair EITOX', Repair='Repair', guia='README.txt', licencia='1. What EITOX is',
               quitar='Remove EITOX', si='Yes', datos='your data', borrar='Delete everything', guardar='Keep my data', adios='was removed', ok='OK'),
}
NOTA = APP / 'idioma.txt'


class Inicio(ctypes.Structure):
    _fields_ = [('cb', w.DWORD), ('r', w.LPWSTR), ('desktop', w.LPWSTR), ('title', w.LPWSTR), ('nums', w.DWORD * 8), ('show', w.WORD),
                ('cb2', w.WORD), ('r2', ctypes.c_void_p), ('std', ctypes.c_void_p * 3)]


class Proceso(ctypes.Structure):
    _fields_ = [('proceso', w.HANDLE), ('hilo', w.HANDLE), ('pid', w.DWORD), ('tid', w.DWORD)]


class Escritorio:
    """Un escritorio aparte: las ventanas existen, se pulsan y se fotografian, pero nadie las ve ni pierden el foco."""

    def __init__(self):
        self.nombre = 'EitoxPrueba'
        self.h = ctypes.c_void_p(u.CreateDesktopW(self.nombre, None, None, 0, 0x10000000, None))
        assert self.h.value and u.SetThreadDesktop(self.h), ctypes.get_last_error()

    def abrir(self, exe, *args):
        info, p = Inicio(), Proceso()
        info.cb, info.desktop = ctypes.sizeof(info), self.nombre
        orden = ctypes.create_unicode_buffer(subprocess.list2cmdline([str(exe), *args]))
        assert k.CreateProcessW(None, orden, None, None, False, 0, None, None, ctypes.byref(info), ctypes.byref(p)), ctypes.get_last_error()
        return p.proceso

    def ventanas(self):
        todas = []

        def una(h, _):
            if u.IsWindowVisible(h):
                todas.append((h, *datos(h)))
            return True
        u.EnumDesktopWindows(self.h, AVISO(una), 0)
        return todas


def datos(h):
    clase, texto = ctypes.create_unicode_buffer(200), ctypes.create_unicode_buffer(4000)
    u.GetClassNameW(w.HWND(h), clase, 200)
    u.SendMessageW(h, 0x0D, 4000, ctypes.cast(texto, ctypes.c_void_p).value)
    return clase.value, texto.value


def hijos(h):
    todos = []

    def uno(c, _):
        if u.IsWindowVisible(c):
            todos.append((c, *datos(c)))
        return True
    u.EnumChildWindows(w.HWND(h), AVISO(uno), 0)
    return todos


def hasta(que, segundos=30):
    limite = time.time() + segundos
    while time.time() < limite:
        r = que()
        if r:
            return r
        time.sleep(0.05)
    raise TimeoutError('no llego')


class Ventana:
    def __init__(self, escritorio, clase='TWizardForm'):
        self.e = escritorio
        self.h = hasta(lambda: next((v[0] for v in escritorio.ventanas() if v[1] == clase), None))

    def textos(self):
        return [t for _, c, t in hijos(self.h) if c == 'TNewStaticText' and t]

    def botones(self):
        return {t: h for h, c, t in hijos(self.h) if c in ('TBitmapButton', 'TNewCheckBox')}

    def espera(self, texto, segundos=60):
        hasta(lambda: any(texto in t for t in self.textos()), segundos)
        time.sleep(0.2)

    def pulsa(self, texto):
        h = self.botones()[texto]
        if datos(h)[0] == 'TNewCheckBox':
            u.PostMessageW(w.HWND(h), 0xF5, 0, 0)  # BM_CLICK
            return
        for m in (0x201, 0x202):
            u.PostMessageW(w.HWND(h), m, 1, 0x000A000A)

    def foto(self, archivo):
        from PIL import Image
        r = w.RECT()
        u.GetWindowRect(w.HWND(self.h), ctypes.byref(r))
        ancho, alto = r.right - r.left, r.bottom - r.top
        dc = ctypes.c_void_p(u.GetWindowDC(w.HWND(self.h)))
        mem = ctypes.c_void_p(g.CreateCompatibleDC(dc))
        mapa = ctypes.c_void_p(g.CreateCompatibleBitmap(dc, ancho, alto))
        g.SelectObject(mem, mapa)
        u.PrintWindow(w.HWND(self.h), mem, 0)
        cabeza = (ctypes.c_int32 * 10)(40, ancho, -alto, 1 | 32 << 16)
        puntos = ctypes.create_string_buffer(ancho * alto * 4)
        g.GetDIBits(mem, mapa, 0, alto, puntos, cabeza, 0)
        g.DeleteDC(mem)
        g.DeleteObject(mapa)
        u.ReleaseDC(w.HWND(self.h), dc)
        Image.frombuffer('RGB', (ancho, alto), puntos, 'raw', 'BGRX', 0, 1).save(archivo)


def compilar(carpeta, version, completa):
    pub = carpeta / version
    pub.mkdir(parents=True)
    fuente = pub / 'm.cs'
    fuente.write_text(MENTIRA.replace('VERSION', completa), encoding='utf-8')
    csc = Path(os.environ['WINDIR']) / 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
    wpf = [f'/r:{csc.parent / "WPF" / d}.dll' for d in ('PresentationFramework', 'PresentationCore', 'WindowsBase')]
    subprocess.run([csc, '/nologo', '/target:winexe', *wpf, '/r:System.Xaml.dll', f'/out:{pub / "EITOX.exe"}', fuente], check=True)
    # Con bastante peso, o la copia seria tan rapida que no se veria avanzar la barra
    (pub / 'eitox-cli.exe').write_bytes((Path(os.environ['WINDIR']) / 'System32/where.exe').read_bytes() + os.urandom(PESO))
    iscc = next(p for p in (LOCAL / 'Programs/Inno Setup 6/ISCC.exe', Path('C:/Program Files (x86)/Inno Setup 6/ISCC.exe')) if p.exists())
    subprocess.run([iscc, '/Q', f'/DAppVersion={version}', f'/DFileVersion={completa}', f'/DPublishDir={pub}', f'/DOutputDir={carpeta}', f'/DAppName={NOMBRE}',
                    f'/DAppGuid={GUID}', f'/DLegacyAppGuid={GUID[:-1]}1', rf'/DAppMutexes=Local\{NOMBRE}.SingleInstance', RAIZ / 'installer/EITOX.iss'], check=True)
    return carpeta / f'{NOMBRE}-Setup-{version}.exe'


def puesta():
    try:
        with winreg.OpenKey(winreg.HKEY_CURRENT_USER, CLAVE) as c:
            return winreg.QueryValueEx(c, 'DisplayVersion')[0]
    except FileNotFoundError:
        return None


def espera_fin(proceso, segundos=60):
    assert k.WaitForSingleObject(proceso, segundos * 1000) == 0, 'no termino'
    codigo = w.DWORD()
    k.GetExitCodeProcess(proceso, ctypes.byref(codigo))
    return codigo.value


def bien(que, verdad=True):
    print(('BIEN  ' if verdad else 'MAL   ') + que, flush=True)
    if not verdad:
        raise SystemExit(1)


def callado(e, exe, *mas):
    """Instala o actualiza sin preguntar, como lo hace EITOX. Si no puede, enseña por que."""
    registro = exe.with_suffix('.log')
    codigo = espera_fin(e.abrir(exe, '/SILENT', '/SUPPRESSMSGBOXES', '/NORESTART', f'/LOG={registro}', *mas))
    if codigo and registro.exists():
        print(f'      codigo {codigo}', *registro.read_text(encoding='utf-8-sig', errors='replace').splitlines()[-14:], sep='\n      ')
    return codigo


def retener(archivo, segundos):
    """Lo tiene abierto un rato, como un antivirus que lo revisa."""
    k.CreateFileW.restype = ctypes.c_void_p
    mano = ctypes.c_void_p(k.CreateFileW(str(archivo), 0x80000000, 1, None, 3, 0, None))
    assert mano.value != ctypes.c_void_p(-1).value, ctypes.get_last_error()
    threading.Timer(segundos, k.CloseHandle, (mano,)).start()


def dialogo(e, trozo):
    """El cuadro de Inno Setup que dice ese trozo, y sus botones."""
    v = Ventana.__new__(Ventana)
    v.e = e
    v.h = hasta(lambda: next((x[0] for x in e.ventanas() if x[1] == 'TTaskDialogForm' and any(trozo in t for _, _, t in hijos(x[0]))), None))
    time.sleep(0.3)
    return v, {t.replace('&', '').strip(): h for h, c, t in hijos(v.h) if c == 'TNewButton'}


def quitar_a_mano(e, datos_van, foto, d):
    e.abrir(APP / 'unins000.exe')  # habla el idioma con el que se instalo
    v, b = dialogo(e, d['quitar'])
    foto(v, '9-quitar')
    u.PostMessageW(w.HWND(b[d['si']]), 0xF5, 0, 0)
    v, b = dialogo(e, d['datos'])
    foto(v, '10-datos')
    foto(Ventana(e, 'TUninstallProgressForm'), '11-quitando')
    u.PostMessageW(w.HWND(b[d['borrar'] if datos_van else d['guardar']]), 0xF5, 0, 0)
    v, b = dialogo(e, d['adios'])
    foto(v, '12-adios')
    u.PostMessageW(w.HWND(b[d['ok']]), 0xF5, 0, 0)
    hasta(lambda: not APP.exists())


def quitar(e):
    """En silencio: conserva los datos."""
    if (APP / 'unins000.exe').exists():
        espera_fin(e.abrir(APP / 'unins000.exe', '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART'))
        hasta(lambda: not APP.exists())


def anotado():
    """El idioma que EITOX leera al abrirse, y cuando se eligio."""
    return NOTA.read_text(encoding='utf-8-sig').split() if NOTA.exists() else None


def pregunta(e):
    """El cuadro del idioma: lo que ofrece, lo que trae marcado y su ventana."""
    v = Ventana.__new__(Ventana)
    v.e, v.h = e, hasta(lambda: next((x[0] for x in e.ventanas() if any(c == 'TNewComboBox' for _, c, _ in hijos(x[0]))), None))
    time.sleep(0.3)
    lista = next(h for h, c, _ in hijos(v.h) if c == 'TNewComboBox')
    ofrece = []
    for i in range(u.SendMessageW(lista, 0x146, 0, 0)):  # CB_GETCOUNT, CB_GETLBTEXT
        t = ctypes.create_unicode_buffer(200)
        u.SendMessageW(lista, 0x148, i, ctypes.cast(t, ctypes.c_void_p).value)
        ofrece.append(t.value)
    return v, lista, ofrece, ofrece[u.SendMessageW(lista, 0x147, 0, 0)]


def elige(e, exe, idioma, *mas):
    """Abre el instalador como lo hace un jugador y elige el idioma; devuelve el proceso y lo que venia marcado."""
    p = e.abrir(exe, *mas)
    v, lista, ofrece, marcado = pregunta(e)
    u.SendMessageW(lista, 0x14E, next(i for i, o in enumerate(ofrece) if o.startswith(idioma)), 0)  # CB_SETCURSEL
    u.SendMessageW(u.GetParent(w.HWND(lista)), 0x111, 1 << 16 | (u.GetDlgCtrlID(w.HWND(lista)) & 0xFFFF), lista)  # CBN_SELCHANGE
    boton = next(h for h, c, t in hijos(v.h) if c == 'TNewButton' and t.replace('&', '') in ('Aceptar', 'OK'))
    u.PostMessageW(w.HWND(boton), 0xF5, 0, 0)
    return p, marcado, ofrece


def hecho(e, p, d, boton):
    v = Ventana(e)
    v.pulsa(d[boton])
    v.espera(d['DoneTitle'])
    v.pulsa(d['Close'])
    espera_fin(p)


def idiomas(e, vieja, nueva, siguiente, fotos):
    """La pregunta del idioma, lo que queda anotado para EITOX y que actualizar o reparar no lo cambia."""
    es, en = DICE['es'], DICE['en']
    de_windows = 'Español' if k.GetUserDefaultUILanguage() & 0x3FF == 0x0A else 'English'
    p = e.abrir(vieja, '/CURRENTUSER')
    v, _, ofrece, marcado = pregunta(e)
    if fotos:
        v.foto(fotos / 'idioma.png')
    bien(f'pregunta el idioma: {ofrece}, marcado {marcado}', len(ofrece) == 2 and marcado.startswith(de_windows))
    u.PostMessageW(w.HWND(next(h for h, c, t in hijos(v.h) if c == 'TNewButton' and t.replace('&', '') in ('Cancelar', 'Cancel'))), 0xF5, 0, 0)
    espera_fin(p)

    p, _, _ = elige(e, vieja, 'English', '/CURRENTUSER')
    Ventana(e).espera(en['NewTitle'])
    hecho(e, p, en, 'Install')
    primera = anotado()
    bien('al elegir ingles, la ventana sale en ingles y se lo dice a EITOX', primera[0] == 'en')

    p, marcado, _ = elige(e, nueva, 'English')
    hecho(e, p, en, 'Update')
    bien('al actualizar viene marcado el de la vez anterior y no se anota otra vez', marcado.startswith('English') and anotado() == primera and puesta() == '0.6.0')

    with open(APP / 'EITOX.exe', 'ab') as f:
        f.write(b'roto')
    p, _, _ = elige(e, nueva, 'English')
    hecho(e, p, en, 'Repair')
    bien('al reparar tampoco', anotado() == primera)

    bien('EITOX se actualiza solo, sin preguntar, y sigue igual', callado(e, siguiente, '/LANG=es') == 0 and anotado() == primera and puesta() == '0.7.0')
    quitar(e)

    callado(e, vieja, '/LANG=en')
    primera = anotado()
    time.sleep(1.1)
    p, _, _ = elige(e, nueva, 'Español')
    hecho(e, p, es, 'Update')
    bien('si al actualizar se elige otro, EITOX cambia', anotado()[0] == 'es' and anotado() != primera and (APP / 'LEEME.txt').exists() and not (APP / 'README.txt').exists())

    NOTA.unlink()  # como quien viene de una version que no preguntaba
    callado(e, siguiente)
    bien('quien viene de una version anterior y se actualiza en silencio sigue como estaba', anotado() is None)
    quitar(e)
    bien('quitar no deja la nota', not APP.exists())


def recorrido(fotos, tmp):
    assert puesta() is None and not APP.exists(), 'queda un ensayo anterior'
    e = Escritorio()
    with ThreadPoolExecutor(3) as juntas:
        versiones = [*juntas.map(lambda v: compilar(tmp, *v), (('0.5.0', '0.5.0.1'), ('0.6.0', '0.6.0.4'), ('0.7.0', '0.7.0.1')))]
    try:
        for idioma in DICE:
            print(f'      --- {idioma}')
            en_un_idioma(e, idioma, *versiones, fotos and fotos / idioma, tmp)
        print('      --- la pregunta')
        idiomas(e, *versiones, fotos)
    finally:
        limpiar(e)


def limpiar(e):
    for h, clase, texto in e.ventanas():  # solo queda alguna si algo fallo
        if texto == NOMBRE or clase in ('TWizardForm', 'TTaskDialogForm', 'TUninstallProgressForm') or any(c == 'TNewComboBox' for _, c, _ in hijos(h)):
            pid = w.DWORD()
            u.GetWindowThreadProcessId(w.HWND(h), ctypes.byref(pid))
            subprocess.run(['taskkill', '/F', '/PID', str(pid.value)], capture_output=True)
            time.sleep(0.5)
    quitar(e)
    shutil.rmtree(DATOS, ignore_errors=True)


def en_un_idioma(e, idioma, vieja, nueva, siguiente, fotos, tmp):
    d, lengua = DICE[idioma], f'/LANG={idioma}'
    if fotos:
        fotos.mkdir(exist_ok=True)
    acceso = Path(os.environ['APPDATA']) / f'Microsoft/Windows/Start Menu/Programs/{NOMBRE}.lnk'

    def foto(v, nombre):
        if fotos:
            v.foto(fotos / f'{nombre}.png')

    t = time.time()
    p = e.abrir(vieja, '/CURRENTUSER', lengua)
    v = Ventana(e)
    print(f'      la ventana sale en {time.time() - t:.1f} s')
    v.espera(d['NewTitle'])
    foto(v, '1-nueva')
    repetida = e.abrir(vieja, '/CURRENTUSER', lengua)
    espera_fin(repetida)
    bien('un segundo instalador a la vez no abre otra ventana', sum(1 for x in e.ventanas() if x[1] == 'TWizardForm') == 1)
    v.pulsa(d['License'])
    v.espera(d['LicenseTitle'])
    foto(v, '2-licencia')
    bien('la licencia sale en su idioma', any(d['licencia'] in t for _, c, t in hijos(v.h) if c == 'TNewMemo'))
    v.pulsa(d['Back'])
    v.espera(d['NewTitle'])
    v.pulsa(d['Shortcut'])
    v.pulsa(d['Install'])
    vistos = set()
    hasta(lambda: vistos.update(t for t in v.textos() if t.endswith(' %')) or d['DoneTitle'] in v.textos())
    bien(f'la barra avanza poco a poco ({len(vistos)} pasos)', len(vistos - {'0 %', '100 %'}) >= 2)
    time.sleep(2)
    foto(v, '3-listo')
    v.pulsa(d['Close'])
    espera_fin(p)
    bien('instala', puesta() == '0.5.0' and (APP / 'EITOX.exe').exists() and acceso.exists())
    bien('deja su guia y le dice el idioma a EITOX', (APP / d['guia']).exists() and anotado()[0] == idioma)
    bien('sin acceso en el escritorio si se quita la marca', not (Path.home() / f'Desktop/{NOMBRE}.lnk').exists())

    p = e.abrir(vieja, lengua)
    v = Ventana(e)
    v.espera(d['SameTitle'])
    bien('repetir: lo dice y no ofrece instalar', set(v.botones()) >= {d['Open'], d['Close']} and not {d['Install'], d['Repair']} & set(v.botones()))
    time.sleep(2)
    foto(v, '4-ya-esta')
    v.pulsa(d['Open'])
    espera_fin(p)
    hasta(lambda: (DATOS / 'abierto.txt').exists())
    bien('«Abrir EITOX» lo abre')

    p = e.abrir(nueva, lengua)
    v = Ventana(e)
    v.espera(d['UpdateTitle'])
    foto(v, '5-actualizar')
    v.pulsa(d['Update'])
    v.espera(d['BusyTitle'])
    foto(v, '6-abierto')
    v.pulsa(d['CloseApp'])
    v.espera(d['DoneTitle'])
    v.pulsa(d['Close'])
    espera_fin(p)
    bien('actualiza, espera a que EITOX se cierre y sigue solo', puesta() == '0.6.0')

    p = e.abrir(vieja, lengua)
    v = Ventana(e)
    v.espera(d['NewerTitle'])
    foto(v, '7-mas-nueva')
    bien('no deja ir hacia atras', not {d['Install'], d['Update'], d['Repair']} & set(v.botones()))
    v.pulsa(d['Close'])
    espera_fin(p)
    bien('ni en silencio', espera_fin(e.abrir(vieja, '/SILENT', '/SUPPRESSMSGBOXES', '/NORESTART')) != 0 and puesta() == '0.6.0')

    with open(APP / 'EITOX.exe', 'ab') as f:
        f.write(b'roto')
    p = e.abrir(nueva, lengua)
    v = Ventana(e)
    v.espera(d['RepairTitle'])
    foto(v, '8-reparar')
    v.pulsa(d['Repair'])
    v.espera(d['DoneTitle'])
    v.pulsa(d['Close'])
    espera_fin(p)
    bien('repara un archivo dañado', (APP / 'EITOX.exe').read_bytes() == (tmp / '0.6.0/EITOX.exe').read_bytes())

    bien('actualiza en silencio, como lo hace EITOX', callado(e, siguiente, lengua) == 0 and puesta() == '0.7.0')

    quitar(e)
    bien('quitar en silencio conserva los datos', puesta() is None and (DATOS / 'abierto.txt').exists() and not acceso.exists())

    callado(e, nueva, lengua)
    retener(APP / 'EITOX.exe', 3)
    bien('actualiza en silencio aunque otro programa retenga un archivo un momento', callado(e, siguiente, lengua) == 0 and puesta() == '0.7.0')
    quitar(e)

    for van in (False, True):
        callado(e, nueva, lengua)
        quitar_a_mano(e, van, foto, d)
        bien('quitar a mano ' + ('borra los datos si se pide' if van else 'conserva los datos'), puesta() is None and DATOS.exists() != van)


if __name__ == '__main__':
    destino = Path(sys.argv[1]) if len(sys.argv) > 1 else None
    if destino:
        destino.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix='eitox-instalador-') as carpeta:
        recorrido(destino, Path(carpeta))
