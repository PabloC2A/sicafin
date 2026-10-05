# Fase 0 — Línea base e inventario de SICAFIN

04/10/2026. **Diagnóstico completado.** La aplicación no queda certificada funcionalmente: quedan los flujos de las fases 1–12, un defecto de navegación confirmado y diez fallos automatizados. Esta fase produce la línea base y los casos para revisarla de manera verificable.

## Entorno, versión y datos

- Proceso identificado: `SICAFIN.Desktop.exe` del `bin/Debug/net10.0` de este repositorio, PID 29936 durante esta inspección.
- Entorno efectivo: **Development**, indicado expresamente por CLI. Se inspeccionaron solo las opciones pertinentes del proceso y los JSON de salida para resolver la base; no se guardaron credenciales ni el bloque de entorno.
- Base efectiva: **`C:\Users\DENIS\AppData\Roaming\Sicafin\sicafin.db`**, también confirmada por `PRAGMA database_list` en una conexión independiente de lectura.
- SQLCipher **4.5.2 community**; 66 tablas y ocho migraciones aplicadas, que coinciden con las ocho locales. La última es `20261004025656_OrdenTransaccionesCredito`.
- SDK local: .NET **10.0.401**. El proceso abierto usa el ejecutable de la salida inspeccionada; su arranque ocurre después de la escritura de Desktop.dll. El build de esta fase no cambió esa DLL. No se cerró/reinició ni reemplazó el proceso durante las pruebas.
- Git HEAD de referencia: `e7e0045b76dd313bee7368a823994f4988cb796b`. Hay cambios locales visuales previos, preservados. `huellas-fuentes.json` identifica los archivos realmente inspeccionados, incluidos esos cambios; HEAD por sí solo no describe la versión local.
- Development/Production comparten el nombre predeterminado de archivo según el código; el entorno y ruta del proceso se verificaron expresamente antes de leer la base. En futuros arranques debe mantenerse esa comprobación.

La base tenía 14 socios, 8 créditos, 12 cuentas de ahorro, 3 de aportes, 4 turnos, 211 asientos y 931 comandos auditados. El registro completo está en [REGISTRO-DATOS.md](REGISTRO-DATOS.md).

**Cero diferencias entre snapshots** en conteos, distribuciones por estado, agregados registrados y migraciones tras el recorrido. No se crearon datos de prueba, no se enviaron operaciones financieras y no se vació la base. La lectura no usó el bootstrap de SICAFIN, de modo que tampoco ejecutó seeds o migraciones.

## Inventario y trazabilidad

| Elemento | Resultado |
|---|---:|
| Constantes de ruta / rutas registradas | 71 / 71 |
| Rutas sin registro / sin vista encontrada | 0 / 0 |
| Vistas en `Views` | 54 |
| Archivos XAML inventariados con controles y Shell | 88 |
| Declaraciones interactivas, entradas y controles compuestos | 805 |
| Métodos declarados con RelayCommand | 297 |
| Construcciones explícitas/dinámicas de RelayCommand | 43 |
| Casos de uso de Application inventariados | 168 |
| Casos de uso con handler identificado | 168 |
| Instanciaciones de casos de uso detectadas en VM/Shell/Navigation | 134 tipos |
| Sitios de envío de bus con `new` directo | 193 |
| Sitios de envío por variable/fábrica | 7, con su tipo/fábrica identificado |

Las 805 declaraciones incluyen campos de entrada, selección, acciones de componentes y declaraciones dentro de templates; **no son 805 botones**. Hay 318 declaraciones con propiedades de comando detectadas en el VM/base, 29 enlaces/eventos/propiedades que requieren revisar consumidor/code-behind y 458 entradas/selecciones/controles compuestos. Esas categorías clasifican fuentes, no aprobaciones funcionales.

Las rutas están clasificadas como operativas, portadas y aliases de compatibilidad, con su fábrica, VM, vista, permiso, fase y documentación. Se registran todas aunque compartan pantalla. Login/diálogos y controles tienen inventario independiente porque no necesitan una ruta del Shell.

Las pruebas listadas en CSV son **candidatas por referencias a tipos**, no una medida de cobertura ni demostración de que prueban el flujo. Los casos sin prueba específica aparente deben contrastarse con smoke/integración y pruebas indirectas al ejecutar su módulo.

Los 34 casos de uso sin instanciación detectada en VM no se consideran muertos ni ausentes automáticamente. La revisión inicial ya identificó `CalificarMoraDiaria` como un envío interno del cierre diario. Se revisarán los servicios/procesos y las capacidades prometidas por Docs para clasificar los demás.

## Comprobaciones nativas realizadas

| Caso | Pasos | Resultado y límite |
|---|---|---|
| N0-01 | Identificar ventana, activar SICAFIN y observar inicio | Tablero visible, sesión de administrador, 8 socios activos y turno abierto. Se inspeccionó el estado existente; no se probó login nuevo. |
| N0-02 | Topbar Socios → Lista de socios | Menú responde y el padrón carga con datos existentes. No certifica registro, edición, filtros ni transiciones. |
| N0-03 | Acceso frecuente Ventanilla | Pantalla «Turno de caja» carga y muestra turno abierto y fondo inicial. No se registraron movimientos ni se cerró el turno. |
| N0-04 | Topbar Ahorros y aportes → Retirar | **Falla:** abre Depositar con campos/acción de depósito, sin cuenta y sin precondiciones cargadas. Causa de navegación identificada; captura abajo. |
| N0-05 | Ir al inicio después del recorrido | Regresa al tablero y sigue mostrando turno abierto. Aplicación dejada en el inicio. |

La observación se hizo mediante la habilidad Computer Use y su API de Windows, con árbol accesible y captura nativa. Una captura inicial mostró una superficie ajena al destino; se descartó y se activó explícitamente SICAFIN antes de volver a observar. No se actuó sobre esa superficie ni se usaron sus coordenadas. No se probó escalado de Windows, tema oscuro o popups de todas las pantallas en esta fase.

![Entrada Retirar abre Depositar](C:/Users/DENIS/Desktop/sicafin/SICAFIN.Desktop/QA/fase0/retirar-abre-deposito.jpg)

La captura muestra el defecto de modo y el contexto vacío. No demuestra que un retiro desde una ficha correctamente seleccionada falle; ese acceso requiere su propio caso. Ver F0-001/F0-002 en [BACKLOG-INICIAL.md](BACKLOG-INICIAL.md).

## Compilación y pruebas

`dotnet build SICAFIN.sln --no-restore --verbosity minimal`: **correcto, código 0, cero errores y cero advertencias**.

Suite completa ejecutada de nuevo con la salida compilada y TRX:

```powershell
dotnet test SICAFIN.Tests/SICAFIN.Tests.csproj --no-build --no-restore --logger "trx;LogFileName=qa-fase0.trx" --results-directory TestResults/QA-UX-20261004 --verbosity quiet
```

Resultado: **1053 ejecutadas, 1043 superadas, 10 fallidas, 0 omitidas**; código 1, duración reportada 2 min 28 s. Reproduce los mismos grupos de fallos de la ejecución anterior. `validacion-linea-base.json` conserva nombres/mensajes iniciales; el TRX completo está en `TestResults/QA-UX-20261004/qa-fase0.trx`.

Resumen de fallos: cuatro de apariencia y tres de conversores/notificaciones por acceso al hilo Avalonia; uno de estados de crédito literales; uno de accesibilidad XAML; uno de tamaños de fuente literales. Son diez casos fallidos, no diez bugs financieros demostrados. El ojo de PasswordField sí asigna nombre accesible en código, por lo que al menos esa observación necesita distinguir requisito runtime y detector estático.

No se ejecutó Sonar ni se generó cobertura. La puerta de integración permanece roja por la suite; este diagnóstico no autoriza afirmar que el Quality Gate esté aprobado.

## Artefactos y uso

| Archivo | Propósito |
|---|---|
| [MATRIZ-REQUISITOS.md](MATRIZ-REQUISITOS.md) | Requisitos, escenarios, resultados exigidos y referencias normativas. |
| [MATRIZ-RUTAS-Y-PANTALLAS.md](MATRIZ-RUTAS-Y-PANTALLAS.md) | Índice legible de rutas y vistas/controles. |
| `rutas.csv` | Ruta, tipo, fábrica, VM, vista, permiso, fase, docs y candidatos de comandos/pruebas. |
| `acciones.csv` | Acción/entrada por archivo y línea, bindings, eventos, parámetros, clasificación, estado y evidencia. |
| `pantallas-controles.csv` / `consumidores-controles.csv` | Inventario de pantallas y dependencias de componentes compartidos. |
| `comandos-vm.csv` / `comandos-dinamicos.csv` | Comandos generados y explícitos/confirmaciones. |
| `casos-uso.csv` / `envios-bus.csv` / `envios-bus-indirectos.csv` | Contratos, permisos, handlers, pruebas candidatas y sitios de envío. |
| `casos-uso-sin-instancia-vm.csv` / `referencias-rutas.csv` | Candidatos para revisión de brechas y compatibilidad; no lista de eliminación. |
| [REGISTRO-DATOS.md](REGISTRO-DATOS.md) / snapshots JSON | Base inicial y registro de campaña para conservar los datos. |
| [BACKLOG-INICIAL.md](BACKLOG-INICIAL.md) | Prioridades, evidencia, causas conocidas y criterio de corrección. |
| `validacion-linea-base.json` / `huellas-fuentes.json` | Verificación de inventario/base/TRX y huellas de las fuentes locales. |
| `generar_inventario.py` / `inspeccionar_base.py` / `validar_linea_base.py` | Herramientas reproducibles de diagnóstico, sin conexión al flujo normal de SICAFIN. |

Los CSV contienen estados pendientes para el recorrido funcional. Al ejecutar un módulo, actualizar su estado/evidencia y los casos; conservar los snapshots iniciales. No regenerar encima de un registro de ejecución sin guardar antes sus resultados: los generadores reconstruyen el inventario estático de la fase 0.

## Cierre de fase y siguiente trabajo

- [x] Entorno y ruta efectiva de la base comprobados.
- [x] Línea base de datos registrada y comprobada sin diferencias tras la inspección.
- [x] Todas las rutas actuales clasificadas y con vista identificada.
- [x] Acciones/entradas, comandos explícitos, controles y envíos de bus inventariados.
- [x] Requisitos de Docs convertidos en escenarios por módulo.
- [x] Build y suite completa documentados, con fallos previos reproducibles.
- [x] Herramienta Windows comprobada mediante navegación real y defecto inicial documentado.
- [x] Cambios visuales anteriores preservados; sin cambios a lógica de producción ni a la base.

La **fase 0 queda cerrada como diagnóstico**. La fase 1 empieza por corregir navegación/contexto y logging, determinar los errores de hilo de la suite, y completar estados canónicos/accesibilidad/recursos visuales antes de aceptar controles compartidos. Después se ejecutan sus casos de sesión, teclado, diálogos, temas, búsqueda y avisos. La limpieza del frontend se hará con evidencia de uso; no se eliminó código en esta fase.
