; ============================================================================
; SICAFIN · Instalador Oficial Windows x64 (Inno Setup 6.4+)
; Principios: Separation of Application and Data, Least Privilege,
; Upgrade-Safe Design, Clean Install / Clean Uninstall, Reversible Changes,
; Traceability y Fail Fast.
;
; Compilación:
;   ISCC.exe /DAppVersion=1.0.0-rc.2 /DAppVersionNumerica=1.0.0.0
;            /DAppCommit=<sha> /DDirServicio=..\dist\servicio-win-x64
;            /DDirEscritorio=..\dist\escritorio-win-x64 installer\sicafin.iss
; ============================================================================

#ifndef AppVersion
  #define AppVersion "1.0.0-rc.2"
#endif

#ifndef AppVersionNumerica
  #define AppVersionNumerica "1.0.0.0"
#endif

#ifndef AppCommit
  #define AppCommit "local"
#endif

#ifndef DirServicio
  #define DirServicio "..\dist\servicio-win-x64"
#endif

#ifndef DirEscritorio
  #define DirEscritorio "..\dist\escritorio-win-x64"
#endif

#ifndef IncluirEscritorio
  #define IncluirEscritorio "1"
#endif

#define AppName "SICAFIN"
#define AppPublisher "SICAFIN · Cajas de Ahorro y Comunales del Ecuador"
#define ServiceName "SICAFIN"
#define ServiceAccount "sicafin-srv"
#define FirewallRuleName "SICAFIN gRPC TLS 5443"

[Setup]
AppId={{8F9C3F71-4B8E-4A31-9B10-51CAF1400001}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
AppComments=Commit origen: {#AppCommit}
VersionInfoVersion={#AppVersionNumerica}
VersionInfoTextVersion={#AppVersion}
VersionInfoProductName={#AppName}
VersionInfoProductVersion={#AppVersionNumerica}
VersionInfoProductTextVersion={#AppVersion}
VersionInfoCompany={#AppPublisher}
VersionInfoDescription=Instalador oficial {#AppName} {#AppVersion} ({#AppCommit})
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
PrivilegesRequired=admin
OutputDir=..\dist\instaladores
OutputBaseFilename=SICAFIN-Setup-{#AppVersion}-win-x64
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
DisableProgramGroupPage=yes
UninstallDisplayName={#AppName} {#AppVersion}
#if IncluirEscritorio == "1"
UninstallDisplayIcon={app}\Escritorio\SICAFIN.Escritorio.exe
#else
UninstallDisplayIcon={app}\Servicio\SICAFIN.Servicio.exe
#endif
SetupIconFile=..\src\SICAFIN.Escritorio\Assets\Conexion\SicafinIcono.ico
CloseApplications=yes
CloseApplicationsFilter=*.exe,*.dll
RestartApplications=no
SetupLogging=yes

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Types]
Name: "completa"; Description: "Instalación completa (Servidor LAN + Escritorio)"
Name: "servidor"; Description: "Solo Servidor (Equipo principal con base cifrada SQLite3MC)"
#if IncluirEscritorio == "1"
Name: "escritorio"; Description: "Solo Escritorio (Puesto de ventanilla / contabilidad LAN)"
#endif
Name: "personalizada"; Description: "Instalación personalizada"; Flags: iscustom

[Components]
Name: "servidor"; Description: "Servicio Windows SICAFIN (gRPC/TLS 5443 + SQLite3MC)"; Types: completa servidor personalizada
#if IncluirEscritorio == "1"
Name: "escritorio"; Description: "Aplicación de Escritorio SICAFIN (Avalonia)"; Types: completa escritorio personalizada
#endif

; ============================================================================
; Clean Upgrade: elimina binarios obsoletos SOLO en Program Files ({app}).
; La configuración heredada se migra antes en PrepareToInstall.
; Nunca toca %ProgramData%\SICAFIN.
; ============================================================================
[InstallDelete]
Type: filesandordirs; Name: "{app}\Servicio"; Components: servidor
#if IncluirEscritorio == "1"
Type: filesandordirs; Name: "{app}\Escritorio"; Components: escritorio
#endif

; ============================================================================
; Separation of Application and Data:
; Todas las carpetas de datos/configuración en %ProgramData%\SICAFIN llevan
; uninsneveruninstall y reciben ACLs estrictas con icacls /inheritance:r
; usando SIDs universales en CurStepChanged(ssPostInstall).
; ============================================================================
[Dirs]
Name: "{commonappdata}\{#AppName}"; Flags: uninsneveruninstall
Name: "{commonappdata}\{#AppName}\datos"; Components: servidor; Flags: uninsneveruninstall
Name: "{commonappdata}\{#AppName}\respaldos"; Components: servidor; Flags: uninsneveruninstall
Name: "{commonappdata}\{#AppName}\logs"; Components: servidor; Flags: uninsneveruninstall
Name: "{commonappdata}\{#AppName}\configuracion"; Flags: uninsneveruninstall
Name: "{commonappdata}\{#AppName}\configuracion\servicio"; Components: servidor; Flags: uninsneveruninstall
#if IncluirEscritorio == "1"
Name: "{commonappdata}\{#AppName}\configuracion\escritorio"; Components: escritorio; Flags: uninsneveruninstall
#endif
Name: "{commonappdata}\{#AppName}\certificados"; Flags: uninsneveruninstall

[Files]
; --- Binarios inmutables del Servicio Windows (Program Files) ---
Source: "{#DirServicio}\*"; DestDir: "{app}\Servicio"; Components: servidor; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "*.pdb,appsettings.Production.json,launchSettings.json"
Source: "..\docs\LICENCIAS_TERCEROS.md"; DestDir: "{app}"; Flags: ignoreversion

; --- El esquema y semilla SQLite van embebidos en SICAFIN.Servicio (sin binario .db duplicado) ---

#if IncluirEscritorio == "1"
; --- Binarios inmutables de Escritorio (Program Files) ---
Source: "{#DirEscritorio}\*"; DestDir: "{app}\Escritorio"; Components: escritorio; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "*.pdb,launchSettings.json"
#endif

[Icons]
#if IncluirEscritorio == "1"
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\Escritorio\SICAFIN.Escritorio.exe"; Components: escritorio
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\Escritorio\SICAFIN.Escritorio.exe"; Components: escritorio; Tasks: desktopicon
#endif

[Tasks]
#if IncluirEscritorio == "1"
Name: "desktopicon"; Description: "Crear acceso directo en el escritorio"; GroupDescription: "Accesos directos:"; Components: escritorio
#endif
Name: "firewall"; Description: "Abrir puerto TCP 5443 en el Firewall de Windows (subred local LAN)"; GroupDescription: "Red LAN:"; Components: servidor

[Registry]
; Origen de eventos Windows para SICAFIN.Servicio bajo cuenta dedicada de mínimo privilegio
Root: HKLM; Subkey: "SYSTEM\CurrentControlSet\Services\EventLog\Application\{#ServiceName}"; ValueType: expandsz; ValueName: "EventMessageFile"; ValueData: "%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\EventLogMessages.dll"; Components: servidor; Flags: uninsdeletekey
Root: HKLM; Subkey: "SYSTEM\CurrentControlSet\Services\EventLog\Application\{#ServiceName}"; ValueType: dword; ValueName: "TypesSupported"; ValueData: "7"; Components: servidor

[Run]
; Registrar o actualizar servicio Windows SICAFIN preservando la cuenta dedicada (sicafin-srv)
Filename: "{sys}\sc.exe"; Parameters: "create {#ServiceName} binPath= ""\""{app}\Servicio\SICAFIN.Servicio.exe\"""" start= delayed-auto DisplayName= ""SICAFIN Servicio Financiero"""; Components: servidor; Check: not ServicioExiste; Flags: runhidden; StatusMsg: "Registrando servicio Windows SICAFIN..."
Filename: "{sys}\sc.exe"; Parameters: "config {#ServiceName} binPath= ""\""{app}\Servicio\SICAFIN.Servicio.exe\"""" start= delayed-auto DisplayName= ""SICAFIN Servicio Financiero"""; Components: servidor; Check: ServicioExiste; Flags: runhidden; StatusMsg: "Actualizando ruta del servicio Windows SICAFIN..."
Filename: "{sys}\sc.exe"; Parameters: "description {#ServiceName} ""Servicio central gRPC/TLS y motor SQLite3MC cifrado de SICAFIN."""; Components: servidor; Flags: runhidden
Filename: "{sys}\sc.exe"; Parameters: "failure {#ServiceName} reset= 86400 actions= restart/5000/restart/15000/restart/30000"; Components: servidor; Flags: runhidden
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""{#FirewallRuleName}"""; Components: servidor; Tasks: firewall; Flags: runhidden
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall add rule name=""{#FirewallRuleName}"" dir=in action=allow protocol=TCP localport=5443 remoteip=localsubnet program=""{app}\Servicio\SICAFIN.Servicio.exe"" profile=private,domain"; Components: servidor; Tasks: firewall; Flags: runhidden; StatusMsg: "Configurando regla de firewall LAN..."

[UninstallRun]
; La detención verificada del servicio ocurre en CurUninstallStepChanged(usUninstall) antes de eliminarlo
Filename: "{sys}\sc.exe"; Parameters: "delete {#ServiceName}"; RunOnceId: "EliminarServicioSICAFIN"; Components: servidor; Flags: runhidden
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""{#FirewallRuleName}"""; RunOnceId: "EliminarFirewallSICAFIN"; Components: servidor; Flags: runhidden

[Code]
var
  ServicioEstabaActivo: Boolean;
  RutaUltimoRespaldoPrevio: String;

function DirDatosComunes: String;
begin
  Result := ExpandConstant('{commonappdata}\{#AppName}');
end;

function RutaBaseOperativa: String;
begin
  Result := DirDatosComunes + '\datos\caja.db';
end;

function RutaConfigServicio: String;
begin
  Result := DirDatosComunes + '\configuracion\servicio\servicio.json';
end;

function RutaConfigEscritorio: String;
begin
  Result := DirDatosComunes + '\configuracion\escritorio\escritorio.json';
end;

function BaseOperativaExiste: Boolean;
begin
  Result := FileExists(RutaBaseOperativa);
end;

function DetectarVersionInstalada(const DirApp: String): String;
var
  versionDetectada: String;
begin
  Result := '';
  if FileExists(DirApp + '\Servicio\SICAFIN.Servicio.exe') then
  begin
    if GetVersionNumbersString(DirApp + '\Servicio\SICAFIN.Servicio.exe', versionDetectada) then
    begin
      Result := versionDetectada;
      Exit;
    end;
  end;

  if FileExists(DirApp + '\Escritorio\SICAFIN.Escritorio.exe') then
  begin
    if GetVersionNumbersString(DirApp + '\Escritorio\SICAFIN.Escritorio.exe', versionDetectada) then
      Result := versionDetectada;
  end;
end;

function ServicioExiste: Boolean;
var
  codigoSalida: Integer;
begin
  Result := Exec(ExpandConstant('{sys}\sc.exe'), 'query {#ServiceName}', '', SW_HIDE, ewWaitUntilTerminated, codigoSalida)
    and (codigoSalida = 0);
end;

function ServicioTieneEstado(const TokenEstado: String): Boolean;
var
  codigoSalida: Integer;
  comando: String;
begin
  comando := '/C ""' + ExpandConstant('{sys}\sc.exe') + '" query {#ServiceName} | "' +
    ExpandConstant('{sys}\findstr.exe') + '" /C:"' + TokenEstado + '" >nul"';
  Result := Exec(ExpandConstant('{cmd}'), comando, '', SW_HIDE, ewWaitUntilTerminated, codigoSalida)
    and (codigoSalida = 0);
end;

function CuentaLocalExiste(const NombreCuenta: String): Boolean;
var
  codigoSalida: Integer;
begin
  Result := Exec(ExpandConstant('{sys}\net.exe'), 'user "' + NombreCuenta + '"', '', SW_HIDE, ewWaitUntilTerminated, codigoSalida)
    and (codigoSalida = 0);
end;

function DetenerServicioConEspera(const TimeoutSegundos: Integer): Boolean;
var
  codigoSalida: Integer;
  intentos: Integer;
  maxIntentos: Integer;
begin
  if not ServicioExiste then
  begin
    Result := True;
    Exit;
  end;

  if ServicioTieneEstado('STOPPED') then
  begin
    Result := True;
    Exit;
  end;

  Exec(ExpandConstant('{sys}\sc.exe'), 'stop {#ServiceName}', '', SW_HIDE, ewWaitUntilTerminated, codigoSalida);
  maxIntentos := TimeoutSegundos * 2;
  for intentos := 1 to maxIntentos do
  begin
    Sleep(500);
    if ServicioTieneEstado('STOPPED') then
    begin
      Result := True;
      Exit;
    end;
  end;

  Result := False;
end;

function EjecutarIcacls(const Argumentos: String): Boolean;
var
  codigoSalida: Integer;
begin
  Result := Exec(ExpandConstant('{sys}\icacls.exe'), Argumentos, '', SW_HIDE, ewWaitUntilTerminated, codigoSalida)
    and (codigoSalida = 0);
  if not Result then
    Log('ERROR: icacls devolvió código ' + IntToStr(codigoSalida) + ' para: ' + Argumentos);
end;

function EndurecerCarpetaRestringida(const Ruta: String; const CuentaServicioActiva: Boolean): Boolean;
var
  args: String;
begin
  if not DirExists(Ruta) then
  begin
    Result := True;
    Exit;
  end;

  args := '"' + Ruta + '" /inheritance:r /grant:r "*S-1-5-32-544:(OI)(CI)F" "*S-1-5-18:(OI)(CI)F"';
  if CuentaServicioActiva then
    args := args + ' "{#ServiceAccount}:(OI)(CI)M"';
  Result := EjecutarIcacls(args);
end;

function EndurecerCarpetaLecturaClientes(const Ruta: String): Boolean;
begin
  if not DirExists(Ruta) then
  begin
    Result := True;
    Exit;
  end;

  Result := EjecutarIcacls('"' + Ruta + '" /inheritance:r /grant:r "*S-1-5-32-544:(OI)(CI)F" "*S-1-5-18:(OI)(CI)F" "*S-1-5-32-545:(OI)(CI)RX"');
end;

function EndurecerCarpetaRaizTraversal(const Ruta: String): Boolean;
begin
  if not DirExists(Ruta) then
  begin
    Result := True;
    Exit;
  end;

  Result := EjecutarIcacls('"' + Ruta + '" /inheritance:r /grant:r "*S-1-5-32-544:(OI)(CI)F" "*S-1-5-18:(OI)(CI)F" "*S-1-5-32-545:RX"');
end;

function AplicarPermisosNtfs: Boolean;
var
  cuentaExiste: Boolean;
begin
  cuentaExiste := CuentaLocalExiste('{#ServiceAccount}');
  Result := True;

  if not EndurecerCarpetaRaizTraversal(DirDatosComunes) then Result := False;
  if not EndurecerCarpetaRaizTraversal(DirDatosComunes + '\configuracion') then Result := False;
  if not EndurecerCarpetaLecturaClientes(DirDatosComunes + '\certificados') then Result := False;
  if not EndurecerCarpetaLecturaClientes(DirDatosComunes + '\configuracion\escritorio') then Result := False;

  if WizardIsComponentSelected('servidor') then
  begin
    if not EndurecerCarpetaRestringida(DirDatosComunes + '\datos', cuentaExiste) then Result := False;
    if not EndurecerCarpetaRestringida(DirDatosComunes + '\respaldos', cuentaExiste) then Result := False;
    if not EndurecerCarpetaRestringida(DirDatosComunes + '\logs', cuentaExiste) then Result := False;
    if not EndurecerCarpetaRestringida(DirDatosComunes + '\configuracion\servicio', cuentaExiste) then Result := False;
  end;
end;

function MigrarArchivoSiNoExiste(const Origen, Destino: String; const RestringirDestino: Boolean): Boolean;
var
  dirDestino: String;
begin
  Result := True;
  if (not FileExists(Origen)) or FileExists(Destino) then
    Exit;

  dirDestino := ExtractFileDir(Destino);
  if not ForceDirectories(dirDestino) then
  begin
    Log('ERROR: No se pudo crear la carpeta destino para migrar configuración: ' + dirDestino);
    Result := False;
    Exit;
  end;

  if RestringirDestino then
  begin
    if not EndurecerCarpetaRestringida(dirDestino, CuentaLocalExiste('{#ServiceAccount}')) then
    begin
      Log('ERROR: No se pudieron aplicar ACLs restrictivas antes de migrar configuración del servicio.');
      Result := False;
      Exit;
    end;
  end;

  if not CopyFile(Origen, Destino, False) then
  begin
    Log('ERROR: No se pudo migrar configuración heredada desde ' + Origen + ' hacia ' + Destino);
    Result := False;
    Exit;
  end;

  Log('Configuración heredada migrada desde ' + Origen + ' hacia ' + Destino);
end;

function CopiarSiExisteObligatorio(const Origen, Destino: String): Boolean;
begin
  Result := True;
  if not FileExists(Origen) then
    Exit;

  Result := CopyFile(Origen, Destino, False);
  if not Result then
    Log('ERROR: No se pudo copiar ' + Origen + ' hacia ' + Destino);
end;

function CrearRespaldoPrevioActualizacion(const DirApp: String; var CarpetaRespaldo: String): Boolean;
var
  marcaTiempo: String;
  dirRespaldos: String;
begin
  Result := True;
  CarpetaRespaldo := '';
  if not BaseOperativaExiste then
    Exit;

  dirRespaldos := DirDatosComunes + '\respaldos';
  if not ForceDirectories(dirRespaldos) then
  begin
    Log('ERROR: No se pudo crear la carpeta de respaldos: ' + dirRespaldos);
    Result := False;
    Exit;
  end;

  if not EndurecerCarpetaRestringida(dirRespaldos, CuentaLocalExiste('{#ServiceAccount}')) then
  begin
    Log('ERROR: No se pudieron endurecer permisos NTFS de la carpeta de respaldos antes de respaldar.');
    Result := False;
    Exit;
  end;

  marcaTiempo := GetDateTimeString('yyyymmdd-hhnnss', #0, #0);
  CarpetaRespaldo := dirRespaldos + '\pre-actualizacion-{#AppVersion}-' + marcaTiempo;
  if not ForceDirectories(CarpetaRespaldo) then
  begin
    Log('ERROR: No se pudo crear la carpeta de respaldo previo: ' + CarpetaRespaldo);
    Result := False;
    Exit;
  end;

  if not CopyFile(RutaBaseOperativa, CarpetaRespaldo + '\caja.db', False) then
  begin
    Log('ERROR: No se pudo respaldar caja.db en ' + CarpetaRespaldo);
    Result := False;
    Exit;
  end;

  if not CopiarSiExisteObligatorio(RutaBaseOperativa + '-wal', CarpetaRespaldo + '\caja.db-wal') then
  begin
    Result := False;
    Exit;
  end;

  if not CopiarSiExisteObligatorio(RutaBaseOperativa + '-shm', CarpetaRespaldo + '\caja.db-shm') then
  begin
    Result := False;
    Exit;
  end;

  if not CopiarSiExisteObligatorio(RutaConfigServicio, CarpetaRespaldo + '\servicio.json') then
  begin
    Result := False;
    Exit;
  end;

  if not CopiarSiExisteObligatorio(DirApp + '\Servicio\appsettings.Production.json', CarpetaRespaldo + '\appsettings.Production.json.heredado') then
  begin
    Result := False;
    Exit;
  end;

  Log('Respaldo preventivo previo a actualización creado en: ' + CarpetaRespaldo);
end;

function UpdateReadyMemo(Space, NewLine, MemoUserInfoInfo, MemoDirInfo, MemoTypeInfo,
  MemoComponentsInfo, MemoGroupInfo, MemoTasksInfo: String): String;
var
  dirApp: String;
  versionPrevia: String;
  estadoDatos: String;
  estadoBase: String;
  estadoConfigSrv: String;
  estadoConfigEsc: String;
  bloque: String;
begin
  dirApp := WizardDirValue;
  versionPrevia := DetectarVersionInstalada(dirApp);

  if DirExists(DirDatosComunes) then
    estadoDatos := 'Detectada (se conservará intacta)'
  else
    estadoDatos := 'No existe (se creará con ACLs restrictivas)';

  if BaseOperativaExiste then
    estadoBase := 'DETECTADA (' + RutaBaseOperativa + ') — se preservará con respaldo preventivo automático'
  else
    estadoBase := 'No existe — se inicializará cifrada desde el esquema embebido (SICAFIN.Servicio --inicializar-base)';

  if FileExists(RutaConfigServicio) then
    estadoConfigSrv := 'Detectada en ProgramData (se conservará)'
  else if FileExists(dirApp + '\Servicio\appsettings.Production.json') then
    estadoConfigSrv := 'Detectada versión heredada en Program Files (se migrará a ProgramData)'
  else
    estadoConfigSrv := 'Pendiente de aprovisionar tras instalar';

  if FileExists(RutaConfigEscritorio) then
    estadoConfigEsc := 'Detectada en ProgramData (se conservará)'
  else if FileExists(dirApp + '\Escritorio\escritorio.json') then
    estadoConfigEsc := 'Detectada versión heredada en Program Files (se migrará a ProgramData)'
  else
    estadoConfigEsc := 'Pendiente de aprovisionar tras instalar';

  bloque := 'Verificación previa del entorno SICAFIN:' + NewLine;
  if versionPrevia <> '' then
    bloque := bloque + Space + 'Modo: Actualización desde v' + versionPrevia + ' hacia v{#AppVersion}' + NewLine
  else
    bloque := bloque + Space + 'Modo: Instalación limpia v{#AppVersion}' + NewLine;

  bloque := bloque + Space + 'Carpeta de datos: ' + DirDatosComunes + ' — ' + estadoDatos + NewLine;
  if WizardIsComponentSelected('servidor') then
  begin
    bloque := bloque + Space + 'Base de datos: ' + estadoBase + NewLine;
    bloque := bloque + Space + 'Configuración servicio: ' + estadoConfigSrv + NewLine;
  end;
#if IncluirEscritorio == "1"
  if WizardIsComponentSelected('escritorio') then
    bloque := bloque + Space + 'Configuración escritorio: ' + estadoConfigEsc + NewLine;
#endif

  Result := bloque + NewLine + MemoDirInfo + NewLine + NewLine + MemoTypeInfo + NewLine + NewLine + MemoComponentsInfo;
  if MemoTasksInfo <> '' then
    Result := Result + NewLine + NewLine + MemoTasksInfo;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  dirApp: String;
begin
  Result := '';
  ServicioEstabaActivo := False;
  RutaUltimoRespaldoPrevio := '';
  dirApp := WizardDirValue;

  if WizardIsComponentSelected('servidor') and ServicioExiste then
  begin
    ServicioEstabaActivo := ServicioTieneEstado('RUNNING');
    if not DetenerServicioConEspera(30) then
    begin
      Result := 'No se pudo detener el servicio Windows {#ServiceName} dentro de 30 segundos. ' +
        'Detenga el servicio manualmente (sc stop {#ServiceName}) y vuelva a ejecutar el instalador.';
      Exit;
    end;
  end;

  if WizardIsComponentSelected('servidor') then
  begin
    if not CrearRespaldoPrevioActualizacion(dirApp, RutaUltimoRespaldoPrevio) then
    begin
      Result := 'No se pudo crear el respaldo preventivo completo de la base de datos en ' + DirDatosComunes +
        '\respaldos antes de actualizar. La instalación se canceló sin modificar archivos.';
      Exit;
    end;

    if not MigrarArchivoSiNoExiste(dirApp + '\Servicio\appsettings.Production.json', RutaConfigServicio, True) then
    begin
      Result := 'No se pudo migrar con seguridad la configuración heredada del servicio hacia ' + RutaConfigServicio +
        '. La instalación se canceló antes de reemplazar binarios.';
      Exit;
    end;
  end;

#if IncluirEscritorio == "1"
  if WizardIsComponentSelected('escritorio') then
  begin
    if not MigrarArchivoSiNoExiste(dirApp + '\Escritorio\escritorio.json', RutaConfigEscritorio, False) then
    begin
      Result := 'No se pudo migrar la configuración heredada del escritorio hacia ' + RutaConfigEscritorio +
        '. La instalación se canceló antes de reemplazar binarios.';
      Exit;
    end;
  end;
#endif
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  codigoSalida: Integer;
  aclsOk: Boolean;
begin
  if CurStep = ssPostInstall then
  begin
    aclsOk := AplicarPermisosNtfs;
    if not aclsOk then
    begin
      SuppressibleMsgBox(
        'Advertencia de seguridad: no se pudieron aplicar todos los permisos NTFS restrictivos en ' +
        DirDatosComunes + '. Revise el registro de instalación y endurezca las ACLs antes de iniciar el servicio {#ServiceName}.',
        mbCriticalError, MB_OK, IDOK);
      Exit;
    end;

    if WizardIsComponentSelected('servidor') and BaseOperativaExiste then
    begin
      Log('Ejecutando migración automática de esquema SQLite3MC (--migrar-base)...');
      if not Exec(ExpandConstant('{app}\Servicio\SICAFIN.Servicio.exe'), '--migrar-base', ExpandConstant('{app}\Servicio'), SW_HIDE, ewWaitUntilTerminated, codigoSalida)
        or (codigoSalida <> 0) then
      begin
        SuppressibleMsgBox(
          'La actualización de binarios finalizó, pero la migración de base de datos (--migrar-base) devolvió código ' + IntToStr(codigoSalida) + '.' + #13#10 +
          'El respaldo preventivo previo se conserva en: ' + RutaUltimoRespaldoPrevio + #13#10 +
          'Revise el registro en %ProgramData%\SICAFIN\logs antes de iniciar el servicio {#ServiceName}.',
          mbCriticalError, MB_OK, IDOK);
        Exit;
      end;
    end;

    if WizardIsComponentSelected('servidor') and ServicioEstabaActivo and ServicioExiste then
    begin
      Log('Reiniciando servicio {#ServiceName} tras actualización...');
      Exec(ExpandConstant('{sys}\sc.exe'), 'start {#ServiceName}', '', SW_HIDE, ewWaitUntilTerminated, codigoSalida);
    end;
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
  begin
    if ServicioExiste then
      DetenerServicioConEspera(30);
  end;
end;

[Messages]
FinishedLabel=La instalación de [name] ha finalizado.%n%nBinarios inmutables: [app]%nDatos, configuración y respaldos (preservados en actualizaciones y desinstalaciones): %%ProgramData%%\SICAFIN%n%nEn instalaciones nuevas del servidor, inicialice la base cifrada (SICAFIN.Servicio --inicializar-base), cree el usuario inicial (SICAFIN.Servicio --crear-administrador-inicial [--OperadorIntegral]) y configure %%ProgramData%%\SICAFIN\configuracion\servicio\servicio.json antes de iniciar el servicio {#ServiceName}. En actualizaciones, la base se respalda y migra automáticamente.
