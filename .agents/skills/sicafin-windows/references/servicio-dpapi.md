# Servicio de Windows y DPAPI

## Servicio .NET

- `UseWindowsService` o `AddWindowsService` integra con el administrador de servicios.
- Para que las opciones de recuperación actúen, el proceso debe terminar con código distinto de cero ante un fallo no controlado.
- Instalar (requiere elevación; en `sc.exe` va un espacio después de `=`):

```powershell
sc.exe create SICAFIN binpath= "C:\Ruta\SICAFIN.Servicio.exe" obj= ".\sicafin-srv" start= auto
sc.exe qfailure SICAFIN
```

La contraseña de la cuenta no se escribe en scripts ni en el historial.

- Usar rutas absolutas; para otra raíz de contenido, `--contentRoot` en `binpath`.

## Cuenta

- Por defecto un servicio usa `LocalSystem`: demasiado privilegio.
- Opciones: cuenta dedicada sin inicio interactivo, o cuenta virtual `NT SERVICE\<servicio>` (sin contraseña que administrar).
- El administrador de servicios no guarda ni renueva contraseñas: si caducan, el servicio no arranca.
- El administrador de servicios **carga el perfil** de la cuenta automáticamente.
- La cuenta necesita el derecho «Iniciar sesión como servicio».

## DPAPI

| Ámbito | Quién descifra |
|---|---|
| `CurrentUser` | Procesos de la misma cuenta; normalmente en el mismo equipo |
| `LocalMachine` | **Cualquier** proceso del equipo |

```powershell
$entropia = [Text.Encoding]::UTF8.GetBytes('contexto')
$cifrado = [System.Security.Cryptography.ProtectedData]::Protect($bytes, $entropia, 'CurrentUser')
$claro = [System.Security.Cryptography.ProtectedData]::Unprotect($cifrado, $entropia, 'CurrentUser')
```

- Probado: sin la misma entropía no descifra.
- Cifrar **con la cuenta del servicio**: lo cifrado por un administrador no lo descifra el servicio.
- Cambiar de cuenta, reinstalar Windows o mover la base deja el secreto ilegible: conservar recuperación independiente de DPAPI (en SICAFIN, dos custodios).

## Visor de eventos

- El proveedor `EventLog` registra por defecto desde `Warning`; para menos, configurar `Logging:EventLog:LogLevel`.
- Crear un origen de eventos **exige privilegios de administrador**, porque se revisan todos los registros: hacerlo al instalar.
- Un origen nuevo tarda en quedar activo: crearlo antes del primer arranque.

```powershell
[System.Diagnostics.EventLog]::CreateEventSource('SICAFIN', 'Application')   # elevado, una vez
```

- Sin contraseñas, tokens, claves ni datos personales en los mensajes.
