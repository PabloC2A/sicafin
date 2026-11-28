# SICAFIN Escritorio

El cliente Avalonia se ejecuta en el puesto de trabajo y consume `SICAFIN.Servicio` por gRPC/TLS. El proyecto de escritorio referencia únicamente `SICAFIN.Contratos`.

## Configurar el puesto

Cree `escritorio.json` junto a `SICAFIN.Escritorio.exe`. Use la dirección HTTPS, el certificado público de la CA interna y la huella SHA-256 de su clave pública (SPKI) entregados por el administrador. La dirección debe coincidir con el certificado del servidor.

```json
{
  "DireccionServidor": "https://sicafin-srv:5443",
  "RutaCertificadoCaInterna": "ca-sicafin.cer",
  "HuellaSpkiCaSha256": "<huella real de 64 caracteres hexadecimales>"
}
```

Una ruta relativa se resuelve desde el directorio de `escritorio.json`. En el inicio de sesión, abra **Conexión al servidor** y seleccione **Comprobar conexión** si necesita verificar la comunicación antes de ingresar sus credenciales. Después de iniciar sesión, el cliente arma el menú con los permisos que devuelve el servicio.

## Publicar el cliente

Publique desde la raíz del repositorio con el SDK fijado en `global.json`.

```powershell
dotnet publish src/SICAFIN.Escritorio -c Release --self-contained false -o publicar/escritorio
```

Distribuya la carpeta `publicar/escritorio` a cada puesto con .NET 10 instalado.
