# SCRUM-141 · CU-D16.3 Cargar datos de apertura

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D16.3 Cargar datos de apertura · módulo D16 Operación técnica |
| Actor | Administrador del sistema (secundarios: Contador, Representante legal) |
| Sprint · puntos · prioridad | 12 · 8 · Highest |
| Permiso | `d16.cargar_datos_de_apertura` · Contador=P, Representante legal=P, Administrador del sistema=E · Equipo principal (consola de administración) |

## Objetivo

Como administrador del sistema, quiero cargar los datos de apertura de la caja (socios, ahorros, créditos vigentes y saldos contables) con validación y conciliación.

**Resultado esperado:** Datos de apertura cargados, conciliados y firmados; la caja puede operar.

**Precondición:** Institución, catálogos y plan de cuentas configurados; copia de respaldo verificada (CU-D16.1). Para la carga real, la caja prepara las plantillas desde las fuentes oficiales de la sección 3 del plan de piloto y el contador concilia los saldos a la fecha de corte. La instalación local de referencia aporta formatos y flujos para el análisis funcional.

**Flujo principal (de la ficha):**

1. El administrador elige el tipo de dato (personas y socios, cuentas de ahorro, créditos vigentes o saldos contables) y el archivo de la plantilla.
2. El sistema valida cada fila con las reglas del sistema.
3. El sistema muestra el informe de errores por fila.
4. El administrador pide la carga del lote, primero en ensayo y luego en definitiva.
5. El sistema verifica que la apertura no se haya cerrado antes y carga el lote; en ensayo no guarda cambios.
6. Para la carga definitiva, el sistema exige el acta del lote suscrita por el contador y el representante legal, y verifica su fecha de corte y huella.
7. En la unidad de escritura persiste el lote y concilia los saldos contra los totales oficiales autorizados.
8. Confirma saldos, acta, cierre de apertura y resultado juntos. El ensayo entrega su informe sin confirmar una carga.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D16 Operación técnica`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D16.3 Cargar datos de apertura`
- Clases: — (páginas: Aplicación · Operación técnica)
- Operaciones que debe tener el código, con la firma del diagrama de clases: IImportadorApertura.aperturaRealizada, IImportadorApertura.cargar, IImportadorApertura.cerrarApertura, IImportadorApertura.conciliar, IImportadorApertura.validarLote, ServicioCargarDatosDeApertura.cargarLote, ServicioCargarDatosDeApertura.firmarActa, ServicioCargarDatosDeApertura.validarLote
- Tablas físicas: —

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D16/OperacionTecnica.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-139)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D16/ServicioCargarDatosDeApertura.cs` · **crea**
- `src/SICAFIN.Infraestructura.Operacion/ImportadorApertura.cs` (implementación de IImportadorApertura, si aún no existe) · **extiende** (la crea SCRUM-37)
- `src/SICAFIN.Servicio/Modulos/D16/OperacionTecnicaGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-139)
- `src/SICAFIN.Servicio/Modulos/D16/ModuloOperacionTecnica.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-139)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaOperacionTecnica.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-139)
- `src/SICAFIN.Escritorio/Pantallas/PantallaOperacionTecnicaViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-139)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D16/ServicioCargarDatosDeAperturaPruebas.cs` · **crea**

## Interfaz afectada

`PantallaOperacionTecnica`, en Equipo principal (consola de administración). La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- La carga final se hace una sola vez y exige respaldo previo
- Cada saldo se concilia contra la contabilidad a la fecha de corte
- El acta la firman el contador y el representante legal

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-141/CA-n")]`.

- **CA-1.** Dado: configuración completa y respaldo verificado. Cuando se completa el flujo principal, entonces: datos cargados, conciliados y firmados; la caja puede operar.
- **CA-2.** Flujo 2a: El lote tiene errores: el sistema muestra el informe y no lo carga; el administrador corrige el archivo.
- **CA-3.** Un dato inválido, una diferencia de conciliación o un fallo durante el lote revierte toda la apertura. El informe identifica filas y diferencias.
- **CA-4.** La carga final se hace una sola vez y exige respaldo previo; el ensayo no guarda cambios.
- **CA-5.** El lote se vincula a fuentes oficiales y acta firmada por contador y representante legal, con fecha de corte y huella del lote. El sistema confirma acta, saldos conciliados y cierre de apertura juntos.
- **CA-6.** Se ensaya con datos sintéticos o anonimizados antes del ensayo de carga (Sprint 13) y se repite en el piloto.
- **CA-7.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-8.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioCargarDatosDeApertura` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `OperacionTecnicaGrpc.cs`, que solo traduce el mensaje y llama a `ServicioCargarDatosDeApertura`, y su registro en `ModuloOperacionTecnica.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaOperacionTecnicaViewModel` implementa `IPantalla` de U-01 con el permiso `d16.cargar_datos_de_apertura`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-139, SCRUM-37
