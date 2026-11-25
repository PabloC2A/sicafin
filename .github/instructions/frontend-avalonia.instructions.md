---
applyTo: "src/SICAFIN.Escritorio/**"
---

# Estándares Frontend Avalonia / FluentAvalonia — SICAFIN

Estas reglas aplican a todos los archivos bajo `src/SICAFIN.Escritorio/`.

## 1. Desacoplamiento estricto y contratos (`DEC-78`)
- **Referencias permitidas:** `SICAFIN.Escritorio` solo referencia `SICAFIN.Contratos` y los paquetes aprobados (`Avalonia`, `Avalonia.Desktop`, `FluentAvaloniaUI`, `Grpc.Net.Client`).
- **Prohibiciones absolutas:** nunca referenciar ni importar tipos de `SICAFIN.Infraestructura.Reportes`, `SICAFIN.Infraestructura.Datos`, `SICAFIN.Dominio`, `SICAFIN.Aplicacion`, `Dapper` o `Microsoft.Data.Sqlite`.
- **Sin bloqueo por maquetas visuales (`DEC-78`):** implementar cada pantalla directamente a partir de los datos, reglas y flujos de su ficha de unidad en `07_especificaciones_ia/unidades/` usando el tema y controles estándar de `FluentAvaloniaUI`.

## 2. Arquitectura MVVM limpia y comunicación gRPC (`ADR-032`)
- **Separación Vista / ViewModel:**
  - Los archivos `.axaml` solo contienen enlaces declarativos (`Binding`) y comandos.
  - Los archivos `.axaml.cs` contienen únicamente `InitializeComponent()` y el enlace mínimo de vista; prohibido escribir lógica de negocio, validaciones contables o llamadas gRPC en code-behind.
  - Los ViewModels (`Pantalla<Modulo>ViewModel`) heredan de `ObservableObject` de `CommunityToolkit.Mvvm` (`ADR-037`), implementan `IPantalla` y no introducen otras librerías MVVM.
- **Canal único y sesión:** toda invocación remota pasa por `CanalServicio` sobre gRPC/TLS (puerto `5443`, pinning de certificado CA interna privada) adjuntando el token opaco en el encabezado `sicafin-sesion`. Ante `E-SEG-SESION` o `E-SEG-SESION-VENCIDA`, redirigir de inmediato a la vista de inicio de sesión.

## 3. Reportes y precisión monetaria en presentación
- **PDFs y Excel desde servidor:** `SICAFIN.Escritorio` nunca instancia `QuestPDF` ni `ClosedXML`; solicita el documento al servidor vía `SICAFIN.Contratos` y recibe los bytes generados para vista previa, guardado local o impresión.
- **Montos y fechas:** recibir y enviar montos en `long` centavos y tasas en `long` millonésimas a través del contrato `.proto`, formateando únicamente para visualización y sin realizar cálculos de redondeo en la UI ni usar `float`/`double`.
- **Filosofía `DEC-43`:** la interfaz presenta evidencia, validaciones y parámetros vigentes para que la persona confirme o decida explícitamente cada acción.
