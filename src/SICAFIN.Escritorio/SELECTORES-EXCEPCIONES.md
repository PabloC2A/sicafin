# Excepciones de captura en el cierre de Fase 3

Los selectores consultan los servicios existentes. No crean ni modifican catálogos. La referencia manual se conserva donde retirarla impediría una operación vigente. La validación de estas referencias permanece en el servidor.

## Sin consulta apta para seleccionar el dato

| Pantalla o diálogo | Propiedades que conservan captura manual | Motivo |
| --- | --- | --- |
| Nómina | `EmpleadoAjusteId`, `ConceptoAjusteId` | No hay un catálogo consultable de empleados ni de conceptos para agregar un ajuste. |
| Auditorías y hallazgos | `PlanControlId`, `HallazgoEvidenciaArchivoId`, `InformeArchivoId` | La consulta devuelve vínculos ya registrados, pero no permite elegir otro plan ni un archivo nuevo para vincular. |
| Seguimiento del plan de auditoría | `EvidenciaArchivoId` | No hay un catálogo para elegir el archivo de evidencia. |
| Integridad de auditoría | `ArchivoIdsTexto` | La tabla permite volver a verificar un archivo de la muestra. Para archivos específicos fuera de ella, no hay un listado consultable. |
| Dignatarios y requisitos | `DignatarioConsultaId`, `CeseDignatarioId` | La consulta exige el identificador del dignatario. No hay un listado general; el cese también admite la consulta previa y la sesión. |
| Cese de dignatario | `ArchivoInformeFinId`, `ArchivoAvisoSepsId`, `ArchivoAvisoUafeId` | No hay un listado de documentos de salida aptos para el cese. |
| Posesión de dignatario | `ArchivoInformeFinAnteriorId`, `ArchivoAvisoSalidaSepsAnteriorId`, `ArchivoAvisoSalidaUafeAnteriorId` | No hay un listado de los documentos de salida aptos del oficial anterior. |
| Multas a socios | `ConceptoId` | Consultar cargos pendientes no lista los conceptos habilitados para crear una multa. |

## Vías de contingencia con una consulta existente

- La búsqueda por identificación es la vía principal para `AuditorPersonaId` (Auditoría), `SocioId` (Derechos del titular), `SocioId` y `PersonaId` (Posesión) y `SociosIdsTexto` (Multas). Si no se puede consultar, el formulario presenta la captura de contingencia sin alterar los permisos del servidor.
- `PoliticaId` (Adoptar resolución), `PoliticaRetencionId` (Dignatarios) y `SelloPoliticaId` (Operación técnica) ofrecen el catálogo administrativo o las opciones institucionales. Para un rol que no puede listar una política personalizada, se admite su referencia manual.
- `DignatarioConsultaId` ya era una búsqueda fuera de los 54 campos inventariados. Se conserva porque permite llegar a los requisitos y a las referencias seleccionables del resultado.

- La selección de usuarios activos es la vía principal para `ResponsableId` (Plan de auditoría) y `ResponsableAlertaId` (Operación técnica). Si el rol no puede consultar el catálogo administrativo, se habilita la referencia manual.
