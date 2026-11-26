# SCRUM-26 · ADR de motor de base de datos y concurrencia

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Tipo | Tarea técnica |
| Sprint · puntos · prioridad | 1 · 2 · High |

## Objetivo

Conforme a `ADR-001`, la base de datos SQLite cifrada reside exclusivamente en el equipo principal dedicado de la caja y atiende hasta 5 estaciones concurrentes mediante el servicio local `SICAFIN.Servicio` por gRPC/TLS (`ADR-032`). Esta unidad mide con carga real que la topología sostiene la operación simultánea de ventanilla y formaliza los umbrales técnicos para escalamiento futuro a PostgreSQL o servidor dedicado.

> La decisión `ADR-001` rige en la especificación general (`00_gobernanza/ADR.md`); la unidad mide que la topología la sostiene. Prueba de carga: la de CA-1 lleva `[Trait("Categoria", "Carga")]` y, al empezar, `Assert.SkipUnless` con la variable de entorno `SICAFIN_PRUEBA_CARGA=1`. Así queda fuera de la suite por defecto: la integración continua y las compuertas corren `--filter "Categoria!=Carga"`, y aunque alguien corra `dotnet test` completo, la prueba se omite. La ejecuta un operador en terminal dedicada: `SICAFIN_PRUEBA_CARGA=1 dotnet test tests/SICAFIN.Pruebas --filter "Categoria=Carga"`. Dura unos 35 minutos: 30 de carga más la preparación de la copia y la verificación de la cadena. El percentil 95 medido, la fecha y el equipo se anotan en ADR-001 (`docs/adr/ADR-001_base-en-equipo-principal.md` creado en U-00 y extendido por esta unidad). CA-2 (apagado brusco) dura segundos y va en la suite normal, sin esa categoría.

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `docs/adr/ADR-001_base-en-equipo-principal.md` (medición y criterio de migración, CA-3) · **extiende** (la crea U-00)
- `tests/SICAFIN.Pruebas/Arquitectura/DependenciasPruebas.cs` (CA-4) · **extiende** (la crea U-00)

**QA Engineer**

- `tests/SICAFIN.Pruebas/Carga/VentanillaConcurrentePruebas.cs` (CA-1 y CA-2) · **crea**
- `tests/SICAFIN.Pruebas/Documentacion/AdrPruebas.cs` (CA-3) · **crea**

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-26/CA-n")]`.

- **CA-1.** Prueba de carga con 5 escritores simultáneos durante 30 minutos sobre la fábrica de conexiones (SCRUM-80), en modo WAL con `BEGIN IMMEDIATE`: cada escritor graba, en una copia de `caja-inicial.db`, transacciones cortas de escritura con su evento de bitácora (la mezcla de la ventanilla real se mide de nuevo al cerrar el primer sprint en que estén integrados el depósito, el retiro y el cierre de turno: SCRUM-46, SCRUM-47 y SCRUM-48). Se registra la espera de bloqueo en el percentil 95; pasa por debajo de 500 ms, con cero errores de base bloqueada, cero escrituras perdidas y la cadena de bitácora íntegra.
- **CA-2.** Prueba de apagado brusco a mitad de una escritura (proceso terminado sin cerrar la conexión): la base queda íntegra al reabrirla (`PRAGMA integrity_check` = ok) y la transacción interrumpida no deja rastro. La idempotencia por identificador de comando y la sesión las define y prueba U-01.
- **CA-3.** ADR registrado con su criterio de migración a un servidor en la red local o a PostgreSQL: espera de bloqueo sobre 500 ms, más de una estación de escritura fuera de la red local o más de 5 usuarios concurrentes.
- **CA-4.** El dominio y los casos de uso no dependen del motor: el cambio SQLite a PostgreSQL solo toca la capa de infraestructura: los repositorios y los disparadores de clase I y II (`ADR-034`, `ADR-035`).

## Prueba de cada criterio

Cada criterio tiene un rol responsable y su archivo de prueba. Cada rol implementa y verifica los criterios asignados en su archivo de prueba; en integración deben pasar todos los criterios de la unidad.

| Criterio | Rol | Archivo de prueba |
|---|---|---|
| CA-1 | QA Engineer | `tests/SICAFIN.Pruebas/Carga/VentanillaConcurrentePruebas.cs` |
| CA-2 | QA Engineer | `tests/SICAFIN.Pruebas/Carga/VentanillaConcurrentePruebas.cs` |
| CA-3 | QA Engineer | `tests/SICAFIN.Pruebas/Documentacion/AdrPruebas.cs` |
| CA-4 | Software Architect | `tests/SICAFIN.Pruebas/Arquitectura/DependenciasPruebas.cs` |

## Depende de o invoca

SCRUM-80, U-00
