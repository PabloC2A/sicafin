# Red, permisos, hora, firma e instalación

Los comandos que cambian el equipo requieren elevación y autorización. No se ejecutaron: son ejemplos.

## Firewall

Abrir solo el puerto del servicio, para la red local y el perfil que corresponda.

```powershell
New-NetFirewallRule -DisplayName 'SICAFIN TLS' -Direction Inbound -Action Allow -Protocol TCP -LocalPort 5443 -RemoteAddress LocalSubnet -Profile Domain,Private -Program 'C:\Ruta\SICAFIN.Servicio.exe'
Get-NetFirewallRule -DisplayName 'SICAFIN TLS'
Remove-NetFirewallRule -DisplayName 'SICAFIN TLS'
```

## Permisos NTFS

La carpeta de la base y de la configuración, solo para la cuenta del servicio y los administradores.

```powershell
icacls 'C:\Ruta\datos' /save permisos-antes.txt /t
icacls 'C:\Ruta\datos' /inheritance:r /grant:r 'sicafin-srv:(OI)(CI)M' '*S-1-5-32-544:(OI)(CI)F' '*S-1-5-18:(OI)(CI)F'
```

`/inheritance:r` quita lo heredado: guardar antes y verificar. Los SID evitan depender del idioma de Windows. No compartir la base por SMB.

## Hora

TLS, vencimientos, sesiones y auditoría dependen del reloj.

```powershell
w32tm /query /status
w32tm /query /configuration
```

Para apuntar a una fuente de la red local (requiere elevación):

```powershell
w32tm /config /manualpeerlist:"<servidor-hora>,0x8" /syncfromflags:manual /update
```

Si el servicio de hora (`W32Time`) está detenido, la consulta falla. Sin internet, definir una fuente de hora en la red local. Registrar en UTC.

## Firma de código

`signtool` viene con el SDK de Windows, en `...\Windows Kits\10\bin\<versión>\x64\`.

```powershell
signtool sign /fd SHA256 /sha1 <huella> /tr <url-sello> /td SHA256 SICAFIN.Servicio.exe
signtool verify /pa /v SICAFIN.Servicio.exe
```

- Sin sello de tiempo, la firma **deja de ser válida cuando vence el certificado**.
- Sin internet hace falta una autoridad de sellado accesible o programar la renovación antes del vencimiento.
- Una firma de CA interna solo es de confianza en equipos que confíen en esa CA, y **Smart App Control no la acepta**: ver `vigencia-2026-12.md`.

## Instalador

El instalador (Inno Setup es de terceros, no de Microsoft: consultar su documentación) debe:

1. Crear o configurar la cuenta y el servicio.
2. Registrar el origen de eventos.
3. Aplicar permisos y regla de firewall.
4. Respaldar antes de actualizar y permitir revertir.
5. No incluir claves ni contraseñas.
