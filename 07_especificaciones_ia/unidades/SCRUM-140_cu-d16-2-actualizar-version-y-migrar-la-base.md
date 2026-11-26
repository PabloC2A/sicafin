# SCRUM-140 · CU-D16.2 Actualizar versión y migrar la base

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D16.2 Actualizar versión y migrar la base · módulo D16 Operación técnica |
| Actor | Administrador del sistema |
| Sprint · puntos · prioridad | 7 · 3 · High |
| Permiso | `d16.actualizar_version_y_migrar_la_base` · Administrador del sistema=E · Equipo principal (consola de administración) |

## Objetivo

Como administrador del sistema, quiero actualizar la versión del sistema y migrar la base sin perder datos.

**Resultado esperado:** Versión nueva aplicada con la base íntegra.

**Precondición:** Ningún turno de caja abierto.

**Flujo principal (de la ficha):**

1. El administrador elige la nueva versión del sistema.
2. El sistema verifica que haya un respaldo vigente.
3. El sistema aplica las migraciones de la base.
4. El sistema verifica la cadena de la bitácora tras la migración.
5. El sistema muestra la versión aplicada.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D16 Operación técnica`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D16.2 Actualizar versión y migrar la base` · fragmentos: break
- Clases: — (páginas: Aplicación · Operación técnica)
- Operaciones que debe tener el código, con la firma del diagrama de clases: IActualizadorBase.aplicarMigraciones, IBitacora.verificarCadena, IRespaldoBase.hayRespaldoVigente, ServicioActualizarVersionYMigrarLaBase.actualizar
- Tablas físicas: —

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D16/OperacionTecnica.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-139)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D16/ServicioActualizarVersionYMigrarLaBase.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/ActualizadorBase.cs` (implementación de IActualizadorBase, si aún no existe) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Bitacora.cs` (implementación de IBitacora, si aún no existe) · **extiende** (la crea SCRUM-61)
- `src/SICAFIN.Infraestructura.Operacion/RespaldoBase.cs` (implementación de IRespaldoBase, si aún no existe) · **extiende** (la crea SCRUM-87)
- `src/SICAFIN.Servicio/Modulos/D16/OperacionTecnicaGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-139)
- `src/SICAFIN.Servicio/Modulos/D16/ModuloOperacionTecnica.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-139)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaOperacionTecnica.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-139)
- `src/SICAFIN.Escritorio/Pantallas/PantallaOperacionTecnicaViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-139)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D16/ServicioActualizarVersionYMigrarLaBasePruebas.cs` · **crea**

## Interfaz afectada

`PantallaOperacionTecnica`, en Equipo principal (consola de administración). La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Siempre después de un respaldo verificado
- No se actualiza con turnos de caja abiertos

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-140/CA-n")]`.

- **CA-1.** Dado: ningún turno abierto y base respaldada con conexiones de estación detenidas (modo offline / arranque restringido cuando `FabricaConexiones` de SCRUM-80 detecta `user_version < esperada`, sin dependencia circular con `SCRUM-80`). El sistema ejecuta `PRAGMA wal_checkpoint(TRUNCATE);`, aplica `PRAGMA foreign_keys = OFF` **fuera** de la transacción DDL de SQLite, ejecuta la migración incremental verificada desde `03_datos/modelo-fisico-sqlite/`, reactiva `PRAGMA foreign_keys = ON`, valida `PRAGMA foreign_key_check` vacío y actualiza `PRAGMA user_version`, quedando la nueva versión aplicada con la base íntegra.
- **CA-2.** Flujo 2a: No hay respaldo vigente: el sistema no actualiza y pide respaldar primero (CU-D16.1). Tampoco ejecuta rotación de clave (`PRAGMA cipher = 'sqlcipher'; PRAGMA legacy = 4; PRAGMA rekey = ...;` manteniendo modo `WAL` en SQLite3 Multiple Ciphers conforme a `ADR-031`) sin completar previamente `PRAGMA wal_checkpoint(TRUNCATE);` y un respaldo cifrado verificado mediante `SqliteConnection.BackupDatabase`.
- **CA-3.** No se actualiza con turnos de caja abiertos ni con sesiones activas; siempre después de un respaldo verificado.
- **CA-4.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-5.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioActualizarVersionYMigrarLaBase` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `OperacionTecnicaGrpc.cs`, que solo traduce el mensaje y llama a `ServicioActualizarVersionYMigrarLaBase`, y su registro en `ModuloOperacionTecnica.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaOperacionTecnicaViewModel` implementa `IPantalla` de U-01 con el permiso `d16.actualizar_version_y_migrar_la_base`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-139, SCRUM-61, SCRUM-87
