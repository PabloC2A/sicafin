# SCRUM-139 · CU-D16.1 Respaldar y restaurar la base

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D16.1 Respaldar y restaurar la base · módulo D16 Operación técnica |
| Actor | Administrador del sistema |
| Sprint · puntos · prioridad | 6 · 8 · Highest |
| Permiso | `d16.respaldar_y_restaurar_la_base` · Administrador del sistema=E · Equipo principal (consola de administración) |

## Objetivo

Como administrador del sistema, quiero respaldar y restaurar la base de datos con verificación de integridad.

**Resultado esperado:** Copia verificada guardada fuera del equipo, o base restaurada con su bitácora íntegra.

**Precondición:** Para restaurar: ningún turno de caja abierto.

**Flujo principal (de la ficha):**

1. El administrador genera una copia de respaldo de la base y la guarda en un medio externo.
2. El sistema genera la copia cifrada y calcula su huella.
3. El sistema verifica la copia contra su huella y muestra el resultado.
4. Para restaurar, el administrador elige una copia y el representante legal confirma.
5. El sistema verifica la huella de la copia y restaura la base.
6. El sistema verifica la cadena de la bitácora y muestra el resultado de la restauración.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D16 Operación técnica`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D16.1 Respaldar y restaurar la base` · fragmentos: break
- Escenarios de arquitectura: SC-4, SC-5
- Clases: — (páginas: Aplicación · Operación técnica)
- Operaciones que debe tener el código, con la firma del diagrama de clases: IBitacora.verificarCadena, IRespaldoBase.generarCopia, IRespaldoBase.restaurar, IRespaldoBase.verificarCopia, ServicioRespaldarYRestaurarLaBase.respaldar, ServicioRespaldarYRestaurarLaBase.restaurar
- Tablas físicas: —

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D16/OperacionTecnica.proto` (solo los mensajes de este caso de uso) · **crea**

**Backend Developer**

- `src/SICAFIN.Aplicacion/D16/ServicioRespaldarYRestaurarLaBase.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/Bitacora.cs` (implementación de IBitacora, si aún no existe) · **extiende** (la crea SCRUM-61)
- `src/SICAFIN.Infraestructura.Operacion/RespaldoBase.cs` (implementación de IRespaldoBase, si aún no existe) · **extiende** (la crea SCRUM-87)
- `src/SICAFIN.Servicio/Modulos/D16/OperacionTecnicaGrpc.cs` (solo los métodos de este caso de uso) · **crea**
- `src/SICAFIN.Servicio/Modulos/D16/ModuloOperacionTecnica.cs` (solo el registro de este caso de uso) · **crea**

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaOperacionTecnica.axaml(.cs)` (solo la parte de este caso de uso) · **crea**
- `src/SICAFIN.Escritorio/Pantallas/PantallaOperacionTecnicaViewModel.cs` (solo la parte de este caso de uso) · **crea**

**QA Engineer**

- `tests/SICAFIN.Pruebas/D16/ServicioRespaldarYRestaurarLaBasePruebas.cs` · **crea**

## Interfaz afectada

`PantallaOperacionTecnica`, en Equipo principal (consola de administración). La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- La restauración la confirma el representante legal
- Toda copia y restauración queda en la bitácora
- La copia sale cifrada

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-139/CA-n")]`.

- **CA-1.** Dado: ningún turno abierto al restaurar. Cuando se completa el flujo principal, entonces: copia verificada guardada fuera del equipo, o base restaurada con su bitácora íntegra.
- **CA-2.** Flujo 5a: La huella no coincide: el sistema no restaura y termina.
- **CA-3.** La restauración la confirma el representante legal (otro usuario distinto del administrador).
- **CA-4.** Toda copia y restauración queda registrada en `aud_bitacora_auditoria`; toda copia se genera mediante la API oficial de respaldo en línea `SqliteConnection.BackupDatabase` hacia una conexión de destino cifrada (`cipher=sqlcipher&legacy=4`, sin archivos intermedios en texto plano; se descarta `VACUUM INTO` con `auto_vacuum=INCREMENTAL`, `ADR-031`) seguido de **verificación automática obligatoria de cabecera no-plaintext** (`"SQLite format 3"` ausente en los primeros 16 bytes) y huella SHA-256. Toda restauración ejecuta primero `PRAGMA wal_checkpoint(TRUNCATE);` con sesiones detenidas.
- **CA-5.** Se apoya en la prueba técnica SCRUM-87 (Sprint 4, por script); este caso de uso le da la pantalla y el control de confirmación.
- **CA-6.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-7.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).
- **CA-8 (Estado de salud del servicio · `DISENO_DE_SISTEMA.md` §8).** El RPC `ConsultarSalud` de `SICAFIN.Contratos` (propio, sin `Grpc.AspNetCore.HealthChecks`) informa, sin datos personales: si `caja.db` abre, el estado de la fecha operativa, el tamaño del archivo `WAL`, el espacio libre en disco, la antigüedad del último respaldo verificado y los días de vigencia del certificado TLS. Cada valor fuera de umbral produce una alerta visible para el administrador y no bloquea la operación.
- **CA-9 (Respaldo según el uso · `DEC-98`).** El planificador (`SCRUM-86`) respalda al cerrar cada turno, antes de cada cierre diario y en las franjas de poco uso que calcula del perfil de operaciones de las últimas cuatro semanas, tras 60 segundos sin escrituras. Si pasan 30 minutos con cambios sin respaldar, respalda igual. Sin cambios no genera copia. Las pruebas, con `FakeTimeProvider`: (a) con escrituras continuas nunca pasan más de 30 minutos entre copias; (b) sin escrituras no se crea ninguna copia; (c) con un perfil sembrado la copia cae en la franja de poco uso; (d) un cajero que escribe durante la copia no espera más de `500 ms`; (e) se conservan las últimas 12 copias del día y cada una pasa la verificación de CA-4.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioRespaldarYRestaurarLaBase` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `OperacionTecnicaGrpc.cs`, que solo traduce el mensaje y llama a `ServicioRespaldarYRestaurarLaBase`, y su registro en `ModuloOperacionTecnica.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaOperacionTecnicaViewModel` implementa `IPantalla` de U-01 con el permiso `d16.respaldar_y_restaurar_la_base`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-61, SCRUM-87
