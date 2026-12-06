---
name: run-sicafin
description: "Trigger: ejecutar, levantar, arrancar, run, probar la app, captura, screenshot de SICAFIN. Compila, lanza y maneja el servicio y el escritorio en Windows."
---

# Ejecutar y manejar SICAFIN (Windows)

`SICAFIN.Servicio` (gRPC/TLS) más `SICAFIN.Escritorio` (Avalonia) con datos desechables, manejados
por `driver.ps1` mediante UI Automation. Las rutas son relativas a la raíz del repositorio.

## Requisitos

Windows con sesión de escritorio, SDK de .NET de `global.json` (verificado con `10.0.404`) y
PowerShell 7 (verificado con `7.7.0`). No se instalan certificados en el almacén de Windows.

## Ruta del agente

Levantar (restaura con `--locked-mode`, compila, prepara datos y abre la ventana):

```powershell
pwsh -File .claude/skills/run-sicafin/driver.ps1 up
```

Iniciar sesión con el usuario de prueba y mirar el resultado:

```powershell
pwsh -File .claude/skills/run-sicafin/driver.ps1 login
```

```powershell
pwsh -File .claude/skills/run-sicafin/driver.ps1 ss
```

Flujo de escritura completo (crear un rol):

```powershell
pwsh -File .claude/skills/run-sicafin/driver.ps1 click "Crear rol"
pwsh -File .claude/skills/run-sicafin/driver.ps1 type "Nombre del rol" "ROL_DEMO_DRIVER"
pwsh -File .claude/skills/run-sicafin/driver.ps1 type "Permisos y topes en centavos" "d13.iniciar_sesion;0"
pwsh -File .claude/skills/run-sicafin/driver.ps1 click "Crear rol"
pwsh -File .claude/skills/run-sicafin/driver.ps1 text
```

La última salida incluye `Rol creado. Identificador: ...`.

Detener y borrar los datos (siempre al terminar):

```powershell
pwsh -File .claude/skills/run-sicafin/driver.ps1 down
```

| Comando | Efecto |
|---|---|
| `up [-SinCompilar] [-Puerto n]` | Levanta servicio y escritorio |
| `login` | Escribe la credencial de prueba y envía |
| `tree` | Tipo y nombre accesible de cada elemento visible |
| `text` | Solo los nombres y textos visibles |
| `click <nombre>` | Activa un botón, casilla o ítem del menú |
| `type <nombre> <valor>` | Escribe en un campo de texto |
| `ss [ruta.png]` | Captura la ventana; sin ruta queda en `%TEMP%\sicafin-run` |
| `down` | Detiene los procesos y elimina `%TEMP%\sicafin-run` |

Mirar siempre la captura: un comando sin error no prueba que la pantalla haya respondido.

## Datos de prueba

`preparar-datos.cs` crea en `%TEMP%\sicafin-run\datos` una CA y un certificado propios, una copia
cifrada de `database/sqlite/caja-inicial.db` y el usuario `demo.admin` con el rol
`ADMINISTRADOR_SISTEMA`. La contraseña es aleatoria en cada `up`; no imprimirla ni copiarla.

## Pruebas

```powershell
dotnet test --project tests/SICAFIN.Pruebas -- --filter-trait "Categoria=Arquitectura"
```

## Particularidades

- El menú lateral anuncia cada ítem con el nombre de la clase del ViewModel, no con su título.
  `click "<título visible>"` ya lo resuelve; es además un defecto de accesibilidad de la app.
- La vigencia del rol sembrado es `2026-01-01`. Con la fecha de hoy el ingreso funciona, pero el
  menú dice `No hay módulos disponibles para su sesión.`
- `demo.admin` no ve las pantallas que exigen otro rol (por ejemplo registro de personas,
  contabilidad o normativa). Para probarlas hay que sembrar un usuario con ese rol en
  `preparar-datos.cs`, respetando `aud_incompatibilidad_rol`.
- El servicio se lanza mediante `cmd.exe` sin heredar la salida del llamador. Con
  `Start-Process -Redirect*`, `driver.ps1 up | tail` quedaba colgado.
- `Datos:Proteccion=Ninguna` solo es válido en `Development`; el driver fija ese entorno.
- El preparador se compila en `%TEMP%` contra los binarios del servicio para no heredar
  `Directory.*.props` ni modificar `packages.lock.json`.
- La compilación usa los binarios `Debug` de este checkout: ejecutar `down` antes de recompilar.

## Problemas conocidos

| Síntoma | Solución |
|---|---|
| `Ya hay una sesión` | `driver.ps1 down` |
| `El puerto 5443 está ocupado` | Cerrar el otro servicio o usar `up -Puerto 5444` |
| `No se encontró el elemento` | `driver.ps1 tree` y usar el nombre exacto |
