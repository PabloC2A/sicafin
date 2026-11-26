# SCRUM-86 · Ejecuciones de procesos programados e identidades de sistema

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Tipo | Tarea técnica |
| Sprint · puntos · prioridad | 6 · 3 · High |

## Objetivo

Tabla de ejecuciones con estado, reintentos y punto de reanudación; un usuario de sistema por proceso.

- Tablas físicas: `aud_bitacora_auditoria`, `aud_ejecucion_proceso`, `aud_usuario`

## Modelo de referencia

- Secuencia: SD-D15.C Cierre diario y fecha operativa, en diagramas-secuencia-caja-ahorro.drawio.
- Estados: ES-28 Cierre de fecha operativa, en diagramas-estados-caja-ahorro.drawio.

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Backend Developer**

- `src/SICAFIN.Aplicacion/D15/PlanificadorProcesos.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/Procesos/RegistroEjecuciones.cs` (persiste y consulta `aud_ejecucion_proceso`, `aud_usuario` de sistema y `aud_bitacora_auditoria` con Dapper) · **crea**
- `src/SICAFIN.Servicio/Modulos/Comun/ModuloComun.cs` (solo el registro de esta pieza) · **extiende** (la crea U-01)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D15/PlanificadorProcesosPruebas.cs` · **crea**

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-86/CA-n")]`.

- **CA-1.** Ejecutar dos veces el devengamiento del mismo día no duplica nada.
- **CA-2.** Cada ejecución queda registrada en `aud_ejecucion_proceso` (`estado`, `reintentos`, `punto_reanudacion`, `registros_procesados`, `registros_fallidos`) con identidad propia de usuario de sistema en `aud_usuario`, quedando distinguida en `aud_bitacora_auditoria`.
- **CA-3.** Antes de cada proceso de cierre se genera el respaldo automático (RNF-12).
- **CA-4.** Un registro que falla se registra y se omite; el proceso sigue y el informe final lista éxitos y errores (RNF-13).
- **CA-5.** El cierre diario de 5.000 socios termina en 5 minutos o menos (RNF-02).

- **CA-6.** SD-D15.C y ES-28 rigen el cierre. Reclamar la ejecución única y marcar EN_CIERRE bloquea nuevas escrituras ordinarias. Verificar respaldo y confirmar efectos y avance por lote. Tras completar procesos requeridos y cuadre, cerrar fecha y abrir la siguiente en la misma unidad. Ante fallo bloqueante, conservar fecha y reanudar sin duplicar.

## Depende de o invoca

U-01, SCRUM-80, U-02
