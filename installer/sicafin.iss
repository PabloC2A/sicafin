; ============================================================================
; SICAFIN · Instalador Oficial Windows x64 (Inno Setup 6.x)
; Datos locales protegidos en %ProgramData%\SICAFIN, transporte TLS LAN y avisos legales
; Compilación: ISCC.exe /DAppVersion=1.0.0 /DDirServicio=..\dist\servicio-win-x64
;                       /DDirEscritorio=..\dist\escritorio-win-x64 installer\sicafin.iss
; ============================================================================

#ifndef AppVersion
  #define AppVersion "1.0.0-rc.1"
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

[Setup]
AppId={{8F9C3F71-4B8E-4A31-9B10-51CAF1400001}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
OutputDir=..\dist\instaladores
OutputBaseFilename=SICAFIN-Setup-{#AppVersion}-win-x64
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
DisableProgramGroupPage=yes
UninstallDisplayName={#AppName} {#AppVersion}
SetupIconFile=..\src\SICAFIN.Escritorio\Assets\Conexion\SicafinIcono.ico
CloseApplications=yes
RestartApplications=no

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

[Dirs]
Name: "{commonappdata}\{#AppName}"; Permissions: admins-full system-full
Name: "{commonappdata}\{#AppName}\datos"; Components: servidor; Permissions: admins-full system-full
Name: "{commonappdata}\{#AppName}\respaldos"; Components: servidor; Permissions: admins-full system-full
Name: "{commonappdata}\{#AppName}\logs"; Components: servidor; Permissions: admins-full system-full

[Files]
; --- Servicio Windows (nunca sobrescribe appsettings.Production.json existente) ---
Source: "{#DirServicio}\*"; DestDir: "{app}\Servicio"; Components: servidor; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "*.pdb,appsettings.Production.json"
Source: "..\docs\LICENCIAS_TERCEROS.md"; DestDir: "{app}"; Flags: ignoreversion

; --- Base inicial solo si no existe una base operativa previa ---
Source: "..\database\sqlite\caja-inicial.db"; DestDir: "{commonappdata}\{#AppName}\datos"; DestName: "caja-semilla.db"; Components: servidor; Flags: onlyifdoesntexist uninsneveruninstall

#if IncluirEscritorio == "1"
; --- Aplicación de Escritorio ---
Source: "{#DirEscritorio}\*"; DestDir: "{app}\Escritorio"; Components: escritorio; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "*.pdb"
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
; Registrar origen de eventos Windows para SICAFIN.Servicio bajo cuenta de mínimo privilegio
Root: HKLM; Subkey: "SYSTEM\CurrentControlSet\Services\EventLog\Application\{#ServiceName}"; ValueType: expandsz; ValueName: "EventMessageFile"; ValueData: "%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\EventLogMessages.dll"; Components: servidor; Flags: uninsdeletekey
Root: HKLM; Subkey: "SYSTEM\CurrentControlSet\Services\EventLog\Application\{#ServiceName}"; ValueType: dword; ValueName: "TypesSupported"; ValueData: "7"; Components: servidor

[Run]
; Registrar o actualizar servicio Windows SICAFIN preservando la cuenta dedicada (sicafin-srv) en actualizaciones
Filename: "{sys}\sc.exe"; Parameters: "create {#ServiceName} binPath= ""\""{app}\Servicio\SICAFIN.Servicio.exe\"""" start= delayed-auto DisplayName= ""SICAFIN Servicio Financiero"""; Components: servidor; Check: not ServicioExiste; Flags: runhidden; StatusMsg: "Registrando servicio Windows SICAFIN..."
Filename: "{sys}\sc.exe"; Parameters: "config {#ServiceName} binPath= ""\""{app}\Servicio\SICAFIN.Servicio.exe\"""" start= delayed-auto DisplayName= ""SICAFIN Servicio Financiero"""; Components: servidor; Check: ServicioExiste; Flags: runhidden; StatusMsg: "Actualizando ruta del servicio Windows SICAFIN..."
Filename: "{sys}\sc.exe"; Parameters: "description {#ServiceName} ""Servicio central gRPC/TLS y motor SQLite3MC cifrado de SICAFIN."""; Components: servidor; Flags: runhidden
Filename: "{sys}\sc.exe"; Parameters: "failure {#ServiceName} reset= 86400 actions= restart/5000/restart/15000/restart/30000"; Components: servidor; Flags: runhidden
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""SICAFIN gRPC TLS 5443"""; Components: servidor; Tasks: firewall; Flags: runhidden
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall add rule name=""SICAFIN gRPC TLS 5443"" dir=in action=allow protocol=TCP localport=5443 remoteip=localsubnet program=""{app}\Servicio\SICAFIN.Servicio.exe"" profile=private,domain"; Components: servidor; Tasks: firewall; Flags: runhidden; StatusMsg: "Configurando regla de firewall LAN..."

[UninstallRun]
Filename: "{sys}\sc.exe"; Parameters: "stop {#ServiceName}"; Components: servidor; Flags: runhidden
Filename: "{sys}\sc.exe"; Parameters: "delete {#ServiceName}"; Components: servidor; Flags: runhidden
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""SICAFIN gRPC TLS 5443"""; Components: servidor; Flags: runhidden

[Code]
function ServicioExiste: Boolean;
var
  codigoSalida: Integer;
begin
  Result := Exec(ExpandConstant('{sys}\sc.exe'), 'query {#ServiceName}', '', SW_HIDE, ewWaitUntilTerminated, codigoSalida)
    and (codigoSalida = 0);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  codigoSalida: Integer;
begin
  Result := '';
  if WizardIsComponentSelected('servidor') and ServicioExiste then
  begin
    Exec(ExpandConstant('{sys}\sc.exe'), 'stop {#ServiceName}', '', SW_HIDE, ewWaitUntilTerminated, codigoSalida);
    Sleep(1500);
  end;
end;

[Messages]
FinishedLabel=La instalación de [name] ha finalizado.%n%nRecuerde: la base de datos y los respaldos cifrados se conservan en %ProgramData%\SICAFIN. Antes de iniciar el servicio Windows {#ServiceName}, asígnele la cuenta dedicada sicafin-srv e inicialice el certificado TLS de la CA interna y la custodia DPAPI.
