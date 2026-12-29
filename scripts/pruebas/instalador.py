"""Ensaya el instalador sin tocar el EITOX de verdad ni ponerse delante de nadie.

uso: python scripts/pruebas/instalador.py [carpeta de capturas]

Compila installer/EITOX.iss con otra identidad (nombre, AppId, carpetas, mutex) y un programa de mentira, y lo recorre en un
escritorio de Windows aparte que no se ve: instalar, repetir, reparar, actualizar en silencio, no ir hacia atras, EITOX
abierto y quitar. Al terminar no queda nada instalado.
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


def callado(e, exe):
    """Instala o actualiza sin preguntar, como lo hace EITOX. Si no puede, enseña por que."""
    registro = exe.with_suffix('.log')
    codigo = espera_fin(e.abrir(exe, '/SILENT', '/SUPPRESSMSGBOXES', '/NORESTART', f'/LOG={registro}'))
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


def quitar_a_mano(e, datos_van, foto):
    e.abrir(APP / 'unins000.exe', '/LANG=es')
    v, b = dialogo(e, '¿Quieres quitar')
    foto(v, '9-quitar')
    u.PostMessageW(w.HWND(b['Sí']), 0xF5, 0, 0)
    v, b = dialogo(e, 'tus datos')
    foto(v, '10-datos')
    foto(Ventana(e, 'TUninstallProgressForm'), '11-quitando')
    u.PostMessageW(w.HWND(b['Borrar todo' if datos_van else 'Conservar mis datos']), 0xF5, 0, 0)
    v, b = dialogo(e, 'se quitó')
    foto(v, '12-adios')
    u.PostMessageW(w.HWND(b['Aceptar']), 0xF5, 0, 0)
    hasta(lambda: not APP.exists())


def quitar(e):
    """En silencio: conserva los datos."""
    if (APP / 'unins000.exe').exists():
        espera_fin(e.abrir(APP / 'unins000.exe', '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART'))
        hasta(lambda: not APP.exists())


def recorrido(fotos, tmp):
    assert puesta() is None and not APP.exists(), 'queda un ensayo anterior'
    e = Escritorio()
    with ThreadPoolExecutor(3) as juntas:
        vieja, nueva, siguiente = juntas.map(lambda v: compilar(tmp, *v), (('0.5.0', '0.5.0.1'), ('0.6.0', '0.6.0.4'), ('0.7.0', '0.7.0.1')))
    acceso = Path(os.environ['APPDATA']) / f'Microsoft/Windows/Start Menu/Programs/{NOMBRE}.lnk'

    def foto(v, nombre):
        if fotos:
            v.foto(fotos / f'{nombre}.png')

    try:
        t = time.time()
        p = e.abrir(vieja, '/CURRENTUSER', '/LANG=es')
        v = Ventana(e)
        print(f'      la ventana sale en {time.time() - t:.1f} s')
        v.espera('Instalar EITOX')
        foto(v, '1-nueva')
        repetida = e.abrir(vieja, '/CURRENTUSER', '/LANG=es')
        espera_fin(repetida)
        bien('un segundo instalador a la vez no abre otra ventana', sum(1 for x in e.ventanas() if x[1] == 'TWizardForm') == 1)
        v.pulsa('Al instalar aceptas la licencia')
        v.espera('Licencia')
        foto(v, '2-licencia')
        v.pulsa('Volver')
        v.espera('Instalar EITOX')
        v.pulsa('Crear acceso en el escritorio')
        v.pulsa('Instalar')
        vistos = set()
        hasta(lambda: vistos.update(t for t in v.textos() if t.endswith(' %')) or 'Listo' in v.textos())
        bien(f'la barra avanza poco a poco ({len(vistos)} pasos)', len(vistos - {'0 %', '100 %'}) >= 2)
        time.sleep(2)
        foto(v, '3-listo')
        v.pulsa('Cerrar')
        espera_fin(p)
        bien('instala', puesta() == '0.5.0' and (APP / 'EITOX.exe').exists() and acceso.exists())
        bien('sin acceso en el escritorio si se quita la marca', not (Path.home() / f'Desktop/{NOMBRE}.lnk').exists())

        p = e.abrir(vieja, '/LANG=es')
        v = Ventana(e)
        v.espera('Ya tienes EITOX')
        bien('repetir: lo dice y no ofrece instalar', set(v.botones()) >= {'Abrir EITOX', 'Cerrar'} and not {'Instalar', 'Reparar'} & set(v.botones()))
        time.sleep(2)
        foto(v, '4-ya-esta')
        v.pulsa('Abrir EITOX')
        espera_fin(p)
        hasta(lambda: (DATOS / 'abierto.txt').exists())
        bien('«Abrir EITOX» lo abre')

        p = e.abrir(nueva, '/LANG=es')
        v = Ventana(e)
        v.espera('Actualizar EITOX')
        foto(v, '5-actualizar')
        v.pulsa('Actualizar')
        v.espera('EITOX está abierto')
        foto(v, '6-abierto')
        v.pulsa('Cerrar EITOX')
        v.espera('Listo')
        v.pulsa('Cerrar')
        espera_fin(p)
        bien('actualiza, espera a que EITOX se cierre y sigue solo', puesta() == '0.6.0')

        p = e.abrir(vieja, '/LANG=es')
        v = Ventana(e)
        v.espera('Tienes una más nueva')
        foto(v, '7-mas-nueva')
        bien('no deja ir hacia atras', not {'Instalar', 'Actualizar', 'Reparar'} & set(v.botones()))
        v.pulsa('Cerrar')
        espera_fin(p)
        bien('ni en silencio', espera_fin(e.abrir(vieja, '/SILENT', '/SUPPRESSMSGBOXES', '/NORESTART')) != 0 and puesta() == '0.6.0')

        with open(APP / 'EITOX.exe', 'ab') as f:
            f.write(b'roto')
        p = e.abrir(nueva, '/LANG=es')
        v = Ventana(e)
        v.espera('Reparar EITOX')
        foto(v, '8-reparar')
        v.pulsa('Reparar')
        v.espera('Listo')
        v.pulsa('Cerrar')
        espera_fin(p)
        bien('repara un archivo dañado', (APP / 'EITOX.exe').read_bytes() == (tmp / '0.6.0/EITOX.exe').read_bytes())

        bien('actualiza en silencio, como lo hace EITOX', callado(e, siguiente) == 0 and puesta() == '0.7.0')

        quitar(e)
        bien('quitar en silencio conserva los datos', puesta() is None and (DATOS / 'abierto.txt').exists() and not acceso.exists())

        callado(e, nueva)
        retener(APP / 'EITOX.exe', 3)
        bien('actualiza en silencio aunque otro programa retenga un archivo un momento', callado(e, siguiente) == 0 and puesta() == '0.7.0')
        quitar(e)

        for van in (False, True):
            callado(e, nueva)
            quitar_a_mano(e, van, foto)
            bien('quitar a mano ' + ('borra los datos si se pide' if van else 'conserva los datos'), puesta() is None and DATOS.exists() != van)
    finally:
        for h, clase, texto in e.ventanas():  # solo queda alguna si algo fallo
            if texto == NOMBRE or clase in ('TWizardForm', 'TTaskDialogForm', 'TUninstallProgressForm'):
                pid = w.DWORD()
                u.GetWindowThreadProcessId(w.HWND(h), ctypes.byref(pid))
                subprocess.run(['taskkill', '/F', '/PID', str(pid.value)], capture_output=True)
                time.sleep(0.5)
        quitar(e)
        shutil.rmtree(DATOS, ignore_errors=True)


if __name__ == '__main__':
    destino = Path(sys.argv[1]) if len(sys.argv) > 1 else None
    if destino:
        destino.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix='eitox-instalador-') as carpeta:
        recorrido(destino, Path(carpeta))
