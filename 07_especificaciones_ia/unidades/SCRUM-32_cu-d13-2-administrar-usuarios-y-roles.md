# SCRUM-32 · CU-D13.2 Administrar usuarios y roles

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D13.2 Administrar usuarios y roles · módulo D13 Seguridad y administración |
| Actor | Administrador del sistema; Representante legal (solo flujo 1c) |
| Sprint · puntos · prioridad | 2 · 8 · High |
| Permiso | `d13.administrar_usuarios_y_roles` · Administrador del sistema=E, Auditor=P · Equipo principal (consola de administración) |

## Objetivo

Como administrador del sistema, quiero administrar usuarios, roles compatibles y la suplencia temporal del oficial de cumplimiento, para garantizar la segregación de funciones y la continuidad del control de prevención de lavado ante la ausencia temporal del titular.

**Resultado esperado:** Usuario con roles compatibles; cada asignación tiene vigencia.

**Precondición:** La persona está registrada.

**Flujo principal (de la ficha):**

1. El administrador crea el usuario de una persona y le asigna sus roles.
2. El sistema crea el usuario con su clave inicial derivada con argon2id.
3. El sistema verifica los permisos de cada rol y lo asigna si no es incompatible con otro del usuario.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D13 Seguridad y administración`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D13.2 Administrar usuarios y roles` · fragmentos: break, loop
- Máquina de estados: ES-10 (ES-10 Usuario), ES-24 (ES-24 Suplencia de rol)
- Clases: Rol, SuplenciaRol, Usuario (páginas: Aplicación · Seguridad y administración | Seguridad, auditoría y datos personales)
- Operaciones que debe tener el código, con la firma del diagrama de clases: Rol.puede, ServicioAdministrarUsuariosYRoles.cerrarSuplencia, ServicioAdministrarUsuariosYRoles.crearRol, ServicioAdministrarUsuariosYRoles.crearUsuario, ServicioAdministrarUsuariosYRoles.registrarSuplencia, ServicioAdministrarUsuariosYRoles.retirarRol, SuplenciaRol.finalizar, SuplenciaRol.revocar, Usuario.asignarRol, Usuario.retirarRol
- Tablas físicas: `aud_rol`, `aud_suplencia_rol`, `aud_usuario`, `aud_usuario_rol`, `gob_resolucion_organo`, `reg_feriado`, `reg_parametro_normativo`
- Librería decidida: argon2id con `Konscious.Security.Cryptography.Argon2`; la agrega SCRUM-31 y esta unidad solo usa `IDerivadorClaves`, sin tocar paquetes (véase `00_gobernanza/DECISIONES.md`, DEC-81)

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D13/SeguridadYAdministracion.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-31)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D13/ServicioAdministrarUsuariosYRoles.cs` · **crea**
- `src/SICAFIN.Dominio/SeguridadAuditoriaYDatosPersonales/Rol.cs` · **crea**
- `src/SICAFIN.Dominio/SeguridadAuditoriaYDatosPersonales/SuplenciaRol.cs` · **crea**
- `src/SICAFIN.Dominio/SeguridadAuditoriaYDatosPersonales/Usuario.cs` · **extiende** (la crea SCRUM-31)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/SeguridadAuditoriaYDatosPersonales/RolRepositorio.cs` (SQL con Dapper de `aud_rol`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/SeguridadAuditoriaYDatosPersonales/SuplenciaRolRepositorio.cs` (SQL con Dapper de `aud_suplencia_rol`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/SeguridadAuditoriaYDatosPersonales/UsuarioRepositorio.cs` (SQL con Dapper de `aud_usuario`) · **extiende** (la crea SCRUM-31)
- `src/SICAFIN.Servicio/Modulos/D13/SeguridadYAdministracionGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-31)
- `src/SICAFIN.Servicio/Modulos/D13/ModuloSeguridadYAdministracion.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-31)
- `tests/SICAFIN.Pruebas/Dominio/SeguridadAuditoriaYDatosPersonales/RolPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/SeguridadAuditoriaYDatosPersonales/SuplenciaRolPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/SeguridadAuditoriaYDatosPersonales/UsuarioPruebas.cs` · **extiende** (la crea SCRUM-31)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaAdministracion.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-31)
- `src/SICAFIN.Escritorio/Pantallas/PantallaAdministracionViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-31)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D13/ServicioAdministrarUsuariosYRolesPruebas.cs` · **crea**

## Interfaz afectada

`PantallaAdministracion`, en Equipo principal (consola de administración). La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Segregación de funciones (separación estática de RBAC, `DEC-89`): sin roles incompatibles en un mismo usuario (`aud_incompatibilidad_rol`, `23` pares).
- **Suplencia temporal del Oficial de Cumplimiento — Por norma (`DEC-87`, `DEC-90`, `DEC-92`):** marco común **`JPRF-T-2025-0158`** (RO Supl. 70 de 30/06/2025; vigente desde `29/07/2025` por Disposición General Primera; la resolución rige desde su expedición el `12/06/2025`; Arts. `2`, `16`, `18 g)`, `20 r)`, `21`, `22`, `24` penúltimo inc. y `25`) y norma específica para cajas de grupos 1 y 2 **`SEPS-2025-0174` Arts. 24 num. 4 y 25 inc. 3**: ante la ausencia temporal del oficial titular, el representante legal asume sus funciones sin condición ni aprobación previa hasta por un término máximo de 30 días hábiles (lunes a viernes descontando los feriados nacionales y locales vigentes del calendario de la caja en `reg_feriado`; `COMYF` Disp. Gen. Décima Octava y Código Civil Art. 35). No se modela suplente formal en V1 para grupos 1 y 2 (`DEC-90`; hueco documentado para grupo 3). El régimen del grupo 3 aplica `0158` íntegra y por referencia los parámetros de `0174` (`DEC-91`).
- **Suplencia temporal del Oficial de Cumplimiento — Registro y control del producto (`DEC-87`):** el sistema habilita una excepción temporal acotada a la incompatibilidad entre `REPRESENTANTE_LEGAL` y `OFICIAL_CUMPLIMIENTO`, registrada en `aud_suplencia_rol` con fecha de inicio (`desde`), fecha de fin obligatoria (`hasta`), `motivo`, documento de respaldo opcional (`resolucion_organo_control_id` nullable; **sin** exigir aprobación previa), rastro encadenado en `aud_bitacora_auditoria` y límite superior parametrizado en **`PLAZO_SUPLENCIA_OC`** (`30` `DIAS_TERMINO` en `reg_parametro_normativo`, con tope legal máximo `<= 30` como excepción deliberada a `DEC-78`). La suplencia la registra el propio representante legal (`registrado_por` igual al usuario suplente); la base rechaza el registro hecho por otro usuario. No hay aviso interno obligatorio.

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-32/CA-n")]`, mapeada a su prueba de aceptación o de esquema (`T11` en `03_datos/modelo-fisico-sqlite/pruebas/probar_esquema.py`).

- **CA-1** (`ServicioAdministrarUsuariosYRolesPruebas`): Dado: La persona está registrada. Cuando se completa el flujo principal, entonces: Usuario con roles compatibles; cada asignación tiene vigencia.
- **CA-2** (`ServicioAdministrarUsuariosYRolesPruebas`): Flujo 1a: Se retira un rol al usuario: el administrador registra la fecha y termina.
- **CA-3** (`ServicioAdministrarUsuariosYRolesPruebas`): Flujo 1b: Se crea un rol: el administrador registra sus permisos e incompatibilidades y termina.
- **CA-4** (`ServicioAdministrarUsuariosYRolesPruebas`, `T11`): Flujo 3a: El rol es incompatible con otro del usuario (y no existe suplencia temporal vigente para ese período): el sistema no lo asigna.
- **CA-5** (`ServicioAdministrarUsuariosYRolesPruebas`): Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-6** (`ServicioAdministrarUsuariosYRolesPruebas`, `T11`): La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).
- **CA-7 (Flujo 1c · registro directo de suplencia válida — `ServicioAdministrarUsuariosYRolesPruebas`, `T11`):** Se registra en `aud_suplencia_rol` la suplencia de un usuario con rol `REPRESENTANTE_LEGAL` vigente asumiendo `OFICIAL_CUMPLIMIENTO`, indicando `desde`, `hasta` obligatoria y `motivo` (sin exigir aprobación previa ni resolución obligatoria, `DEC-87`); el sistema registra la suplencia en estado `VIGENTE` y deja constancia en `aud_bitacora_auditoria`.
- **CA-8 (Flujo 1c · habilitación estricta dentro del rango aprobado — `ServicioAdministrarUsuariosYRolesPruebas`, `T11`):** La asignación temporal de `OFICIAL_CUMPLIMIENTO` en `aud_usuario_rol` se admite únicamente cuando `hasta` no es nulo y el intervalo `[aud_usuario_rol.desde, aud_usuario_rol.hasta]` queda contenido por completo dentro del rango aprobado `[sr.desde, sr.hasta]`; se rechaza cualquier asignación sin fecha de fin (`hasta IS NULL`) o fuera del rango aprobado (`aud_usuario_rol.desde < sr.desde` o `aud_usuario_rol.hasta > sr.hasta`).
- **CA-9 (Flujo 1c · cierre atómico de suplencia — `ServicioAdministrarUsuariosYRolesPruebas`, `T11`):** Una suplencia `VIGENTE` se cierra pasando a `FINALIZADA` (retorno del titular o cumplimiento del término) o `REVOCADA` (retiro anticipado), exigiendo `fecha_cierre >= desde`; el cierre actualiza atómicamente en la base el vencimiento del rol temporal (`aud_usuario_rol.hasta = fecha_cierre`), impide su re-extensión posterior y deja constancia en bitácora.
- **CA-10 (Flujo 1c · bloqueo de pares no autorizados — `ServicioAdministrarUsuariosYRolesPruebas`, `T11`):** El sistema rechaza registrar una suplencia temporal para cualquier par de roles incompatibles distinto de `REPRESENTANTE_LEGAL` asumiendo `OFICIAL_CUMPLIMIENTO`.
- **CA-11 (Flujo 1c · días hábiles con el calendario de la caja — `T11`, `DEC-92`):** Al validar `PLAZO_SUPLENCIA_OC`, la base descuenta sábados, domingos y los feriados nacionales y locales vigentes en `reg_feriado`. Un feriado dado de baja deja de descontar. Si el calendario no tiene feriados en el rango, cuenta lunes a viernes.
- **CA-12 (Flujo 1c · plazo máximo parametrizado y tope legal — `ServicioAdministrarUsuariosYRolesPruebas`, `T11`):** El término máximo de suplencia se lee siempre desde `reg_parametro_normativo` por su código **`PLAZO_SUPLENCIA_OC`** (`30` `DIAS_TERMINO` en la semilla) mediante `IParametrosVigentes` y disparador en BD; cambiar el valor vigente del parámetro hacia un límite más estricto (por ejemplo, de `30` a `10`) modifica el límite aplicado sin tocar el código, mientras la base rechaza configurar `PLAZO_SUPLENCIA_OC > 30` (tope legal máximo de `SEPS-2025-0174` Art. 25 inc. 3, excepción deliberada a `DEC-78`).
- **CA-13 (Flujo 1c · registro por el propio representante legal — `ServicioAdministrarUsuariosYRolesPruebas`, `T11`):** La suplencia solo se registra cuando el usuario que la registra es el mismo representante legal que asume la función; si la registra otro usuario (por ejemplo, el administrador del sistema), la base la rechaza. Su ejercicio se coordina con `SCRUM-90` CA-6/CA-7 y `SCRUM-79`.

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `trg_aud_usuario_rol__incompatible` y `trg_aud_usuario_rol__incompatible_update`: rechazan roles incompatibles en el mismo período salvo suplencia `VIGENTE` en `aud_suplencia_rol` (`REPRESENTANTE_LEGAL` → `OFICIAL_CUMPLIMIENTO`) con `hasta IS NOT NULL` dentro de `[sr.desde, sr.hasta]`; admiten acortar/cerrar `aud_usuario_rol.hasta` al finalizar o revocar la suplencia e impiden re-extenderla.
- `trg_aud_suplencia_rol__solo_rep_legal_oc`, `trg_aud_suplencia_rol__plazo_maximo` (descuenta los feriados vigentes de `reg_feriado`), `trg_aud_suplencia_rol__sin_solape`, `trg_aud_suplencia_rol__estado_insert`, `trg_aud_suplencia_rol__transicion_estado` (incluye `fecha_cierre >= desde` junto al `CHECK` de tabla), `trg_aud_suplencia_rol__cierre_atomico_rol` (cierra atómicamente `aud_usuario_rol.hasta = NEW.fecha_cierre` al pasar a `FINALIZADA`/`REVOCADA`), `trg_aud_suplencia_rol__actor_sesion_registrado_por_ins` y `trg_aud_suplencia_rol__actor_sesion_cerrado_por_upd`.
- `trg_reg_parametro_normativo__tope_suplencia_oc_ins` y `trg_reg_parametro_normativo__tope_suplencia_oc_upd`: bloquean registrar o actualizar `PLAZO_SUPLENCIA_OC` por encima de `30` días término (tope legal, excepción deliberada a `DEC-78`).
- Además, reglas genéricas: «Bitácora encadenada» y «Sin borrado» en `aud_usuario`, `aud_rol`, `aud_usuario_rol`, `aud_incompatibilidad_rol`, `aud_suplencia_rol` y `reg_feriado`.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioAdministrarUsuariosYRoles` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `SeguridadYAdministracionGrpc.cs`, que solo traduce el mensaje y llama a `ServicioAdministrarUsuariosYRoles`, y su registro en `ModuloSeguridadYAdministracion.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaAdministracionViewModel` implementa `IPantalla` de U-01 con el permiso `d13.administrar_usuarios_y_roles`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-31
