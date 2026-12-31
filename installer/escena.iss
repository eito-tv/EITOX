{ The safe room of EITOX inside the installer. scripts/arte/puerta-instalador.cs films it from the app itself and
  scripts/arte/instalador.py packs it: strips of 300x270 frames, 24 per second, that are copied here with whole pixels. }

const
  CuadroAncho = 300;
  CuadroAlto = 270;
  CartelX = 123; { CARTEL in scripts/arte/instalador.py }
  CartelY = 46;
  CartelAlto = 14;
  Fps = 24;
  { The palette of the app (Themes/Theme.xaml), as BGR }
  cFondo = $0D0705;
  cPanel = $1B110C;
  cPanel2 = $271912;
  cBordeControl = $8A7164;
  cTexto = $FDF7F4;
  cTenue = $C2B0A3;
  cAcento = $FFE500;
  cAccion = $F5EDE8;
  cAccionClara = $FFFFFF;
  cBien = $84DC3D;

  SRCCOPY = $00CC0020;
  COLORONCOLOR = 3;

type
  TPunto = record
    X, Y: Integer;
  end;
  { cerrada: red light, waiting. abre: green light and the door swings. abierta: The Parish outside. cierra: abre, backwards. }
  TToma = (tomaCerrada, tomaAbre, tomaAbierta, tomaCierra);

var
  Escena: TPanel;
  EscenaImagen: TBitmapImage;
  EscenaAumento: Integer;
  Peliculas: array [0..2] of TBitmap;
  Toma: TToma;
  TomaDesde: Longword;
  CuadroVisto: Integer;
  ConAnimacion: Boolean;

function SetTimer(Wnd, Id, Elapse, Proc: Longword): Longword; external 'SetTimer@user32.dll stdcall';
function KillTimer(Wnd, Id: Longword): Longword; external 'KillTimer@user32.dll stdcall';
function GetTickCount: Longword; external 'GetTickCount@kernel32.dll stdcall';
function GetDCEx(Wnd, Clip, Flags: Longword): Longword; external 'GetDCEx@user32.dll stdcall';
function ReleaseDC(Wnd, DC: Longword): Integer; external 'ReleaseDC@user32.dll stdcall';
function SetStretchBltMode(DC: Longword; Mode: Integer): Integer; external 'SetStretchBltMode@gdi32.dll stdcall';
function StretchBlt(DC: Longword; X, Y, W, H: Integer; Src: Longword; SX, SY, SW, SH: Integer; Rop: Longword): Boolean; external 'StretchBlt@gdi32.dll stdcall';
function BitBlt(DC: Longword; X, Y, W, H: Integer; Src: Longword; SX, SY: Integer; Rop: Longword): Boolean; external 'BitBlt@gdi32.dll stdcall';
function AddFontMemResourceEx(Data: AnsiString; Size, Reserved: Longword; var Count: Longword): Longword; external 'AddFontMemResourceEx@gdi32.dll stdcall';
function SystemParametersInfo(Action, Param: Longword; var Value: Integer; WinIni: Longword): Boolean; external 'SystemParametersInfoW@user32.dll stdcall';
function DwmSetWindowAttribute(Wnd, Attribute: Longword; var Value: Integer; Size: Longword): Integer; external 'DwmSetWindowAttribute@dwmapi.dll stdcall delayload';

{ The font lives only in this process, and from memory: no file stays locked for the uninstaller. }
procedure CargarLetra(const Archivo: String);
var
  Datos: AnsiString;
  Cuantas: Longword;
begin
  if LoadStringFromFile(Archivo, Datos) then
    AddFontMemResourceEx(Datos, Length(Datos), 0, Cuantas);
end;

function CargarDibujo(const Archivo: String): TBitmap;
begin
  Result := TBitmap.Create;
  Result.LoadFromFile(Archivo);
end;

{ In English the only thing that changes in the room is the sign of the exit: that piece goes on top of each picture. }
procedure PonerCartel(Dibujo, Cartel: TBitmap);
var
  I: Integer;
begin
  for I := 0 to (Cartel.Height div CartelAlto) - 1 do
    BitBlt(Dibujo.Canvas.Handle, CartelX, I * CuadroAlto + CartelY, Cartel.Width, CartelAlto, Cartel.Canvas.Handle, 0, I * CartelAlto, SRCCOPY);
end;

{ What the person chose in EITOX (Ajustes) counts more than what Windows says. }
function QuiereAnimacion: Boolean;
var
  Ajustes: AnsiString;
  Activa: Integer;
begin
  Activa := 1;
  SystemParametersInfo($1042, 0, Activa, 0); { SPI_GETCLIENTAREAANIMATION }
  Result := Activa <> 0;
  if LoadStringFromFile(ExpandConstant('{localappdata}\{#AppName}\config\settings.json'), Ajustes) then
  begin
    if Pos('"Motion": 2', Ajustes) > 0 then
      Result := True
    else if Pos('"Motion": 1', Ajustes) > 0 then
      Result := False;
  end;
end;

{ Rubik and Silkscreen are drawn at whole multiples of their 8 pixels, as in EITOX. }
function PixelesDeTitulo(Tamano: Integer): Integer;
begin
  Result := ((ScaleY(Tamano) + 4) div 8) * 8;
end;

procedure Rotular(Donde: TBitmapImage; const Archivo: String);
var
  Rotulo: TBitmap;
  Aumento: Integer;
begin
  Rotulo := CargarDibujo(Archivo);
  Aumento := (ScaleX(6) * 2 + 1) div 2;
  Donde.Width := Rotulo.Width * Aumento;
  Donde.Height := Rotulo.Height * Aumento;
  Donde.Bitmap.Width := Donde.Width;
  Donde.Bitmap.Height := Donde.Height;
  SetStretchBltMode(Donde.Bitmap.Canvas.Handle, COLORONCOLOR);
  StretchBlt(Donde.Bitmap.Canvas.Handle, 0, 0, Donde.Width, Donde.Height, Rotulo.Canvas.Handle, 0, 0, Rotulo.Width, Rotulo.Height, SRCCOPY);
  Rotulo.Free;
end;

procedure BarraDeTitulo(Ventana: Longword);
var
  Color: Integer;
begin
  Color := cFondo;
  try
    DwmSetWindowAttribute(Ventana, 35, Color, 4); { DWMWA_CAPTION_COLOR: Windows 11; the others keep their dark bar }
  except
  end;
end;

{ Straight to the window, without asking Windows to repaint it: that is what makes it not flicker. Whoever calls also keeps
  the same picture in the control, for when Windows does ask. }
procedure Volcar(Dibujo, Ventana: Longword; X, Y, W, H: Integer);
var
  DC: Longword;
begin
  DC := GetDCEx(Ventana, 0, $0A); { DCX_CACHE + DCX_CLIPCHILDREN }
  BitBlt(DC, X, Y, W, H, Dibujo, 0, 0, SRCCOPY);
  ReleaseDC(Ventana, DC);
end;

procedure MostrarCuadro(Pelicula, Cuadro: Integer);
var
  Lienzo: Longword;
  Columnas, Filas, Arriba: Integer;
begin
  if (Escena = nil) or (Peliculas[Pelicula] = nil) or (CuadroVisto = Pelicula * 1000 + Cuadro) then
    Exit;
  CuadroVisto := Pelicula * 1000 + Cuadro;
  Columnas := (Escena.Width + EscenaAumento - 1) div EscenaAumento;
  Filas := (Escena.Height + EscenaAumento - 1) div EscenaAumento;
  Arriba := ((CuadroAlto - Filas) * 2) div 5;
  Lienzo := EscenaImagen.Bitmap.Canvas.Handle;
  SetStretchBltMode(Lienzo, COLORONCOLOR);
  StretchBlt(Lienzo, 0, 0, Columnas * EscenaAumento, Filas * EscenaAumento, Peliculas[Pelicula].Canvas.Handle,
    0, Cuadro * CuadroAlto + Arriba, Columnas, Filas, SRCCOPY);
  Volcar(Lienzo, Escena.Handle, 0, 0, Escena.Width, Escena.Height);
end;

procedure MoverEscena;
var
  Cuadro, Total: Integer;
begin
  Cuadro := ((GetTickCount - TomaDesde) * Fps) div 1000;
  if Toma = tomaAbre then
  begin
    Total := Peliculas[1].Height div CuadroAlto;
    if ConAnimacion and (Cuadro < Total) then
    begin
      MostrarCuadro(1, Cuadro);
      Exit;
    end;
    Toma := tomaAbierta;
    TomaDesde := GetTickCount;
    Cuadro := 0;
  end;
  case Toma of
    tomaCerrada: Total := 0;
    tomaAbierta: Total := 2;
  else
    Total := 1;
  end;
  if Toma = tomaCierra then
  begin
    { Faster than it opened: somebody closes it }
    Cuadro := (Peliculas[1].Height div CuadroAlto) - 1 - (Cuadro * 3) div 2;
    if (Cuadro < 0) or not ConAnimacion then
      Cuadro := 0;
    MostrarCuadro(1, Cuadro);
  end
  else if ConAnimacion then
    MostrarCuadro(Total, Cuadro mod (Peliculas[Total].Height div CuadroAlto))
  else
    MostrarCuadro(Total, 0);
end;

procedure Rodar(Nueva: TToma);
begin
  if (Nueva = Toma) or ((Nueva = tomaAbre) and (Toma = tomaAbierta)) then
    Exit;
  Toma := Nueva;
  TomaDesde := GetTickCount;
  MoverEscena;
end;

procedure CrearEscena(Ventana: TForm; Izquierda, Ancho, Alto: Integer);
begin
  Escena := TPanel.Create(Ventana);
  Escena.Parent := Ventana;
  Escena.StyleElements := [];
  Escena.ParentBackground := False;
  Escena.BevelOuter := bvNone;
  Escena.Color := cFondo;
  Escena.SetBounds(Izquierda, 0, Ancho, Alto);
  EscenaImagen := TBitmapImage.Create(Escena);
  EscenaImagen.Parent := Escena;
  EscenaImagen.SetBounds(0, 0, Ancho, Alto);
  EscenaImagen.Bitmap.Width := Ancho;
  EscenaImagen.Bitmap.Height := Alto;
  { The smallest whole number of screen pixels per art pixel that covers the window }
  EscenaAumento := (Alto + CuadroAlto - 1) div CuadroAlto;
  while EscenaAumento * CuadroAncho < Ancho do
    EscenaAumento := EscenaAumento + 1;
  CuadroVisto := -1;
end;
