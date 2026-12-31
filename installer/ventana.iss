{ The window of the installer: a panel like the ones of EITOX on the left, the safe room on the right. One question at a
  time, and none that the installer can answer by itself: whether EITOX is there, whole, old or newer (Situacion).
  The pages of Inno Setup stay underneath, out of sight: «Instalar» walks through them, so its checks still count. }

const
  Ancho = 900;
  Alto = 540;
  AnchoPanel = 340;
  Margen = 32;
  Desinstalador = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{{#AppGuid}}_is1';
  DesinstaladorViejo = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{{#LegacyAppGuid}}_is1';
  HashDeEitox = '{#GetSHA256OfFile(AddBackslash(PublishDir) + "EITOX.exe")}';

  bPrincipal = 0;
  bSegundo = 1;
  bEnlace = 2;
  bCarpeta = 3;
  bAnimar = 4;
  Botones = 5;

type
  TSituacion = (sNueva, sActualizar, sReparar, sIgual, sMasNueva);
  TMomento = (mInicio, mLicencia, mOcupado, mInstalando, mListo, mFallo);
  TBoton = record
    Control: TBitmapButton;
    Texto: String;
    Visto: String; { how it was last drawn, not to draw it again for nothing }
  end;

var
  Panel: TPanel;
  Rotulo, Barra: TBitmapImage;
  Lema, Titulo, Cuerpo, Carpeta, Porciento: TNewStaticText;
  Atajo: TNewCheckBox;
  Texto: TNewMemo;
  Boton: array [0..4] of TBoton;
  Arco, Borrador: TBitmap;
  Hay: TSituacion;
  Momento: TMomento;
  VersionPuesta, CarpetaPuesta, IdiomaPuesto: String;
  PuestaParaTodos: Boolean;
  Reloj, UltimoLatido, UltimaMirada: Longword;
  Avance, AvanceVisto: Extended;
  BloquesVistos: Integer;
  DeleteUserData: Boolean;

function GetCursorPos(var P: TPunto): Boolean; external 'GetCursorPos@user32.dll stdcall';
function WindowFromPoint(X, Y: Integer): Longword; external 'WindowFromPoint@user32.dll stdcall';
function GetAsyncKeyState(Key: Integer): Word; external 'GetAsyncKeyState@user32.dll stdcall';
function FindWindowEx(Parent, After, ClassName: Longword; Title: String): Longword; external 'FindWindowExW@user32.dll stdcall';
function GetClassName(Wnd: Longword; Name: String; Max: Integer): Integer; external 'GetClassNameW@user32.dll stdcall';
function UpdateWindow(Wnd: Longword): Boolean; external 'UpdateWindow@user32.dll stdcall';
function PostMessage(Wnd, Msg, W, L: Longword): Boolean; external 'PostMessageW@user32.dll stdcall';
function SetForegroundWindow(Wnd: Longword): Boolean; external 'SetForegroundWindow@user32.dll stdcall';

{ ---------------------------------------------------------------- What is installed }

function BuscarPuesta(Raiz: Integer): Boolean;
begin
  Result := RegQueryStringValue(Raiz, Desinstalador, 'Inno Setup: App Path', CarpetaPuesta);
  if Result then
  begin
    RegQueryStringValue(Raiz, Desinstalador, 'DisplayVersion', VersionPuesta);
    RegQueryStringValue(Raiz, Desinstalador, 'Inno Setup: Language', IdiomaPuesto);
  end;
end;

function MirarQueHay: TSituacion;
var
  Suya, Nuestra: Int64;
  Exe: String;
begin
  Result := sNueva;
  PuestaParaTodos := False;
  if not BuscarPuesta(HKCU) then
  begin
    PuestaParaTodos := BuscarPuesta(HKLM);
    if not PuestaParaTodos then
      Exit;
  end;

  Exe := AddBackslash(CarpetaPuesta) + 'EITOX.exe';
  StrToVersion('{#FileVersion}', Nuestra);
  if GetPackedVersion(Exe, Suya) then
  begin
    if ComparePackedVersion(Suya, Nuestra) > 0 then
      Result := sMasNueva
    else if ComparePackedVersion(Suya, Nuestra) < 0 then
      Result := sActualizar
    else if FileExists(AddBackslash(CarpetaPuesta) + 'eitox-cli.exe') and (CompareText(GetSHA256OfFile(Exe), HashDeEitox) = 0) then
      Result := sIgual
    else
      Result := sReparar;
  end
  else if VersionPuesta = '{#AppVersion}' then
    Result := sReparar
  else if StrToVersion(VersionPuesta, Suya) and StrToVersion('{#AppVersion}', Nuestra) and (ComparePackedVersion(Suya, Nuestra) > 0) then
    Result := sMasNueva
  else
    Result := sActualizar;
end;

{ EITOX for one person and for everybody are two places. Inno Setup goes on its own to the one that is in use, unless
  somebody orders the other with /ALLUSERS or /CURRENTUSER: then there would be two. }
function OtroSitio: Boolean;
begin
  Result := (Hay <> sNueva) and (PuestaParaTodos <> IsAdminInstallMode);
end;

{ Nobody has it open: neither EITOX, still closing, nor an antivirus that looks at it }
function Libre(const Archivo: String): Boolean;
var
  Intento: TFileStream;
begin
  Result := not FileExists(Archivo);
  if not Result then
    try
      Intento := TFileStream.Create(Archivo, fmOpenReadWrite or fmShareExclusive);
      Intento.Free;
      Result := True;
    except
    end;
end;

function InitializeSetup: Boolean;
var
  Vueltas: Integer;
  Suyos: String;
begin
  Hay := MirarQueHay;
  Result := True;
  if OtroSitio then
  begin
    SuppressibleMsgBox(CustomMessage('OtherPlace'), mbInformation, MB_OK, IDOK);
    Result := False;
  end
  else if WizardSilent then
  begin
    { An update from EITOX, or somebody who installs it on many computers: nobody is there to answer }
    if Hay = sMasNueva then
      Result := False
    else
    begin
      { With a file in use, Inno Setup answers «Abort» for nobody and undoes the update: it waits a little first }
      Suyos := AddBackslash(CarpetaPuesta);
      Vueltas := 0;
      while (Vueltas < 60) and (CheckForMutexes('{#AppMutexes}')
        or ((Hay <> sNueva) and not (Libre(Suyos + 'EITOX.exe') and Libre(Suyos + 'eitox-cli.exe')))) do
      begin
        Sleep(250);
        Vueltas := Vueltas + 1;
      end;
      Result := not CheckForMutexes('{#AppMutexes}');
    end;
  end
  else if CheckForMutexes('Local\{#AppName}.Setup') then
  begin
    { This same window is already open: it comes to the front }
    SetForegroundWindow(FindWindowByWindowName(FmtMessage(SetupMessage(msgSetupWindowTitle), ['{#AppName}'])));
    Result := False;
  end
  else
    CreateMutex('Local\{#AppName}.Setup');
end;

{ ---------------------------------------------------------------- Buttons }

{ Where things are drawn before anybody sees them }
function Pizarra(W, H: Integer): TCanvas;
begin
  if Borrador = nil then
    Borrador := TBitmap.Create;
  if Borrador.Width < W then
    Borrador.Width := W;
  if Borrador.Height < H then
    Borrador.Height := H;
  Result := Borrador.Canvas;
end;

procedure Caja(Lienzo: TCanvas; X, Y, W, H, Color: Integer);
begin
  Lienzo.Pen.Color := Color;
  Lienzo.Brush.Style := bsSolid;
  Lienzo.Brush.Color := Color;
  Lienzo.Rectangle(X, Y, X + W, Y + H);
end;

procedure Marco(Lienzo: TCanvas; W, H, Grueso, Color: Integer);
begin
  { Without its corners: the way EITOX draws every edge }
  Caja(Lienzo, Grueso, 0, W - Grueso * 2, Grueso, Color);
  Caja(Lienzo, Grueso, H - Grueso, W - Grueso * 2, Grueso, Color);
  Caja(Lienzo, 0, Grueso, Grueso, H - Grueso * 2, Color);
  Caja(Lienzo, W - Grueso, Grueso, Grueso, H - Grueso * 2, Color);
end;

procedure Dibujar(I: Integer);
var
  B: TBitmapButton;
  C: TCanvas;
  W, H, P, X, Y, Giro: Integer;
  Encima, Pulsado, Foco: Boolean;
  Donde: TPunto;
  Aspecto: String;
begin
  B := Boton[I].Control;
  if not B.Visible then
    Exit;
  Encima := B.Enabled and GetCursorPos(Donde) and (WindowFromPoint(Donde.X, Donde.Y) = B.Handle);
  Pulsado := Encima and (GetAsyncKeyState(1) >= $8000);
  Foco := B.Focused;
  Giro := 0;
  if (I = bPrincipal) and (Encima or Foco) and ConAnimacion then
    Giro := ((GetTickCount * Fps div 1000) * 5) mod 256;
  Aspecto := Format('%s|%d|%d|%d|%d', [Boton[I].Texto, Ord(Encima), Ord(Pulsado), Ord(Foco), Giro]);
  if Aspecto = Boton[I].Visto then
    Exit;
  Boton[I].Visto := Aspecto;

  W := B.Bitmap.Width;
  H := B.Bitmap.Height;
  P := ScaleX(2);
  C := Pizarra(W, H);
  C.Font.Name := 'Rubik';
  C.Font.Style := [];
  Y := 0;
  case I of
    bPrincipal:
      begin
        StretchBlt(C.Handle, 0, 0, W, H, Arco.Canvas.Handle, Giro, 0, 256, 1, SRCCOPY);
        Caja(C, 0, 0, P, P, cPanel);
        Caja(C, W - P, 0, P, P, cPanel);
        Caja(C, 0, H - P, P, P, cPanel);
        Caja(C, W - P, H - P, P, P, cPanel);
        if Encima then
          Caja(C, P * 2, P * 2, W - P * 4, H - P * 4, cAccionClara)
        else
          Caja(C, P * 2, P * 2, W - P * 4, H - P * 4, cAccion);
        if Pulsado then
        begin
          Caja(C, P * 2, P * 2, W - P * 4, P, $AFA8A2);
          Y := P;
        end
        else
        begin
          Caja(C, P * 2, H - P * 4, W - P * 4, P * 2, $AFA8A2);
          Y := -P div 2;
        end;
        C.Font.Name := 'Rubik Medium';
        C.Font.Color := cFondo;
        C.Font.Height := -ScaleY(17);
      end;
    bSegundo, bAnimar:
      begin
        Caja(C, 0, 0, W, H, cPanel);
        if Encima then
          Caja(C, P, P, W - P * 2, H - P * 2, $322118)
        else
          Caja(C, P, P, W - P * 2, H - P * 2, cPanel2);
        if Encima or Foco then
          Marco(C, W, H, P, cAcento)
        else
          Marco(C, W, H, P, cBordeControl);
        if Pulsado then
          Y := P div 2;
        C.Font.Color := cTexto;
        C.Font.Height := -ScaleY(14);
        if I = bAnimar then
          C.Font.Height := -ScaleY(12);
      end;
  else
    begin
      Caja(C, 0, 0, W, H, cPanel);
      if Foco then
        Marco(C, W, H, P, cAcento);
      C.Font.Color := cAcento;
      C.Font.Height := -ScaleY(13);
      if Encima then
        C.Font.Style := [fsUnderline];
    end;
  end;

  C.Brush.Style := bsClear;
  X := (W - C.TextWidth(Boton[I].Texto)) div 2;
  if (I = bEnlace) or (I = bCarpeta) then
    X := ScaleX(4);
  C.TextOut(X, (H - C.TextHeight(Boton[I].Texto)) div 2 + Y, Boton[I].Texto);
  BitBlt(B.Bitmap.Canvas.Handle, 0, 0, W, H, C.Handle, 0, 0, SRCCOPY);
  Volcar(C.Handle, B.Handle, 2, 2, W, H);
end;

procedure Poner(I: Integer; const Mensaje: String);
begin
  Boton[I].Control.Visible := Mensaje <> '';
  if Mensaje = '' then
    Exit;
  Boton[I].Texto := CustomMessage(Mensaje);
  Boton[I].Control.Caption := Boton[I].Texto;
  Dibujar(I);
end;

{ ---------------------------------------------------------------- Moments }

procedure Mostrar(Nuevo: TMomento); forward;

procedure DibujarBarra;
var
  Bloque, Hueco, Total, Llenos, Desde, I: Integer;
  Cuanto: String;
  C: TCanvas;
begin
  Bloque := ScaleX(8);
  Hueco := ScaleX(2);
  Total := (Barra.Width - ScaleX(8) + Hueco) div (Bloque + Hueco);
  Llenos := Round(AvanceVisto * Total);
  Cuanto := Format('%d %%', [Round(AvanceVisto * 100)]);
  if Porciento.Caption <> Cuanto then
    Porciento.Caption := Cuanto;
  if Llenos = BloquesVistos then
    Exit;
  BloquesVistos := Llenos;
  Desde := (Barra.Width - Total * (Bloque + Hueco) + Hueco) div 2;
  C := Pizarra(Barra.Width, Barra.Height);
  Caja(C, 0, 0, Barra.Width, Barra.Height, cPanel);
  Caja(C, ScaleX(2), ScaleX(2), Barra.Width - ScaleX(4), Barra.Height - ScaleX(4), cFondo);
  Marco(C, Barra.Width, Barra.Height, ScaleX(2), cBordeControl);
  for I := 0 to Llenos - 1 do
  begin
    Caja(C, Desde + I * (Bloque + Hueco), ScaleY(4), Bloque, Barra.Height - ScaleY(8), cBien);
    Caja(C, Desde + I * (Bloque + Hueco), ScaleY(4), Bloque, ScaleY(2), $C4F5A0);
  end;
  BitBlt(Barra.Bitmap.Canvas.Handle, 0, 0, Barra.Width, Barra.Height, C.Handle, 0, 0, SRCCOPY);
  Volcar(C.Handle, Panel.Handle, Barra.Left, Barra.Top, Barra.Width, Barra.Height);
end;

procedure AbrirEitox;
var
  Codigo: Integer;
  Exe: String;
begin
  if CarpetaPuesta = '' then
    CarpetaPuesta := WizardDirValue;
  Exe := AddBackslash(CarpetaPuesta) + 'EITOX.exe';
  ExecAsOriginalUser(Exe, '', ExtractFileDir(Exe), SW_SHOW, ewNoWait, Codigo);
end;

{ Asks its window to close, like the X does: EITOX says goodbye by itself. By class too, because a folder called EITOX that
  is open in the Explorer has the same title. }
procedure CerrarEitox;
var
  Cual: Longword;
  Clase: String;
begin
  Cual := FindWindowEx(0, 0, 0, '{#AppName}');
  while Cual <> 0 do
  begin
    SetLength(Clase, 64);
    SetLength(Clase, GetClassName(Cual, Clase, 64));
    if Pos('HwndWrapper', Clase) = 1 then
      PostMessage(Cual, $0010, 0, 0); { WM_CLOSE }
    Cual := FindWindowEx(0, Cual, 0, '{#AppName}');
  end;
end;

procedure Salir;
begin
  if Momento = mListo then
    WizardForm.NextButton.OnClick(WizardForm.NextButton)
  else
    WizardForm.Close;
end;

{ «Instalar»: through the hidden pages, which check the folder and the space, until one of them stops or it installs. }
procedure Avanzar;
var
  Antes: Integer;
begin
  if CheckForMutexes('{#AppMutexes}') then
  begin
    Mostrar(mOcupado);
    Exit;
  end;
  repeat
    Antes := WizardForm.CurPageID;
    WizardForm.NextButton.OnClick(WizardForm.NextButton);
  until (WizardForm.CurPageID = Antes) or (WizardForm.CurPageID >= wpPreparing);
end;

procedure ElegirCarpeta;
var
  Donde: String;
begin
  Donde := WizardForm.DirEdit.Text;
  if BrowseForFolder(CustomMessage('PickFolder'), Donde, True) then
  begin
    if CompareText(ExtractFileName(RemoveBackslash(Donde)), '{#AppName}') <> 0 then
      Donde := AddBackslash(Donde) + '{#AppName}';
    WizardForm.DirEdit.Text := Donde;
    Mostrar(mInicio);
  end;
end;

function Guia: String;
begin
  if ActiveLanguage = 'en' then
    Result := 'README.txt'
  else
    Result := 'LEEME.txt';
end;

procedure AlPulsar(Sender: TObject);
var
  Codigo: Integer;
begin
  if Sender = Boton[bPrincipal].Control then
  begin
    case Momento of
      mInicio:
        if (Hay = sIgual) or (Hay = sMasNueva) then
        begin
          AbrirEitox;
          Salir;
        end
        else
          Avanzar;
      mLicencia: Mostrar(mInicio);
      mOcupado: CerrarEitox;
      mListo:
        begin
          AbrirEitox;
          Salir;
        end;
      mFallo: Salir;
    end;
  end
  else if Sender = Boton[bSegundo].Control then
  begin
    if Momento = mOcupado then
      Mostrar(mInicio)
    else
      Salir;
  end
  else if Sender = Boton[bCarpeta].Control then
    ElegirCarpeta
  else if Sender = Boton[bEnlace].Control then
  begin
    if Momento = mListo then
      ShellExecAsOriginalUser('open', AddBackslash(WizardDirValue) + Guia, '', '', SW_SHOW, ewNoWait, Codigo)
    else
      Mostrar(mLicencia);
  end
  else
  begin
    ConAnimacion := not ConAnimacion;
    if ConAnimacion then
      Poner(bAnimar, 'StopMotion')
    else
      Poner(bAnimar, 'StartMotion');
  end;
end;

procedure AlTeclear(Sender: TObject; var Key: Word; Shift: TShiftState);
begin
  { Enter does what the big button says, unless another one has the focus }
  if (Key = 13) and Boton[bPrincipal].Control.Visible and not Boton[bSegundo].Control.Focused and not Boton[bEnlace].Control.Focused and
    not Boton[bCarpeta].Control.Focused and not Boton[bAnimar].Control.Focused then
  begin
    Key := 0;
    AlPulsar(Boton[bPrincipal].Control);
  end;
end;

procedure Decir(const Arriba, Abajo: String);
begin
  Titulo.Caption := Arriba;
  Titulo.AdjustHeight;
  Cuerpo.Top := Titulo.Top + Titulo.Height + ScaleY(12);
  Cuerpo.Caption := Abajo;
  Cuerpo.AdjustHeight;
end;

procedure Mostrar(Nuevo: TMomento);
var
  I: Integer;
  Pide: Boolean;
begin
  Momento := Nuevo;
  Pide := (Nuevo = mInicio) and (Hay <> sIgual) and (Hay <> sMasNueva);
  Carpeta.Visible := Pide and (Hay = sNueva);
  Atajo.Visible := Carpeta.Visible;
  Texto.Visible := Nuevo = mLicencia;
  Cuerpo.Visible := Nuevo <> mLicencia;
  Barra.Visible := Nuevo = mInstalando;
  Porciento.Visible := Barra.Visible;
  Poner(bCarpeta, '');
  Poner(bEnlace, '');
  case Nuevo of
    mInicio:
      begin
        case Hay of
          sNueva:
            begin
              Decir(CustomMessage('NewTitle'), CustomMessage('NewText'));
              Carpeta.Caption := CustomMessage('Folder') + ': ' + MinimizePathName(WizardForm.DirEdit.Text, Carpeta.Font, Carpeta.Width - ScaleX(130));
              Poner(bPrincipal, 'Install');
              Poner(bCarpeta, 'Change');
            end;
          sActualizar:
            begin
              Decir(CustomMessage('UpdateTitle'), FmtMessage(CustomMessage('UpdateText'), [VersionPuesta]));
              Poner(bPrincipal, 'Update');
            end;
          sReparar:
            begin
              Decir(CustomMessage('RepairTitle'), CustomMessage('RepairText'));
              Poner(bPrincipal, 'Repair');
            end;
          sIgual:
            Decir(CustomMessage('SameTitle'), CustomMessage('SameText'));
          sMasNueva:
            Decir(CustomMessage('NewerTitle'), FmtMessage(CustomMessage('NewerText'), [VersionPuesta]));
        end;
        if Pide then
        begin
          Poner(bEnlace, 'License');
          Poner(bSegundo, 'Cancel');
          Rodar(tomaCerrada);
        end
        else
        begin
          Poner(bPrincipal, 'Open');
          Poner(bSegundo, 'Close');
          Rodar(tomaAbre);
        end;
      end;
    mLicencia:
      begin
        Decir(CustomMessage('LicenseTitle'), '');
        Poner(bPrincipal, 'Back');
        Poner(bSegundo, '');
      end;
    mOcupado:
      begin
        Decir(CustomMessage('BusyTitle'), CustomMessage('BusyText'));
        Poner(bPrincipal, 'CloseApp');
        Poner(bSegundo, 'Cancel');
      end;
    mInstalando:
      begin
        if WizardSilent then
          Decir(CustomMessage('UpdatingTitle'), CustomMessage('UpdatingSilent'))
        else if Hay = sActualizar then
          Decir(CustomMessage('UpdatingTitle'), CustomMessage('Installing'))
        else
          Decir(CustomMessage('InstallingTitle'), CustomMessage('Installing'));
        Poner(bPrincipal, '');
        Poner(bSegundo, 'Cancel');
        BloquesVistos := -1;
        DibujarBarra;
        Rodar(tomaCerrada);
      end;
    mListo:
      begin
        Decir(CustomMessage('DoneTitle'), CustomMessage('DoneText'));
        Poner(bPrincipal, 'Open');
        Poner(bEnlace, 'OpenGuide');
        Poner(bSegundo, 'Close');
        Rodar(tomaAbre);
      end;
    mFallo:
      begin
        Decir(CustomMessage('FailTitle'), WizardForm.PreparingLabel.Caption);
        Poner(bPrincipal, 'Close');
        Poner(bSegundo, '');
      end;
  end;
  if WizardForm.Visible and Boton[bPrincipal].Control.Visible then
    WizardForm.ActiveControl := Boton[bPrincipal].Control;
  { The focus passes through whatever is there while the others hide, and its frame would stay }
  for I := 0 to Botones - 1 do
    Boton[I].Control.Invalidate;
end;

{ ---------------------------------------------------------------- What moves }

procedure Latir;
var
  I: Integer;
begin
  UltimoLatido := GetTickCount;
  MoverEscena;
  for I := 0 to Botones - 1 do
    Dibujar(I);
  if Momento = mInstalando then
  begin
    if ConAnimacion and (Avance < 1) then
      AvanceVisto := AvanceVisto + (Avance - AvanceVisto) * 0.18
    else
      AvanceVisto := Avance;
    DibujarBarra;
  end;
end;

procedure AlLatir(Ventana, Mensaje, Id, Hora: Longword);
begin
  Latir;
  if UltimoLatido - UltimaMirada < 400 then
    Exit;
  UltimaMirada := UltimoLatido;
  if (Momento = mOcupado) and not CheckForMutexes('{#AppMutexes}') then
    Avanzar
  else if (WizardForm.CurPageID = wpPreparing) and (Momento <> mFallo) and not WizardSilent then
  begin
    { Windows says who uses the files (EITOX is closed by now: its command line, an antivirus…): close them and go on }
    if WizardForm.PreparingYesRadio.Visible then
    begin
      WizardForm.PreparingYesRadio.Checked := True;
      WizardForm.NextButton.OnClick(WizardForm.NextButton);
    end
    else if WizardForm.PreparingErrorBitmapImage.Visible then
      Mostrar(mFallo);
  end;
end;

{ ---------------------------------------------------------------- The window }

function NuevoTexto(Arriba, Letra, Color: Integer): TNewStaticText;
begin
  Result := TNewStaticText.Create(WizardForm);
  Result.Parent := Panel;
  Result.StyleElements := [];
  Result.AutoSize := False;
  Result.WordWrap := True;
  Result.ShowAccelChar := False;
  Result.Color := cPanel;
  Result.Font.Name := 'Rubik';
  Result.Font.Height := -ScaleY(Letra);
  Result.Font.Color := Color;
  Result.SetBounds(ScaleX(Margen), ScaleY(Arriba), ScaleX(AnchoPanel - Margen * 2), ScaleY(Letra + 8));
end;

procedure NuevoBoton(I: Integer; Donde: TWinControl; X, Y, W, H: Integer);
var
  B: TBitmapButton;
begin
  B := TBitmapButton.Create(WizardForm);
  B.Parent := Donde;
  { It keeps 2 pixels around the picture for the focus that Windows draws }
  B.SetBounds(X - 2, Y - 2, W + 4, H + 4);
  B.BackColor := cPanel;
  B.Bitmap.Width := W;
  B.Bitmap.Height := H;
  B.Cursor := crHand;
  B.OnClick := @AlPulsar;
  B.TabOrder := I;
  Boton[I].Control := B;
end;

{ The window itself keeps the color of its style, so ours goes on a panel }
function NuevoPanel(Ventana: TForm; Cuanto: Integer): TPanel;
begin
  Result := TPanel.Create(Ventana);
  Result.Parent := Ventana;
  Result.StyleElements := [];
  Result.ParentBackground := False;
  Result.BevelOuter := bvNone;
  Result.Color := cPanel;
  Result.SetBounds(0, 0, Cuanto, Ventana.ClientHeight);
end;

procedure Esconder(Control: TWinControl);
begin
  Control.Left := -ScaleX(4000);
  Control.TabStop := False;
end;

{ One by one and by name: a pattern would unpack the whole program before the window shows }
function Traer(const Archivo: String): String;
begin
  ExtractTemporaryFile(Archivo);
  Result := ExpandConstant('{tmp}\') + Archivo;
end;

procedure InitializeWizard;
var
  Ficha: AnsiString;
  Licencia: String;
  AnchoUtil: Integer;
begin
  CargarLetra(Traer('Rubik.ttf'));
  CargarLetra(Traer('Silkscreen-Regular.ttf'));
  Peliculas[0] := CargarDibujo(Traer('cerrada.bmp'));
  Peliculas[1] := CargarDibujo(Traer('abre.bmp'));
  Peliculas[2] := CargarDibujo(Traer('abierta.bmp'));
  if ActiveLanguage = 'en' then
  begin
    PonerCartel(Peliculas[0], CargarDibujo(Traer('cartel-cerrada.bmp')));
    PonerCartel(Peliculas[1], CargarDibujo(Traer('cartel-abre.bmp')));
    PonerCartel(Peliculas[2], CargarDibujo(Traer('cartel-abierta.bmp')));
  end;
  Arco := CargarDibujo(Traer('arco.bmp'));
  ConAnimacion := QuiereAnimacion;

  with WizardForm do
  begin
    BorderStyle := bsSingle;
    BorderIcons := [biSystemMenu, biMinimize];
    ClientWidth := ScaleX(Ancho);
    ClientHeight := ScaleY(Alto);
    Position := poScreenCenter;
    KeyPreview := True;
    OnKeyDown := @AlTeclear;
    Esconder(OuterNotebook);
    Esconder(BackButton);
    Esconder(NextButton);
    Esconder(CancelButton);
    NextButton.Default := False;
    Bevel.Visible := False;
    BeveledLabel.Visible := False;
  end;
  BarraDeTitulo(WizardForm.Handle);

  Panel := NuevoPanel(WizardForm, ScaleX(AnchoPanel));
  CrearEscena(WizardForm, Panel.Width, WizardForm.ClientWidth - Panel.Width, WizardForm.ClientHeight);
  AnchoUtil := Panel.Width - ScaleX(Margen) * 2;

  Rotulo := TBitmapImage.Create(WizardForm);
  Rotulo.Parent := Panel;
  Rotulo.Left := ScaleX(Margen);
  Rotulo.Top := ScaleY(40);
  Rotular(Rotulo, Traer('rotulo.bmp'));

  Lema := NuevoTexto(80, 13, cTenue);
  Lema.Caption := CustomMessage('Tagline');
  Titulo := NuevoTexto(136, 24, cTexto);
  Titulo.Font.Name := 'Silkscreen';
  Titulo.Font.Height := -PixelesDeTitulo(22);
  Cuerpo := NuevoTexto(180, 14, cTenue);
  Carpeta := NuevoTexto(306, 13, cTexto);
  Carpeta.WordWrap := False;
  Porciento := NuevoTexto(334, 13, cTexto);

  Barra := TBitmapImage.Create(WizardForm);
  Barra.Parent := Panel;
  Barra.SetBounds(ScaleX(Margen), ScaleY(304), AnchoUtil, ScaleY(22));
  Barra.Bitmap.Width := Barra.Width;
  Barra.Bitmap.Height := Barra.Height;

  Atajo := TNewCheckBox.Create(WizardForm);
  Atajo.Parent := Panel;
  Atajo.SetBounds(ScaleX(Margen), ScaleY(340), AnchoUtil, ScaleY(22));
  Atajo.Font.Name := 'Rubik';
  Atajo.Font.Height := -ScaleY(13);
  Atajo.Caption := CustomMessage('Shortcut');
  Atajo.Checked := True;

  Texto := TNewMemo.Create(WizardForm);
  Texto.Parent := Panel;
  Texto.SetBounds(ScaleX(Margen), ScaleY(180), AnchoUtil, ScaleY(212));
  Texto.Font.Name := 'Rubik';
  Texto.Font.Height := -ScaleY(12);
  Texto.ReadOnly := True;
  Texto.ScrollBars := ssVertical;
  Licencia := 'LICENSE.txt';
  if ActiveLanguage = 'en' then
    Licencia := 'LICENSE.en.txt';
  if LoadStringFromFile(Traer(Licencia), Ficha) then
    Texto.Text := UTF8Decode(Ficha);

  NuevoBoton(bPrincipal, Panel, ScaleX(Margen), ScaleY(412), AnchoUtil, ScaleY(48));
  NuevoBoton(bSegundo, Panel, ScaleX(Margen), ScaleY(470), AnchoUtil, ScaleY(36));
  NuevoBoton(bEnlace, Panel, ScaleX(Margen - 4), ScaleY(376), AnchoUtil, ScaleY(26));
  NuevoBoton(bCarpeta, Panel, ScaleX(AnchoPanel - Margen - 58), ScaleY(302), ScaleX(62), ScaleY(26));
  NuevoBoton(bAnimar, Escena, Escena.Width - ScaleX(132), Escena.Height - ScaleY(40), ScaleX(120), ScaleY(28));
  if ConAnimacion then
    Poner(bAnimar, 'StopMotion')
  else
    Poner(bAnimar, 'StartMotion');

  Toma := tomaCierra; { none yet: Mostrar chooses }
  Mostrar(mInicio);
  { More beats than frames: Windows rounds them to 16 ms, and each frame is only drawn once }
  Reloj := SetTimer(0, 0, 15, CreateCallback(@AlLatir));
end;

procedure DeinitializeSetup;
begin
  if Reloj <> 0 then
    KillTimer(0, Reloj);
end;

{ ---------------------------------------------------------------- What Inno Setup tells }

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := (PageID = wpReady) or ((PageID = wpSelectDir) and (Hay <> sNueva));
end;

{ An update does not bring back a shortcut that the person deleted }
function QuiereAcceso: Boolean;
begin
  if Hay = sNueva then
    Result := Atajo.Checked
  else
    Result := FileExists(ExpandConstant('{autodesktop}\{#AppName}.lnk'));
end;

{ The language EITOX opens in: a note beside it, which each player follows once (LanguageChoice.cs). Updating or repairing
  keeps the one the player has, unless another one was chosen at the start, or this is the first time it is asked. }
procedure EscribirIdioma;
var
  Nota: String;
begin
  Nota := ExpandConstant('{app}\idioma.txt');
  if (Hay = sNueva) or (not WizardSilent and (not FileExists(Nota) or (CompareText(IdiomaPuesto, ActiveLanguage) <> 0))) then
    SaveStringToFile(Nota, ActiveLanguage + ' ' + GetDateTimeString('yyyymmddhhnnss', #0, #0), False);
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
    EscribirIdioma;
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if CurPageID = wpInstalling then
    Mostrar(mInstalando)
  else if CurPageID = wpFinished then
  begin
    Avance := 1;
    Latir;
    if not WizardSilent then
      Mostrar(mListo);
  end;
end;

procedure CurInstallProgressChanged(CurProgress, MaxProgress: Integer);
begin
  if MaxProgress > 0 then
  begin
    { In two steps: here, one whole number divided by another gives a whole number, and that is 0 until the very end }
    Avance := CurProgress;
    Avance := Avance / MaxProgress;
  end;
  { Copying keeps this thread busy: the timer would skip beats }
  if GetTickCount - UltimoLatido >= 1000 div Fps then
    Latir;
end;

procedure CancelButtonClick(CurPageID: Integer; var Cancel, Confirm: Boolean);
begin
  { Before installing there is nothing to lose }
  Confirm := CurPageID = wpInstalling;
end;

{ The «ModLoader» installation (same product, earlier name): its uninstaller removes the old program and shortcuts and
  keeps %LOCALAPPDATA%\ModLoader, which EITOX moves to %LOCALAPPDATA%\EITOX on its first start. }
function LegacyUninstaller(RootKey: Integer; var Command: String): Boolean;
begin
  Result := RegQueryStringValue(RootKey, DesinstaladorViejo, 'UninstallString', Command);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Command: String;
  ResultCode: Integer;
begin
  Result := '';
  if LegacyUninstaller(HKCU, Command) or LegacyUninstaller(HKLM, Command) then
    if not Exec(RemoveQuotes(Command), '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART', '', SW_HIDE, ewWaitUntilTerminated, ResultCode) or (ResultCode <> 0) then
      SuppressibleMsgBox(CustomMessage('LegacyFailed'), mbInformation, MB_OK, IDOK);
end;

{ ---------------------------------------------------------------- Uninstall }

function InitializeUninstall: Boolean;
begin
  Result := True;
  while Result and CheckForMutexes('{#AppMutexes}') do
    Result := SuppressibleMsgBox(FmtMessage(SetupMessage(msgUninstallAppRunningError), ['{#AppName}']), mbError, MB_OKCANCEL, IDCANCEL) = IDOK;
end;

{ The same room, and this time the door closes. }
procedure InitializeUninstallProgressForm;
var
  Lugar: String;
  Letrero: TBitmapImage;
  Fondo: TPanel;
begin
  Lugar := ExpandConstant('{app}\desinstalar\');
  if not FileExists(Lugar + 'abre.bmp') or not FileExists(Lugar + 'rotulo.bmp') then
    Exit; { without its pictures, the usual window }
  CargarLetra(Lugar + 'Rubik.ttf');
  CargarLetra(Lugar + 'Silkscreen-Regular.ttf');
  Peliculas[1] := CargarDibujo(Lugar + 'abre.bmp');
  if FileExists(Lugar + 'cartel-abre.bmp') then
    PonerCartel(Peliculas[1], CargarDibujo(Lugar + 'cartel-abre.bmp'));
  ConAnimacion := QuiereAnimacion;
  with UninstallProgressForm do
  begin
    ClientWidth := ScaleX(560);
    ClientHeight := ScaleY(440);
    Position := poScreenCenter;
    OuterNotebook.Visible := False;
    Bevel.Visible := False;
    BeveledLabel.Visible := False;
    CancelButton.Visible := False;
    Fondo := NuevoPanel(UninstallProgressForm, ClientWidth);
    ProgressBar.Parent := Fondo;
    ProgressBar.SetBounds(ScaleX(24), ScaleY(404), ScaleX(512), ScaleY(12));
    StatusLabel.Parent := Fondo;
    StatusLabel.StyleElements := [];
    StatusLabel.Font.Name := 'Rubik';
    StatusLabel.Font.Height := -ScaleY(14);
    StatusLabel.Font.Color := cTenue;
    StatusLabel.Color := cPanel;
    StatusLabel.SetBounds(ScaleX(24), ScaleY(372), ScaleX(512), ScaleY(22));
    StatusLabel.Caption := CustomMessage('RemovingText');
  end;
  BarraDeTitulo(UninstallProgressForm.Handle);
  CrearEscena(UninstallProgressForm, 0, UninstallProgressForm.ClientWidth, ScaleY(324));
  Letrero := TBitmapImage.Create(UninstallProgressForm);
  Letrero.Parent := Fondo;
  Letrero.Left := ScaleX(24);
  Letrero.Top := ScaleY(338);
  Rotular(Letrero, Lugar + 'rotulo.bmp');
  MostrarCuadro(1, (Peliculas[1].Height div CuadroAlto) - 1);
end;

procedure CerrarPuerta;
var
  Hasta: Longword;
begin
  if (Escena = nil) or UninstallSilent then
    Exit;
  Toma := tomaCierra;
  TomaDesde := GetTickCount;
  Hasta := TomaDesde + 1300;
  repeat
    MoverEscena;
    UpdateWindow(UninstallProgressForm.Handle);
    Sleep(20);
  until (GetTickCount >= Hasta) or not ConAnimacion;
end;

{ The program files go always; the user's data (%LOCALAPPDATA%\EITOX and the runtime extraction folder %TEMP%\.net\EITOX)
  only if the user agrees. Nothing else is touched: not the game, not other programs' folders. }
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
  begin
    { Keeping them is the first button, the one that Enter presses, and what a silent uninstall does }
    DeleteUserData := SuppressibleTaskDialogMsgBox(CustomMessage('DeleteTitle'), CustomMessage('DeleteData'), mbConfirmation,
      MB_YESNO, [CustomMessage('KeepData'), CustomMessage('DropData')], 0, IDYES) = IDNO;
    CerrarPuerta; { now: once the files are gone, the window is too }
  end;
  if (CurUninstallStep = usPostUninstall) and DeleteUserData then
  begin
    DelTree(ExpandConstant('{localappdata}\{#AppName}'), True, True, True);
    DelTree(AddBackslash(GetEnv('TEMP')) + '.net\{#AppName}', True, True, True);
  end;
end;
