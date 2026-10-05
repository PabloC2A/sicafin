# Fase 1 — Acceso, sesión, navegación y controles compartidos

Fecha: 04/10/2026. Revisión transversal ejecutada en SICAFIN.Desktop y SICAFIN.Tests. Las capas Domain, Application e Infrastructure no fueron modificadas. Las fases 2–12 mantienen la validación exhaustiva de cada consumidor, perfil y operación financiera.

## Cambios implementados

- Depósitos/retiros siempre inicializan el modo de la ruta, incluso sin parámetro. La pantalla permite consultar la libreta por número/Enter; al resolverla carga cuenta, catálogo de medios y turno a través de MediatR. La ficha y el formulario aparecen solamente después de cargar la cuenta. Revisar no queda habilitado sin cuenta. El modo de la ruta prevalece sobre parámetros contradictorios.
- Las consultas iniciadas desde el buscador de la operación se ligan al ciclo de vida de la pantalla y comprueban cancelación antes de publicar una respuesta tardía. Se conservan los manejadores de errores y la validación de ventanilla existentes.
- Las rutas inexistentes muestran un aviso y conservan la pantalla actual. Se retiraron SimpleModuleDashboardViewModel, SimpleModuleDashboardView.axaml y su code-behind tras comprobar que no quedaban consumidores de producción; la prueba que necesitaba una pantalla ficticia usa ahora un stub en Tests.
- El log conserva la rotación diaria y retención de 30 archivos y añade rotación por tamaño. Se comprobó en el directorio real que, después del archivo de 10 MB, sicafin-20261004_001.log recibió los eventos nuevos. La prueba reproduce un archivo saturado en una carpeta temporal.
- Estados de créditos vinculados usan nameof(EstadoCredito) en lugar de literales. Nombres accesibles añadidos al ojo de contraseña, acción de notificación, cobranza, atajos y opciones de apariencia. Los tamaños literales pendientes pasan a recursos, preservando sus valores y el diseño previo.
- AppearanceTests y los converters de NotificacionesTests ejecutan el trabajo con objetos Avalonia en HeadlessAvalonia. La causa era acceso desde el hilo de xUnit, no un fallo demostrado del servicio al usarlo en la UI real. Se conservan pruebas de persistencia y fallo de escritura; las instancias que aplican tema se disponen y los converters restauran el tema de la prueba.

## Verificación real de Windows

La matriz MATRIZ-FASE-1.csv distingue comprobaciones reales, automatizadas y regresiones pendientes por módulo. Se usó la habilidad computer-use con la ventana nativa de SICAFIN, no un preview ni datos simulados de renderizado.

Se comprobó acceso vacío, usuario inexistente, acceso válido de Development, reinicios sin sesión persistida y logout con campos vacíos. Tab avanza del usuario a contraseña. El campo de contraseña bloquea portapapeles por diseño; la automatización completó el campo accesible, sin cambiar esa protección.

Retirar desde el menú inicia como retiro; desde la búsqueda global, escribir Retirar y Enter abre la misma operación. Consultar AHO-01-000001 devuelve saldo 300,00, medio Efectivo y turno abierto. El atajo de importe 20 muestra saldo previsto 280,00. El resumen de confirmación contiene cuenta, importe, medio y turno; Escape lo cierra y el saldo sigue en 300,00. No se confirmó movimiento financiero.

El selector de socios pagina, filtra PRUEBA Juan y selecciona con Enter. El socio seleccionado sin libretas produce un aviso específico. El wizard bloquea Siguiente con documento/nombres/apellidos vacíos y muestra errores inline; Cancelar vuelve al listado. El calendario abre octubre de 2026, retrocede a septiembre y Escape lo cierra sin elegir fecha. El listado pagina de 1–8 a 9–14 de 14 socios.

La bandeja abrió la referencia CRE-01-000004 y la marcó como leída después de resolver/cargar su destino. Ese cambio queda en la base de desarrollo. El tema oscuro se aplicó con el diálogo abierto, se guardó como Dark y se conservó tras reiniciar el proceso, con un login vacío.

## Datos y trazabilidad

Base confirmada por CLI/entorno efectivo del proceso: Development, C:/Users/DENIS/AppData/Roaming/Sicafin/sicafin.db; SQLCipher, conexión de diagnóstico READONLY/query_only, 66 tablas y 8 migraciones. El snapshot inicial de esta fase se tomó después de los primeros dos intentos de acceso; la referencia anterior al trabajo es fase0/base-inicial.json. Se conservan snapshots, comparación de conteos/estados/totales y capturas sin claves.

Los conteos de socios, cuentas, turnos, movimientos y asientos, estados y saldo agregado permanecen iguales a fase 0. Los accesos y lectura de aviso añaden auditoría. El snapshot agregado no mide el booleano Leida de notificaciones: la lectura del aviso se registra explícitamente aquí para no confundir conteos iguales con ausencia de cambios.

## Límites y continuación

Esta fase valida la base transversal. No equivale a aprobar todos los módulos ni sus 805 declaraciones interactivas. Bloqueo/roles/permisos tienen pruebas automatizadas; su recorrido persistente con usuarios exclusivos de QA y cambio de contraseña se completa en fase 2. La selección con doble clic y los registros completos se regresionan en fase 3. Los comandos financieros, doble envío persistente, conciliación de caja/asientos y medios no efectivos se validan en fases 4–9. Alias DPF/aportes/cartera permanecen en el backlog correspondiente.

Los diez fallos iniciales quedaron resueltos. El build y la suite definitivos se registran en validacion-automatizada.json. Un intento de build durante una suite sufrió bloqueo de DLL; se repitió en orden antes de la ejecución definitiva.

## Resultado de cierre

Compilación serial final de SICAFIN.sln: 0 advertencias, 0 errores. Suite final con --no-build --no-restore: 1.060 pruebas aprobadas, 0 fallidas, 0 omitidas; 120 pruebas transversales detalladas en validacion-automatizada.json. La nueva prueba Buscar_DesdeMenu_CargaContextoRealYConservaRetiro está presente y aprobada en ese TRX. Al retirar la pantalla genérica se retiró también su caso de preview descubierto automáticamente; el total se refiere al código actual, no a una suma de contadores históricos.

Comparación final con fase 0: auditoría 931 → 936; conteos financieros, estados y totales sin cambios. El aviso de CRE-01-000004 queda leído. La preferencia local vuelve a Light, su estado original, después de comprobar Dark en un reinicio real. La aplicación queda en Inicio con sesión Development.

Conclusión: base transversal corregida y verificada para continuar fase 2. Los casos expresamente marcados como regresión por módulo en la matriz mantienen su estado pendiente; no se declara aprobación global del sistema.
