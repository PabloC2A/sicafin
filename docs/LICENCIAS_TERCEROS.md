# SICAFIN · Inventario de Licencias de Terceros

Inventario oficial de dependencias directas, transitivas relevantes, fuentes tipográficas embebidas y herramientas de prueba del proyecto SICAFIN, conforme al criterio permanente de licencias aprobado por el Product Owner el **23/11/2026** (`DEC-88`, `ADR.md` (en `Planificacion/00_gobernanza/`) `ADR-031` y `ADR-033`).

**Regla permanente (`DEC-88`):**
- Solo se admiten dependencias con licencia permisiva u OSI sin condiciones (`MIT`, `Apache-2.0`, `BSD-3-Clause`, `OFL-1.1`, dominio público) o con una condición aceptada expresamente por escrito por el Product Owner en un ADR.
- Quedan prohibidos niveles de pago y licencias comerciales (herramientas o controles de pago de Avalonia Accelerate, SQLCipher comercial/empresarial, QuestPDF Professional/Enterprise o equivalentes).
- Quedan prohibidas las licencias `AGPL` y `GPL` en cualquier componente distribuido con el producto.
- Toda dependencia nueva exige registro previo en este inventario verificado contra su fuente primaria (NuGet o repositorio oficial).

---

## 1. Dependencias distribuidas con el producto (directas y transitivas relevantes)

Todas las entradas se verificaron directamente contra el catálogo oficial de NuGet (`api.nuget.org/v3`) y los repositorios primarios entre el **23/11/2026** y el **25/11/2026** (ver la columna de fecha de cada fila).

| Paquete | Versión fijada | Licencia (SPDX) | Condición | ¿Gratuita sin condición? | Enlace al texto de la licencia | Fecha de verificación | Proyecto de la solución |
|---|---|---|---|---|---|---|---|
| `Avalonia` | `12.2.0` (`>= 12.1.0`) | `MIT` | Conservar aviso de copyright y texto MIT en `AVISOS_TERCEROS.txt`. Solo se usa el marco gratuito; prohibidas herramientas de pago o comunitarias de Avalonia Accelerate. | Sí | https://licenses.nuget.org/MIT | `23/11/2026` | `SICAFIN.Escritorio` |
| `Avalonia.Desktop` | `12.2.0` (`>= 12.1.0`) | `MIT` | Conservar aviso de copyright y texto MIT en `AVISOS_TERCEROS.txt`. | Sí | https://licenses.nuget.org/MIT | `23/11/2026` | `SICAFIN.Escritorio` |
| `Avalonia.Fonts.Inter` | `12.2.0` | `MIT` | Conservar aviso de copyright y texto MIT en `AVISOS_TERCEROS.txt`. Empaqueta la fuente `Inter` (`OFL-1.1`, texto en el Anexo A). | Sí | https://licenses.nuget.org/MIT | `03/12/2026` | `SICAFIN.Escritorio` |
| `Avalonia.Controls.DataGrid` | `12.1.2` | `MIT` | Conservar aviso de copyright y texto MIT en `AVISOS_TERCEROS.txt`. | Sí | https://licenses.nuget.org/MIT | `03/12/2026` | `SICAFIN.Escritorio` |
| `Material.Icons.Avalonia` | `3.0.2` | `MIT` | Conservar aviso de copyright y texto MIT en `AVISOS_TERCEROS.txt`. | Sí | https://licenses.nuget.org/MIT | `03/12/2026` | `SICAFIN.Escritorio` |
| `Material.Icons` | `3.0.2` | `MIT` | Conservar aviso de copyright y texto MIT en `AVISOS_TERCEROS.txt`. Los trazos provienen de Material Design Icons (Pictogrammers, `Apache-2.0`). | Sí | https://licenses.nuget.org/MIT | `03/12/2026` | `SICAFIN.Escritorio` |
| `Avalonia.Themes.Fluent` | `12.2.0` (`>= 12.1.0`) | `MIT` | Conservar aviso de copyright y texto MIT en `AVISOS_TERCEROS.txt`. Se mantiene solo si `FluentAvaloniaUI 3.1.0` lo exige como dependencia; el escritorio usa un único tema (`ADR-037`, punto 5). | Sí | https://licenses.nuget.org/MIT | `23/11/2026` | `SICAFIN.Escritorio` |
| `FluentAvaloniaUI` | `3.1.0` | `MIT` | Conservar aviso de copyright y texto MIT en `AVISOS_TERCEROS.txt`. | Sí | https://licenses.nuget.org/MIT | `23/11/2026` | `SICAFIN.Escritorio` |
| `Microsoft.Data.Sqlite.Core` | `10.0.15` *(línea LTS .NET 10)* | `MIT` | Conservar aviso de copyright y texto MIT. Se referencia `.Core` (nunca `Microsoft.Data.Sqlite`) para evitar doble bundle nativo (`ADR-031`). | Sí | https://licenses.nuget.org/MIT | `23/11/2026` | `SICAFIN.Infraestructura.Datos` |
| `SQLite3MC.PCLRaw.bundle` *(y transitivos `SQLite3MC.PCLRaw.lib`, `SQLite3MC.PCLRaw.provider`)* | `2.7.1` (`>= 2.7.1`) | `MIT` *(y componentes criptográficos nativos en §4)* | Conservar aviso de copyright, texto MIT y avisos nativos en `AVISOS_TERCEROS.txt`. Piso obligatorio `>= 2.7.1` (2.7.0 corrigió `#280`, `#291`–`#294` y claves por URI; 2.7.1 corrigió `#309` en `rekey`). SHA-256 nupkg: `4D8B416A067AA0D16DB7C87EB16716F833454E14B090817AD2E999405C087306`. | Sí | https://licenses.nuget.org/MIT | `23/11/2026` | `SICAFIN.Infraestructura.Datos` |
| `SQLitePCLRaw.core` *(transitivo de `SQLite3MC.PCLRaw.provider`)* | `3.0.5` *(fijado transitivamente; sin fijación NuGet resuelve `3.0.2`)* | `Apache-2.0` | Conservar aviso de copyright, licencia Apache-2.0 y archivo `NOTICE` si aplica. Fijado mediante `<CentralPackageTransitivePinningEnabled>true</CentralPackageTransitivePinningEnabled>` en `Directory.Packages.props` (§1.1). | Sí | https://licenses.nuget.org/Apache-2.0 | `23/11/2026` | `SICAFIN.Infraestructura.Datos` *(transitivo fijado)* |
| `System.Security.Cryptography.ProtectedData` | `10.0.15` *(línea LTS .NET 10)* | `MIT` | Conservar aviso de copyright y texto MIT. | Sí | https://licenses.nuget.org/MIT | `23/11/2026` | `SICAFIN.Infraestructura.Datos`, `SICAFIN.Servicio` |
| `Konscious.Security.Cryptography.Argon2` *(y transitivo `Konscious.Security.Cryptography.Blake2`)* | `1.3.1` | `MIT` | Conservar aviso de copyright y texto MIT. **Riesgo de mantenimiento:** última publicación en NuGet el `19/06/2024`; encapsulado exclusivamente detrás de `IDerivadorClaves` en `SICAFIN.Infraestructura.Datos` para permitir reemplazo a bajo costo si queda desatendido. | Sí | https://licenses.nuget.org/MIT | `23/11/2026` | `SICAFIN.Infraestructura.Datos` |
| `Grpc.AspNetCore` | `2.85.0` | `Apache-2.0` | Conservar aviso de copyright y licencia Apache-2.0. | Sí | https://licenses.nuget.org/Apache-2.0 | `23/11/2026` | `SICAFIN.Servicio` |
| `Grpc.Net.Client` | `2.85.0` | `Apache-2.0` | Conservar aviso de copyright y licencia Apache-2.0. | Sí | https://licenses.nuget.org/Apache-2.0 | `23/11/2026` | `SICAFIN.Escritorio` |
| `Grpc.Core.Api` | `2.85.0` | `Apache-2.0` | Conservar aviso de copyright y licencia Apache-2.0. | Sí | https://licenses.nuget.org/Apache-2.0 | `23/11/2026` | `SICAFIN.Contratos` |
| `Grpc.Tools` *(solo compilación)* | `2.85.0` | `Apache-2.0` | Herramienta de compilación `.proto`; no se distribuye en tiempo de ejecución. | Sí | https://licenses.nuget.org/Apache-2.0 | `23/11/2026` | `SICAFIN.Contratos` *(build)* |
| `Google.Protobuf` | `3.36.2` | `BSD-3-Clause` | Conservar aviso de copyright y cláusula BSD-3-Clause en `AVISOS_TERCEROS.txt`. | Sí | https://licenses.nuget.org/BSD-3-Clause | `23/11/2026` | `SICAFIN.Contratos` |
| `QuestPDF` *(edición Community)* | `2026.9.2` | `LicenseRef-QuestPDF-Community-3.0` *(y librerías nativas en §4)* | **Condicional (aceptada por el Product Owner el 23/11/2026, `ADR-033`):** Licencia Community v3.0 (vigente desde 06/07/2026). Gratuita para personas naturales, proyectos de código abierto y organizaciones con ingresos anuales consolidados menores a `USD 1.000.000`; excluye sector público y empresas que cotizan en bolsa; plazo de subsanación de `90` días si se pierde elegibilidad. **Disparadores de revisión:** constituir una empresa, acercarse a `USD 1.000.000` de ingresos, cambio de control o fusión, o un cliente del sector público. Nota: la guía no aclara quién es el licenciatario al entregar software a terceros clientes; aislada en `SICAFIN.Infraestructura.Reportes` para sustitución económica. | **Condicional** | https://github.com/QuestPDF/QuestPDF/blob/main/LICENSE.md | `23/11/2026` | `SICAFIN.Infraestructura.Reportes` |
| `ClosedXML` *(y transitivos `ClosedXML.Parser`, `DocumentFormat.OpenXml`, `ExcelNumberFormat`, `RBush.Signed`)* | `0.105.1` | `MIT` | Conservar aviso de copyright y texto MIT. | Sí | https://licenses.nuget.org/MIT | `23/11/2026` | `SICAFIN.Infraestructura.Reportes` |
| `SixLabors.Fonts` *(transitivo obligatorio de `ClosedXML`)* | `2.1.3` *(fijado transitivamente; sin fijación NuGet resuelve `1.0.0` desde `ClosedXML`)* | `LicenseRef-SixLabors-Split-1.0` | **Condicional (`ADR-033`):** *Six Labors Split License v1.0* (junio 2022). Opera bajo `Apache-2.0` únicamente cuando se consume como **dependencia transitiva** (o en proyectos de código abierto o con ingresos anuales menores a `USD 1.000.000`); requiere licencia comercial en otros casos. **Convivencia con fijación transitiva (§1.1):** `Directory.Packages.props` fija `2.1.3` mediante `CentralPackageTransitivePinningEnabled=true` sin agregar `<PackageReference>` en ningún `.csproj` ni `using SixLabors.*;` en código (validado por prueba `Categoria=Arquitectura`). Revisar si se supera el umbral de ingresos o si `ClosedXML` cambia de motor de fuentes. | **Condicional** | https://github.com/SixLabors/Fonts/blob/main/LICENSE | `23/11/2026` | `SICAFIN.Infraestructura.Reportes` *(solo transitivo fijado)* |
| `Dapper` | `2.1.100` | `Apache-2.0` | Conservar aviso de copyright y licencia Apache-2.0. Acceso a datos con SQL directo sobre `Microsoft.Data.Sqlite.Core` (`ADR-035`). | Sí | https://licenses.nuget.org/Apache-2.0 | `24/11/2026` | `SICAFIN.Infraestructura.Datos` |
| `CommunityToolkit.Mvvm` | `8.4.2` | `MIT` | Conservar aviso de copyright y texto MIT. Generador de propiedades observables y comandos para los ViewModels (`ADR-037`). Mantenido por la .NET Foundation. | Sí | https://licenses.nuget.org/MIT | `24/11/2026` | `SICAFIN.Escritorio` |
| `Riok.Mapperly` | `4.3.1` | `Apache-2.0` | Conservar aviso de copyright y licencia Apache-2.0. Generador de código de mapeos entre `.proto`, DTO y dominio (`ADR-037`). | Sí | https://licenses.nuget.org/Apache-2.0 | `24/11/2026` | `SICAFIN.Servicio`, `SICAFIN.Aplicacion` |
| `Microsoft.Extensions.Hosting.WindowsServices` | `10.0.15` *(línea LTS .NET 10)* | `MIT` | Conservar aviso de copyright y texto MIT. Ejecuta `SICAFIN.Servicio` como servicio de Windows (`ADR-037`). | Sí | https://licenses.nuget.org/MIT | `24/11/2026` | `SICAFIN.Servicio` |

### 1.1 Mecanismo de fijación transitiva, grafo resuelto e instalador Windows

- **Fijación transitiva en `Directory.Packages.props`:** NuGet resuelve por defecto la versión mínima aplicable de una dependencia transitiva (`SixLabors.Fonts 1.0.0` desde `ClosedXML` y `SQLitePCLRaw.core 3.0.2` desde `SQLite3MC.PCLRaw.provider`). Para garantizar las versiones verificadas (`SixLabors.Fonts 2.1.3` y `SQLitePCLRaw.core 3.0.5`), `Directory.Packages.props` habilita `<CentralPackageTransitivePinningEnabled>true</CentralPackageTransitivePinningEnabled>` y declara `<PackageVersion Include="SixLabors.Fonts" Version="2.1.3" />` y `<PackageVersion Include="SQLitePCLRaw.core" Version="3.0.5" />`.
- **Convivencia con «sin referencia directa a `SixLabors.*`»:** declarar `<PackageVersion>` en `Directory.Packages.props` con `CentralPackageTransitivePinningEnabled=true` únicamente gobierna la versión de paquetes ya arrastrados transitivamente por `ClosedXML` y **no** convierte a `SixLabors.Fonts` en dependencia directa de ningún proyecto. Sigue estrictamente prohibido declarar `<PackageReference Include="SixLabors.*" />` en cualquier `.csproj` o escribir `using SixLabors.*;` en código fuente.
- **Generación y auditoría desde el grafo resuelto:** al crear la solución (`U-00`) y en cada cambio de paquetes, este inventario y la prueba de arquitectura `Categoria=Arquitectura` (`U-00` `CA-9`) se validan directamente contra el **grafo resuelto completo** (`dotnet list package --include-transitive --format json`, `packages.lock.json` o `obj/project.assets.json`), verificando que toda dependencia directa y transitiva resuelta conste aprobada aquí y carezca de licencias `AGPL`, `GPL` o comerciales.
- **Criterio al elegir instalador Windows (`PEN-68`):** al seleccionar la herramienta de empaquetado de instalación para Windows en despliegue, tener en cuenta que **WiX Toolset** distribuye su código fuente bajo `MS-RL`, pero sus binarios oficiales precompilados desde WiX v6+ quedan sujetos al *Open Source Maintenance Fee* (exigible a organizaciones con ingresos anuales superiores a `USD 10.000`). Evaluar esa condición frente a `DEC-88` o adoptar alternativas sin tarifa condicionada como **Inno Setup** (licencia permisiva tipo BSD modificada) o empaquetado estándar **MSIX**.

### 1.2 Transitivas resueltas al crear la solución (`U-00`)

Grafo resuelto de `packages.lock.json` al crear la solución (`U-00` `CA-9`); la licencia de cada paquete es la de su manifiesto `.nuspec` en NuGet (`Avalonia.Angle.Windows.Natives` la declara en el archivo `LICENSE` del paquete). La prueba `DependenciasPruebas` vuelve a leer esas licencias en cada compilación. Ninguna es `GPL`, `AGPL` ni comercial.

| Paquete | Versión resuelta | Licencia (SPDX) | Condición | ¿Gratuita sin condición? | Enlace al texto de la licencia | Fecha de verificación | Proyecto de la solución |
|---|---|---|---|---|---|---|---|
| `Avalonia.Angle.Windows.Natives` | `2.1.27548.20260419` | `BSD-3-Clause` | Licencia en el archivo `LICENSE` del paquete (ANGLE Project Authors, BSD-3-Clause). Conservar aviso de copyright y texto de la licencia en `AVISOS_TERCEROS.txt`. | Sí | https://licenses.nuget.org/BSD-3-Clause | `25/11/2026` | `SICAFIN.Escritorio` |
| `Avalonia.BuildServices` | `12.0.0` | `MIT` | Conservar aviso de copyright y texto de la licencia en `AVISOS_TERCEROS.txt`. | Sí | https://licenses.nuget.org/MIT | `25/11/2026` | `SICAFIN.Escritorio` |
| `Avalonia.Controls.ColorPicker` | `12.1.0` | `MIT` | Conservar aviso de copyright y texto de la licencia en `AVISOS_TERCEROS.txt`. | Sí | https://licenses.nuget.org/MIT | `25/11/2026` | `SICAFIN.Escritorio` |
| `Avalonia.FreeDesktop` | `12.2.0` | `MIT` | Conservar aviso de copyright y texto de la licencia en `AVISOS_TERCEROS.txt`. | Sí | https://licenses.nuget.org/MIT | `25/11/2026` | `SICAFIN.Escritorio` |
| `Avalonia.FreeDesktop.AtSpi` | `12.2.0` | `MIT` | Conservar aviso de copyright y texto de la licencia en `AVISOS_TERCEROS.txt`. | Sí | https://licenses.nuget.org/MIT | `25/11/2026` | `SICAFIN.Escritorio` |
| `Avalonia.HarfBuzz` | `12.2.0` | `MIT` | Conservar aviso de copyright y texto de la licencia en `AVISOS_TERCEROS.txt`. | Sí | https://licenses.nuget.org/MIT | `25/11/2026` | `SICAFIN.Escritorio` |
| `Avalonia.Native` | `12.2.0` | `MIT` | Conservar aviso de copyright y texto de la licencia en `AVISOS_TERCEROS.txt`. | Sí | https://licenses.nuget.org/MIT | `25/11/2026` | `SICAFIN.Escritorio` |
| `Avalonia.Remote.Protocol` | `12.2.0` | `MIT` | Conservar aviso de copyright y texto de la licencia en `AVISOS_TERCEROS.txt`. | Sí | https://licenses.nuget.org/MIT | `25/11/2026` | `SICAFIN.Escritorio` |
| `Avalonia.Skia` | `12.2.0` | `MIT` | Conservar aviso de copyright y texto de la licencia en `AVISOS_TERCEROS.txt`. | Sí | https://licenses.nuget.org/MIT | `25/11/2026` | `SICAFIN.Escritorio` |
| `Avalonia.Win32` | `12.2.0` | `MIT` | Conservar aviso de copyright y texto de la licencia en `AVISOS_TERCEROS.txt`. | Sí | https://licenses.nuget.org/MIT | `25/11/2026` | `SICAFIN.Escritorio` |
| `Avalonia.X11` | `12.2.0` | `MIT` | Conservar aviso de copyright y texto de la licencia en `AVISOS_TERCEROS.txt`. | Sí | https://licenses.nuget.org/MIT | `25/11/2026` | `SICAFIN.Escritorio` |
| `DocumentFormat.OpenXml.Framework` *(transitivo de `DocumentFormat.OpenXml`)* | `3.1.1` | `MIT` | Conservar aviso de copyright y texto de la licencia en `AVISOS_TERCEROS.txt`. | Sí | https://licenses.nuget.org/MIT | `04/12/2026` | `SICAFIN.Infraestructura.Reportes`, `SICAFIN.Servicio` |
| `Grpc.AspNetCore.Server` | `2.85.0` | `Apache-2.0` | Conservar aviso de copyright y texto de la licencia en `AVISOS_TERCEROS.txt`. | Sí | https://licenses.nuget.org/Apache-2.0 | `25/11/2026` | `SICAFIN.Servicio` |
| `Grpc.AspNetCore.Server.ClientFactory` | `2.85.0` | `Apache-2.0` | Conservar aviso de copyright y texto de la licencia en `AVISOS_TERCEROS.txt`. | Sí | https://licenses.nuget.org/Apache-2.0 | `25/11/2026` | `SICAFIN.Servicio` |
| `Grpc.Net.ClientFactory` | `2.85.0` | `Apache-2.0` | Conservar aviso de copyright y texto de la licencia en `AVISOS_TERCEROS.txt`. | Sí | https://licenses.nuget.org/Apache-2.0 | `25/11/2026` | `SICAFIN.Servicio` |
| `Grpc.Net.Common` | `2.85.0` | `Apache-2.0` | Conservar aviso de copyright y texto de la licencia en `AVISOS_TERCEROS.txt`. | Sí | https://licenses.nuget.org/Apache-2.0 | `25/11/2026` | `SICAFIN.Escritorio`, `SICAFIN.Servicio` |
| `HarfBuzzSharp` | `8.3.1.3` | `MIT` | Conservar aviso de copyright y texto de la licencia en `AVISOS_TERCEROS.txt`. | Sí | https://licenses.nuget.org/MIT | `25/11/2026` | `SICAFIN.Escritorio` |
| `HarfBuzzSharp.NativeAssets.Linux` | `8.3.1.3` | `MIT` | Conservar aviso de copyright y texto de la licencia en `AVISOS_TERCEROS.txt`. | Sí | https://licenses.nuget.org/MIT | `25/11/2026` | `SICAFIN.Escritorio` |
| `HarfBuzzSharp.NativeAssets.macOS` | `8.3.1.3` | `MIT` | Conservar aviso de copyright y texto de la licencia en `AVISOS_TERCEROS.txt`. | Sí | https://licenses.nuget.org/MIT | `25/11/2026` | `SICAFIN.Escritorio` |
| `HarfBuzzSharp.NativeAssets.WebAssembly` | `8.3.1.3` | `MIT` | Conservar aviso de copyright y texto de la licencia en `AVISOS_TERCEROS.txt`. | Sí | https://licenses.nuget.org/MIT | `25/11/2026` | `SICAFIN.Escritorio` |
| `HarfBuzzSharp.NativeAssets.Win32` | `8.3.1.3` | `MIT` | Conservar aviso de copyright y texto de la licencia en `AVISOS_TERCEROS.txt`. | Sí | https://licenses.nuget.org/MIT | `25/11/2026` | `SICAFIN.Escritorio` |
| `MicroCom.Runtime` | `0.11.7` | `MIT` | Conservar aviso de copyright y texto de la licencia en `AVISOS_TERCEROS.txt`. | Sí | https://licenses.nuget.org/MIT | `25/11/2026` | `SICAFIN.Escritorio` |
| `Microsoft.Extensions.DependencyInjection.Abstractions` | `8.0.1` | `MIT` | Conservar aviso de copyright y texto de la licencia en `AVISOS_TERCEROS.txt`. | Sí | https://licenses.nuget.org/MIT | `25/11/2026` | `SICAFIN.Escritorio` |
| `Microsoft.Extensions.Logging.Abstractions` | `8.0.1` | `MIT` | Conservar aviso de copyright y texto de la licencia en `AVISOS_TERCEROS.txt`. | Sí | https://licenses.nuget.org/MIT | `25/11/2026` | `SICAFIN.Escritorio` |
| `SkiaSharp` | `3.119.4` | `MIT` | Conservar aviso de copyright y texto de la licencia en `AVISOS_TERCEROS.txt`. | Sí | https://licenses.nuget.org/MIT | `25/11/2026` | `SICAFIN.Escritorio` |
| `SkiaSharp.NativeAssets.Linux` | `3.119.4` | `MIT` | Conservar aviso de copyright y texto de la licencia en `AVISOS_TERCEROS.txt`. | Sí | https://licenses.nuget.org/MIT | `25/11/2026` | `SICAFIN.Escritorio` |
| `SkiaSharp.NativeAssets.macOS` | `3.119.4` | `MIT` | Conservar aviso de copyright y texto de la licencia en `AVISOS_TERCEROS.txt`. | Sí | https://licenses.nuget.org/MIT | `25/11/2026` | `SICAFIN.Escritorio` |
| `SkiaSharp.NativeAssets.WebAssembly` | `3.119.4` | `MIT` | Conservar aviso de copyright y texto de la licencia en `AVISOS_TERCEROS.txt`. | Sí | https://licenses.nuget.org/MIT | `25/11/2026` | `SICAFIN.Escritorio` |
| `SkiaSharp.NativeAssets.Win32` | `3.119.4` | `MIT` | Conservar aviso de copyright y texto de la licencia en `AVISOS_TERCEROS.txt`. | Sí | https://licenses.nuget.org/MIT | `25/11/2026` | `SICAFIN.Escritorio` |
| `System.IO.Packaging` *(transitivo de `DocumentFormat.OpenXml.Framework`)* | `8.0.1` | `MIT` | Conservar aviso de copyright y texto de la licencia en `AVISOS_TERCEROS.txt`. | Sí | https://licenses.nuget.org/MIT | `04/12/2026` | `SICAFIN.Infraestructura.Reportes`, `SICAFIN.Servicio` |
| `System.ServiceProcess.ServiceController` | `10.0.15` | `MIT` | Conservar aviso de copyright y texto de la licencia en `AVISOS_TERCEROS.txt`. | Sí | https://licenses.nuget.org/MIT | `25/11/2026` | `SICAFIN.Servicio` |
| `Tmds.DBus.Protocol` | `0.94.1` | `MIT` | Conservar aviso de copyright y texto de la licencia en `AVISOS_TERCEROS.txt`. | Sí | https://licenses.nuget.org/MIT | `25/11/2026` | `SICAFIN.Escritorio` |

---

## 2. Fuentes tipográficas embebidas (`fonts/`)

Las fuentes propietarias de Windows u Office (`Arial`, `Calibri`, `Times New Roman`, `Segoe UI`) **no son redistribuibles** y quedan prohibidas en la carpeta `fonts/` de `SICAFIN.Infraestructura.Reportes` (`QuestPDF` con `UseSystemFonts = false` y `ClosedXML` con `DefaultGraphicEngine.CreateOnlyWithFonts(...)`).

| Fuente embebida | Versión fijada | Licencia (SPDX) | Condición | ¿Gratuita sin condición? | Enlace al texto de la licencia | Fecha de verificación | Proyecto de la solución |
|---|---|---|---|---|---|---|---|
| `Inter` (`Inter-Thin.ttf`, `Inter-Light.ttf`, `Inter-Regular.ttf`, `Inter-Medium.ttf`, `Inter-SemiBold.ttf`, `Inter-Bold.ttf`) | `4.1` | `OFL-1.1` | No vender la fuente por sí sola; conservar aviso de copyright y texto `OFL-1.1` en `AVISOS_TERCEROS.txt`; no reutilizar el nombre reservado si se modifica. El texto completo consta en el Anexo A de este documento. | Sí | https://github.com/rsms/inter/blob/master/LICENSE.txt | `04/12/2026` | `SICAFIN.Infraestructura.Reportes` |
| `Noto Sans` (`NotoSans-Regular.ttf`, `NotoSans-Bold.ttf`) *(respaldo futuro de glifos extendidos, aún no embebido en `fonts/`)* | `2.015` | `OFL-1.1` | Mismas condiciones `SIL Open Font License 1.1` (Anexo A). | Sí | https://github.com/notofonts/latin-greek-cyrillic/blob/main/LICENSE | `04/12/2026` | `SICAFIN.Infraestructura.Reportes` |

---

## 3. Herramientas exclusivas de desarrollo y prueba (no se distribuyen con el producto)

| Paquete / Herramienta | Versión fijada | Licencia (SPDX) | Condición | ¿Gratuita sin condición? | Enlace al texto de la licencia | Fecha de verificación | Uso |
|---|---|---|---|---|---|---|---|
| `xunit` / `xunit.v3` | `2.9.3` (o `xunit.v3` estable al inicializar `U-00`) | `Apache-2.0` | Solo pruebas automatizadas; no se distribuye. | Sí | https://licenses.nuget.org/Apache-2.0 | `23/11/2026` | `tests/SICAFIN.Pruebas` |
| `NetArchTest.Rules` *(opcional si no se usa reflexión pura en pruebas de arquitectura)* | `1.3.2` | `MIT` *(verificada en `LICENSE` del repositorio; el `.nuspec` de 2021 no incluía metadato SPDX)* | Solo pruebas de arquitectura; no se distribuye. | Sí | https://github.com/BenMorris/NetArchTest/blob/master/LICENSE | `23/11/2026` | `tests/SICAFIN.Pruebas` |
| `FsCheck` y `FsCheck.Xunit.v3` | `3.6.0` | `BSD-3-Clause` | Solo pruebas de propiedades de las invariantes de dinero (`ADR-037`); no se distribuye. | Sí | https://licenses.nuget.org/BSD-3-Clause | `24/11/2026` | `tests/SICAFIN.Pruebas` |
| `Microsoft.Extensions.TimeProvider.Testing` | `10.11.1` | `MIT` | Solo pruebas: `FakeTimeProvider` para la fecha operativa (`ADR-036`); no se distribuye. | Sí | https://licenses.nuget.org/MIT | `24/11/2026` | `tests/SICAFIN.Pruebas` |
| `dotnet-stryker` (Stryker.NET) | `5.1.0` | `Apache-2.0` | Herramienta local de pruebas de mutación nocturnas sobre los módulos de dinero del dominio (`ADR-037`); no se distribuye. | Sí | https://github.com/stryker-mutator/stryker-net/blob/master/LICENSE | `24/11/2026` | `.config/dotnet-tools.json` |
| `Python` | `3.11+` (`3.13.17` en las verificaciones) | `PSF-2.0` | Solo pruebas del esquema de base de datos (`SCRUM-82`); no se distribuye. | Sí | https://docs.python.org/3/license.html | `23/11/2026` | Repositorio de código (`SCRUM-82`) |
| `openpyxl` | `3.1.x` | `MIT` | Solo pruebas de paridad del diccionario y libros Excel (`SCRUM-82`); no se distribuye. | Sí | https://foss.heptapod.net/openpyxl/openpyxl/-/blob/branch/3.1/LICENCE.rst | `23/11/2026` | Repositorio de código (`SCRUM-82`) |

### 3.1 Paquetes de las pruebas resueltos al crear la solución (`U-00`)

No se distribuyen con el producto. `Microsoft.Testing.Extensions.Telemetry` y `Microsoft.ApplicationInsights` envían telemetría de la plataforma de pruebas: CI y los equipos de desarrollo la desactivan con `TESTINGPLATFORM_TELEMETRY_OPTOUT=1` y `DOTNET_CLI_TELEMETRY_OPTOUT=1`; la de `Avalonia.BuildServices`, con `AVALONIA_TELEMETRY_OPTOUT=1`.

| Paquete | Versión resuelta | Licencia (SPDX) | Condición | ¿Gratuita sin condición? | Enlace al texto de la licencia | Fecha de verificación | Proyecto de la solución |
|---|---|---|---|---|---|---|---|
| `Avalonia.Headless` | `12.2.0` | `MIT` | Directa de las pruebas: vistas del escritorio sin pantalla (aprobada por el Product Owner el 25/11/2026). No se distribuye. | Sí | https://licenses.nuget.org/MIT | `25/11/2026` | `SICAFIN.Pruebas` |
| `FSharp.Core` | `5.0.2` | `MIT` | Solo pruebas; no se distribuye. | Sí | https://licenses.nuget.org/MIT | `25/11/2026` | `SICAFIN.Pruebas` |
| `Microsoft.ApplicationInsights` | `2.23.0` | `MIT` | Solo pruebas; no se distribuye. | Sí | https://licenses.nuget.org/MIT | `25/11/2026` | `SICAFIN.Pruebas` |
| `Microsoft.Bcl.AsyncInterfaces` | `6.0.0` | `MIT` | Solo pruebas; no se distribuye. | Sí | https://licenses.nuget.org/MIT | `25/11/2026` | `SICAFIN.Pruebas` |
| `Microsoft.CodeCoverage` | `18.12.0` | `MIT` | Solo pruebas; no se distribuye. | Sí | https://licenses.nuget.org/MIT | `25/11/2026` | `SICAFIN.Pruebas` |
| `Microsoft.NET.Test.Sdk` | `18.12.0` | `MIT` | Solo pruebas; no se distribuye. | Sí | https://licenses.nuget.org/MIT | `25/11/2026` | `SICAFIN.Pruebas` |
| `Microsoft.Testing.Extensions.Telemetry` | `2.5.3` | `MIT` | Solo pruebas; no se distribuye. | Sí | https://licenses.nuget.org/MIT | `09/12/2026` | `SICAFIN.Pruebas` |
| `Microsoft.Testing.Extensions.TrxReport.Abstractions` | `2.5.3` | `MIT` | Solo pruebas; no se distribuye. | Sí | https://licenses.nuget.org/MIT | `09/12/2026` | `SICAFIN.Pruebas` |
| `Microsoft.Testing.Platform` | `2.5.3` | `MIT` | Solo pruebas; no se distribuye. | Sí | https://licenses.nuget.org/MIT | `09/12/2026` | `SICAFIN.Pruebas` |
| `Microsoft.Testing.Platform.MSBuild` | `2.5.3` | `MIT` | Solo pruebas; no se distribuye. | Sí | https://licenses.nuget.org/MIT | `09/12/2026` | `SICAFIN.Pruebas` |
| `Microsoft.TestPlatform.ObjectModel` | `18.12.0` | `MIT` | Solo pruebas; no se distribuye. | Sí | https://licenses.nuget.org/MIT | `25/11/2026` | `SICAFIN.Pruebas` |
| `Microsoft.TestPlatform.TestHost` | `18.12.0` | `MIT` | Solo pruebas; no se distribuye. | Sí | https://licenses.nuget.org/MIT | `25/11/2026` | `SICAFIN.Pruebas` |
| `Microsoft.Win32.Registry` | `5.0.0` | `MIT` | Solo pruebas; no se distribuye. | Sí | https://licenses.nuget.org/MIT | `25/11/2026` | `SICAFIN.Pruebas` |
| `System.Security.AccessControl` | `6.0.1` | `MIT` | Solo pruebas; no se distribuye. | Sí | https://licenses.nuget.org/MIT | `25/11/2026` | `SICAFIN.Pruebas` |
| `xunit.analyzers` | `2.4.0` | `Apache-2.0` | Solo pruebas; no se distribuye. | Sí | https://licenses.nuget.org/Apache-2.0 | `09/12/2026` | `SICAFIN.Pruebas` |
| `xunit.runner.visualstudio` | `4.0.2` | `Apache-2.0` | Solo pruebas; no se distribuye. | Sí | https://licenses.nuget.org/Apache-2.0 | `09/12/2026` | `SICAFIN.Pruebas` |
| `xunit.v3.assert` | `4.0.4` | `Apache-2.0` | Solo pruebas; no se distribuye. | Sí | https://licenses.nuget.org/Apache-2.0 | `09/12/2026` | `SICAFIN.Pruebas` |
| `xunit.v3.common` | `4.0.4` | `Apache-2.0` | Solo pruebas; no se distribuye. | Sí | https://licenses.nuget.org/Apache-2.0 | `09/12/2026` | `SICAFIN.Pruebas` |
| `xunit.v3.core.mtp-v2` | `4.0.4` | `Apache-2.0` | Solo pruebas; no se distribuye. | Sí | https://licenses.nuget.org/Apache-2.0 | `09/12/2026` | `SICAFIN.Pruebas` |
| `xunit.v3.extensibility.core` | `4.0.4` | `Apache-2.0` | Solo pruebas; no se distribuye. | Sí | https://licenses.nuget.org/Apache-2.0 | `09/12/2026` | `SICAFIN.Pruebas` |
| `xunit.v3.mtp-v2` | `4.0.4` | `Apache-2.0` | Solo pruebas; no se distribuye. | Sí | https://licenses.nuget.org/Apache-2.0 | `09/12/2026` | `SICAFIN.Pruebas` |
| `xunit.v3.runner.common` | `4.0.4` | `Apache-2.0` | Solo pruebas; no se distribuye. | Sí | https://licenses.nuget.org/Apache-2.0 | `09/12/2026` | `SICAFIN.Pruebas` |
| `xunit.v3.runner.inproc.console` | `4.0.4` | `Apache-2.0` | Solo pruebas; no se distribuye. | Sí | https://licenses.nuget.org/Apache-2.0 | `09/12/2026` | `SICAFIN.Pruebas` |

---

## 4. Archivo de avisos de terceros entregado con el producto (`AVISOS_TERCEROS.txt`)

Para cumplir con las obligaciones de atribución de `MIT`, `BSD-3-Clause`, `Apache-2.0`, `Zlib`, `IJG`, `ISC`, `CC0-1.0`, `Unicode-3.0` y `OFL-1.1`, la compilación de publicación genera e incluye el archivo **`AVISOS_TERCEROS.txt`** a partir de este inventario y de los avisos nativos verificados en la raíz de instalación de `SICAFIN.Escritorio` y `SICAFIN.Servicio`. Además:
- `SICAFIN.Escritorio` expone el contenido de `AVISOS_TERCEROS.txt` en el diálogo **«Acerca de SICAFIN»** (sección «Licencias de terceros»).
- El instalador y la documentación de instalación adjuntan una copia legible de `AVISOS_TERCEROS.txt`.

### 4.1 Avisos nativos verificados de `QuestPDF` y `SQLite3 Multiple Ciphers` (obligatorios en `AVISOS_TERCEROS.txt`)

| Paquete padre | Componente nativo empaquetado | Licencia verificada en fuente primaria | Fuente verificada (`23/11/2026`) |
|---|---|---|---|
| `QuestPDF` | `Skia` | `BSD-3-Clause` | `ExternalDependencyLicenses/skia.txt` (paquete `QuestPDF`) |
| `QuestPDF` | `HarfBuzz` | `MIT` (Old MIT) | `ExternalDependencyLicenses/harfbuzz.txt` |
| `QuestPDF` | `QPDF` | `Apache-2.0` | `ExternalDependencyLicenses/qpdf.txt` |
| `QuestPDF` | `libjpeg-turbo` | `IJG` / `BSD-3-Clause` / `Zlib` | `ExternalDependencyLicenses/libjpeg-turbo.txt` |
| `QuestPDF` | `libpng` | `libpng-2.0` | `ExternalDependencyLicenses/libpng.txt` |
| `QuestPDF` | `libwebp` | `BSD-3-Clause` | `ExternalDependencyLicenses/libwebp.txt` |
| `QuestPDF` | `zlib` | `Zlib` | `ExternalDependencyLicenses/zlib.txt` |
| `QuestPDF` | `Expat` | `MIT` | `ExternalDependencyLicenses/expat.txt` |
| `QuestPDF` | `libgrapheme` | `ISC` | `ExternalDependencyLicenses/libgrapheme.txt` |
| `QuestPDF` | `Wuffs` | `Apache-2.0` / `MIT` | `ExternalDependencyLicenses/wuffs.txt` |
| `QuestPDF` | `ICU` *(referenciado en `LICENSE.md` de QuestPDF)* | `Unicode-3.0` | https://github.com/QuestPDF/QuestPDF/blob/main/LICENSE.md |
| `SQLite3MC` (`2.7.1`) | `SQLite` | Dominio público | https://github.com/utelle/SQLite3MultipleCiphers/blob/main/LICENSE |
| `SQLite3MC` (`2.7.1`) | `SQLite3 Multiple Ciphers` | `MIT` | https://github.com/utelle/SQLite3MultipleCiphers/blob/main/LICENSE |
| `SQLite3MC` (`2.7.1`) | `aes_core` / `BearSSL` | `MIT` | https://github.com/utelle/SQLite3MultipleCiphers/blob/main/readme.md |
| `SQLite3MC` (`2.7.1`) | `fastpbkdf2` | `CC0-1.0` | https://github.com/utelle/SQLite3MultipleCiphers/blob/main/readme.md |
| `SQLite3MC` (`2.7.1`) | `Argon2` | `CC0-1.0` / `Apache-2.0` | https://github.com/utelle/SQLite3MultipleCiphers/blob/main/readme.md |
| `SQLite3MC` (`2.7.1`) | `ChaCha20-Poly1305` | `MIT` / `CC0-1.0` | https://github.com/utelle/SQLite3MultipleCiphers/blob/main/readme.md |
| `SQLite3MC` (`2.7.1`) | `Ascon` | `CC0-1.0` | https://github.com/utelle/SQLite3MultipleCiphers/blob/main/readme.md |
| `SQLite3MC` (`2.7.1`) | `libaegis` | `MIT` | https://github.com/utelle/SQLite3MultipleCiphers/blob/main/readme.md |

*(Nota: la carpeta `ExternalDependencyLicenses/` de `QuestPDF` lista además las herramientas de compilación `emsdk` y `ninja-build`, que no se distribuyen en tiempo de ejecución en Windows x64; al actualizar la versión exacta de `QuestPDF` en `U-00`/`SCRUM-147`, copiar íntegra su carpeta `ExternalDependencyLicenses/` dentro de `AVISOS_TERCEROS.txt`.)*

---

## Anexo A · Texto oficial de licencia SIL Open Font License 1.1 (fuentes embebidas `Inter` y `Noto Sans`)

```text
Copyright (c) 2016 The Inter Project Authors (https://github.com/rsms/inter)
Copyright (c) Google LLC (Noto Fonts, https://github.com/notofonts)

This Font Software is licensed under the SIL Open Font License, Version 1.1.
This license is copied below, and is also available with a FAQ at:
http://scripts.sil.org/OFL

-----------------------------------------------------------
SIL OPEN FONT LICENSE Version 1.1 - 26 February 2007
-----------------------------------------------------------

PREAMBLE
The goals of the Open Font License (OFL) are to stimulate worldwide
development of collaborative font projects, to support the font creation
efforts of academic and linguistic communities, and to provide a free and
open framework in which fonts may be shared and improved in partnership
with others.

The OFL allows the licensed fonts to be used, studied, modified and
redistributed freely as long as they are not sold by themselves. The
fonts, including any derivative works, can be bundled, embedded,
redistributed and/or sold with any software provided that any reserved
names are not used by derivative works. The fonts and derivatives,
however, cannot be released under any other type of license. The
requirement for fonts to remain under this license does not apply
to any document created using the fonts or their derivatives.

DEFINITIONS
"Font Software" refers to the set of files released by the Copyright
Holder(s) under this license and clearly marked as such. This may
include source files, build scripts and documentation.

"Reserved Font Name" refers to any names specified as such after the
copyright statement(s).

"Original Version" refers to the collection of Font Software components as
distributed by the Copyright Holder(s).

"Modified Version" refers to any derivative made by adding to, deleting,
or substituting -- in part or in whole -- any of the components of the
Original Version, by changing formats or by porting the Font Software to a
new environment.

"Author" refers to any designer, engineer, programmer, technical
writer or other person who contributed to the Font Software.

PERMISSION AND CONDITIONS
Permission is hereby granted, free of charge, to any person obtaining
a copy of the Font Software, to use, study, copy, merge, embed, modify,
redistribute, and sell modified and unmodified copies of the Font
Software, subject to the following conditions:

1) Neither the Font Software nor any of its individual components,
in Original or Modified Versions, may be sold by itself.

2) Original or Modified Versions of the Font Software may be bundled,
redistributed and/or sold with any software, provided that each copy
contains the above copyright notice and this license. These can be
included either as stand-alone text files, human-readable headers or
in the appropriate machine-readable metadata fields within text or
binary files as long as those fields can be easily viewed by the user.

3) No Modified Version of the Font Software may use the Reserved Font
Name(s) unless explicit written permission is granted by the corresponding
Copyright Holder. This restriction only applies to the primary font name as
presented to the users.

4) The name(s) of the Copyright Holder(s) or the Author(s) of the Font
Software shall not be used to promote, endorse or advertise any
Modified Version, except to acknowledge the contribution(s) of the
Copyright Holder(s) and the Author(s) or with their explicit written
permission.

5) The Font Software, modified or unmodified, in part or in whole,
must be distributed entirely under this license, and must not be
distributed under any other license. The requirement for fonts to
remain under this license does not apply to any document created
using the Font Software.

TERMINATION
This license becomes null and void if any of the above conditions are
not met.

DISCLAIMER
THE FONT SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND,
EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO ANY WARRANTIES OF
MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT
OF COPYRIGHT, PATENT, TRADEMARK, OR OTHER RIGHT. IN NO EVENT SHALL THE
COPYRIGHT HOLDER BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY,
INCLUDING ANY GENERAL, SPECIAL, INDIRECT, INCIDENTAL, OR CONSEQUENTIAL
DAMAGES, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING
FROM, OUT OF THE USE OR INABILITY TO USE THE FONT SOFTWARE OR FROM
OTHER DEALINGS IN THE FONT SOFTWARE.
```
