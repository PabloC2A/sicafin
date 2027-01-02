using SICAFIN.Escritorio.Pantallas;

namespace SICAFIN.Escritorio.Navegacion;

internal static partial class GuiasEscritorio
{
    private static Dictionary<Type, GuiaEscritorio> CrearAdministracion() => new()
    {
        [typeof(PantallaUsuariosViewModel)] = new("Consultar cuentas, gestionar roles y acceso", "administración usuario seguridad cuenta rol desbloquear baja",
        [
            new("Filtre las cuentas",
                "Use el filtro de Cuentas de usuario para acotar la consulta. Compare el código, los nombres y el estado antes de seleccionar una fila.", Ancla: "FiltrosUsuarios"),
            new("Revise sus roles",
                "En Gestionar roles, compruebe la cuenta seleccionada y los roles registrados. Si confirma un cambio, vuelva a consultar la cuenta para verificarlo.", Ancla: "TablaUsuarios"),
            new("Compruebe la acción de acceso",
                "En Acceso de la cuenta, confirme que el usuario seleccionado sea el correcto; revise la fecha efectiva solo para la baja. Lea el resumen antes de pulsar Confirmar acción.", Ancla: "TablaUsuarios")
        ]),

        [typeof(PantallaCrearRolViewModel)] = new("Consultar permisos y crear un rol", "administración seguridad rol perfil permiso incompatibilidad tope",
        [
            new("Consulte los perfiles registrados",
                "Filtre por nombre y seleccione un perfil existente para revisar sus accesos e incompatibilidades antes de crear uno parecido.", Ancla: "FiltrosRoles"),
            new("Prepare los permisos del rol",
                "Pulse Nuevo rol y complete el nombre. Revise la lista Permisos y topes en centavos y contraste las incompatibilidades con el perfil que necesita.", Ancla: "CampoNombreRol", NombreObjetivo: "Nuevo rol"),
            new("Confirme la creación",
                "Antes de pulsar Crear rol, revise el conjunto de permisos y sus topes. Compruebe que el perfil figura en la consulta de perfiles registrados.", Ancla: "BotonCrearRol", NombreObjetivo: "Nuevo rol")
        ]),

        [typeof(PantallaSuplenciaViewModel)] = new("Registrar o cerrar una suplencia de cumplimiento", "administración seguridad suplencia cumplimiento vigencia resolución período",
        [
            new("Consulte suplencias",
                "Use Solo vigentes para acotar la lista. Seleccione la fila que le interesa y compruebe el período, el motivo y el estado.", Ancla: "FiltroSuplenciasVigentes"),
            new("Prepare el registro propio",
                "En Registrar suplencia propia, revise el inicio, el fin, el motivo y la resolución si corresponde antes de pulsar Registrar suplencia.", NombreObjetivo: "Registrar suplencia"),
            new("Verifique el cierre",
                "Para cerrar o revocar una suplencia, seleccione la fila correcta, abra Cerrar suplencia y revise la acción antes de confirmarla.", Ancla: "TablaSuplencias")
        ]),

        [typeof(PantallaInstitucionViewModel)] = new("Revisar y actualizar institución y oficina", "administración organización institución oficina parroquia RUC vínculo común",
        [
            new("Recupere la configuración",
                "Use la acción de consulta para recuperar la configuración. Compare la denominación y el RUC de la ficha institucional. Use Configuración inicial solo si corresponde a una institución nueva.", NombreObjetivo: "Actualizar datos"),
            new("Verifique los datos de oficina",
                "Abra Editar oficina cuando la institución ya esté configurada. Seleccione la parroquia y compruebe la dirección y el código de oficina antes de guardar los cambios.", Ancla: "DireccionOficina", NombreObjetivo: "Editar oficina"),
            new("Revise la vigencia del vínculo",
                "En Vínculo común, compare el historial con el documento de respaldo. Revise la fecha de inicio del nuevo vínculo y la de cierre del anterior antes de confirmar el cambio.", Ancla: "TipoVinculoCaja", NombreObjetivo: "Cambiar vínculo")
        ]),

        [typeof(PantallaCajasViewModel)] = new("Configurar una caja", "cajas fondos oficina límite efectivo",
        [
            new("Verifique la oficina institucional",
                "En Cajas y fondos, confirme la oficina institucional antes de crear un registro. Si no aparece, revise primero la configuración de la institución y sus oficinas.", Ancla: "NuevaCaja"),
            new("Abra Nueva caja",
                "En la cabecera de Cajas y fondos, elija Nueva caja. Este formulario registra una caja o un fondo; no abre un turno de ventanilla.", Ancla: "NuevaCaja"),
            new("Complete el tipo y el límite",
                "Seleccione el tipo de caja e ingrese el límite de efectivo en USD. Revise los datos antes de usar el botón de guardar; el asistente no guarda por usted.", Ancla: "NuevaCaja"),
            new("Compruebe el resultado",
                "Revise el mensaje de confirmación y use Consultar cajas para comprobar que el registro aparezca en el listado.", Ancla: "TablaCajasRegistradas", NombreObjetivo: "Actualizar datos")
        ]),

        [typeof(PantallaDivisionTerritorialViewModel)] = new("Consultar y mantener la división territorial", "organización catálogo provincia cantón parroquia relación",
        [
            new("Acote la consulta territorial",
                "En Consultar división territorial, utilice el código de provincia o cantón si lo conoce. Si necesita ver todo el catálogo, deje los filtros vacíos.", NombreObjetivo: "Filtrar por provincia"),
            new("Revise el catálogo correcto",
                "Pulse Listar catálogos y abra la pestaña Provincias y relaciones, Cantones o Parroquias, según los datos que busca.", NombreObjetivo: "Provincias y relaciones"),
            new("Verifique antes de guardar cambios",
                "Si necesita modificar el catálogo, pulse Registrar elemento y revise el tipo de elemento y su relación territorial en el formulario antes de confirmar.", Ancla: "BotonRegistrarElementoTerritorial")
        ]),

        [typeof(PantallaTiposTransaccionViewModel)] = new("Consultar y configurar tipos de transacción", "sistema catálogo transacción efectivo módulo naturaleza doble firma",
        [
            new("Filtre el catálogo",
                "Ingrese el código de transacción si lo conoce y decida si necesita Mostrar solo tipos permitidos. Pulse Consultar catálogo.", Ancla: "SoloTiposPermitidos"),
            new("Revise las características del tipo",
                "Compare el módulo, la naturaleza y las columnas de efectivo y doble firma de la fila que necesita revisar.", Ancla: "TablaTiposTransaccion"),
            new("Compruebe la configuración propuesta",
                "Si necesita cambiar ese tipo, abra Configurar tipo de transacción en la fila correcta y revise todos los campos antes de confirmar.", Ancla: "TablaTiposTransaccion")
        ]),

        [typeof(PantallaCatalogosExternosViewModel)] = new("Consultar catálogos externos y registrar una referencia", "sistema catálogo ente referencia homologación versión vigencia",
        [
            new("Busque los catálogos del ente",
                "En Filtrar por ente, ingrese el código si lo conoce, o déjelo vacío para consultar todos. Pulse Consultar catálogos.", Ancla: "CodigoEnte"),
            new("Revise versión y vigencia",
                "Compare el ente, el número de catálogo, la versión y la fecha de vigencia en Catálogos registrados antes de elegir la referencia que necesita.", Ancla: "TablaCatalogosExternos"),
            new("Compruebe una nueva referencia",
                "Si va a registrar una tabla, pulse Registrar tabla de referencia, compruebe los datos contra la fuente y revise el resultado después de guardar.", Ancla: "NuevaReferencia")
        ]),

        [typeof(PantallaCargarCatalogoViewModel)] = new("Cargar valores y homologaciones de un catálogo", "sistema catálogo externo ente versión valores homologaciones verificación",
        [
            new("Identifique la fuente",
                "En Datos del catálogo, compare el ente, el número, la versión y la vigencia con la fuente. Revise si la versión existe: la carga puede agregar filas.", Ancla: "EnteCodigo"),
            new("Prepare los valores y las homologaciones",
                "Pegue las filas sin encabezado y separe los campos con tabulaciones. Revise el orden de columnas que indica cada campo y las fechas.", Ancla: "Valores"),
            new("Elija una traducción para verificar",
                "En Verificación previa, indique la lista, el valor interno y la fecha del hecho. Marque la casilla de revisión solamente si comprobó los datos, antes de pulsar Cargar y verificar.", Ancla: "ConfirmarCarga")
        ]),

        [typeof(PantallaConsultarTraduccionViewModel)] = new("Consultar una homologación de códigos", "sistema traducción homologación código interno externo ente fecha",
        [
            new("Indique el código interno",
                "En Datos de la consulta, complete la lista interna, el código interno y la fecha del hecho para la que necesita la traducción.", Ancla: "ValorInterno"),
            new("Acote por ente o catálogo",
                "Si conoce la fuente, agregue el código del ente o el número de catálogo en Filtros opcionales. Pulse Consultar código externo.", Ancla: "CodigoEnte"),
            new("Compare el resultado",
                "En Resultado de la consulta, compruebe el código externo, la descripción y el número de catálogo antes de utilizar la traducción.", Ancla: "CodigoExternoResultado")
        ]),

        [typeof(PantallaListasControlViewModel)] = new("Consultar y registrar versiones de listas de control", "sistema cumplimiento lista control fuente versión",
        [
            new("Revise las listas registradas",
                "Consulte la tabla Listas de control registradas y compare la fuente y la fecha de versión con su respaldo.", Ancla: "TablaListasControl"),
            new("Complete los datos de la versión",
                "En Datos de la versión, ingrese la fuente y la fecha que constan en el documento. Este formulario registra la versión; no descarga la lista ni ejecuta controles.", NombreObjetivo: "Registrar versión"),
            new("Confirme y consulte de nuevo",
                "Si los datos coinciden, pulse Registrar versión y compruebe el mensaje y la fila que corresponde a la nueva versión.", NombreObjetivo: "Registrar versión")
        ]),

        [typeof(PantallaFactoresRiesgoViewModel)] = new("Registrar un factor de riesgo", "sistema riesgo factor dimensión peso millonésimas metodología",
        [
            new("Consulte la metodología registrada",
                "Revise Factores de riesgo registrados para identificar la dimensión y versión que va a usar como referencia.", Ancla: "TablaFactoresRiesgo"),
            new("Complete los datos del factor",
                "Seleccione la dimensión e ingrese la versión de metodología y la descripción. Compruebe que el peso se expresa en millonésimas en el campo.", NombreObjetivo: "Registrar factor"),
            new("Revise y confirme",
                "Compare dimensión, peso y versión con la metodología aprobada antes de pulsar Registrar factor. Compruebe el resultado.", NombreObjetivo: "Registrar factor")
        ]),

        [typeof(PantallaSenalesAlertaViewModel)] = new("Consultar y definir señales de alerta", "sistema cumplimiento señal alerta código tipología definición",
        [
            new("Consulte las señales registradas",
                "Compare el código, la descripción y la tipología en la consulta para verificar si la señal que necesita ya existe.", Ancla: "TablaSenalesAlerta"),
            new("Prepare la definición",
                "En Datos de la señal, complete el código y la descripción y seleccione la tipología. Revise que describa la señal que desea registrar.", NombreObjetivo: "Registrar señal"),
            new("Verifique la definición guardada",
                "Pulse Registrar señal después de comprobar los datos. Esta acción guarda una definición: no genera alertas ni revisa personas.", NombreObjetivo: "Registrar señal")
        ]),

        [typeof(PantallaParametrosInstitucionalesViewModel)] = new("Consultar y versionar parámetros institucionales", "sistema parámetro institucional vigencia código unidad",
        [
            new("Filtre por código si lo necesita",
                "Al abrir la pantalla se muestran las versiones registradas. Use la barra de búsqueda para acotar por código de parámetro.", Ancla: "FiltrosParametrosInstitucionales"),
            new("Revise valor y vigencia",
                "Compare valor, unidad y rango de fechas desde y hasta antes de registrar un cambio.", Ancla: "TablaParametrosInstitucionalesVersionados"),
            new("Registre una nueva versión",
                "Pulse Nuevo parámetro, complete los campos obligatorios y confirme el guardado en el formulario.", NombreObjetivo: "Nuevo parámetro")
        ]),

        [typeof(PantallaParametrosNormativosViewModel)] = new("Consultar y versionar parámetros normativos", "sistema parámetro normativo vigencia artículo",
        [
            new("Ajuste la fecha de consulta",
                "Al ingresar se listan los parámetros vigentes. Cambie el código o la fecha de consulta y use Actualizar datos en la cabecera.", Ancla: "FechaConsultaParametrosNormativos"),
            new("Verifique el respaldo normativo",
                "Antes de versionar un parámetro, compruebe que la unidad, el valor y el artículo de respaldo coincidan con la norma.", Ancla: "TablaParametrosNormativos", NombreObjetivo: "Actualizar datos"),
            new("Guarde la nueva vigencia",
                "Pulse Versionar parámetro para abrir el formulario, revise los datos y confirme la operación.", NombreObjetivo: "Versionar parámetro")
        ]),

        [typeof(PantallaTasasAlivioRequisitosViewModel)] = new("Configurar tasas máximas, alivio y requisitos", "sistema tasa máxima alivio requisito cargo segmento norma",
        [
            new("Seleccione el bloque a configurar",
                "Elija entre tasa efectiva máxima por segmento, medida de alivio financiero o requisito de cargo.", NombreObjetivo: "Tasas máximas"),
            new("Busque la norma de respaldo",
                "Si necesita actualizar las referencias, pulse Recargar catálogos. En el formulario que corresponda, busque la norma de respaldo escribiendo parte de su número o título.", Ancla: "BotonRecargarCatalogosTasas"),
            new("Compruebe fechas y confirme",
                "Abra Fijar tasa máxima, Registrar medida de alivio o Versionar requisito, según corresponda. Verifique los datos y las vigencias en el formulario antes de confirmar.", Ancla: "BotonFijarTasaMaxima")
        ]),

        [typeof(PantallaCalendarioFeriadosViewModel)] = new("Administrar el calendario de feriados", "sistema feriado calendario hábil vigencia",
        [
            new("Consulte los feriados vigentes",
                "Al abrir se carga el calendario activo. Filtre por año, fecha de referencia o solo vigentes si requiere acotar.", NombreObjetivo: "Fecha referencia"),
            new("Agregue un nuevo feriado",
                "Pulse Agregar feriado para abrir el formulario de alta, complete fecha, nombre, ámbito y vigencia.", NombreObjetivo: "Agregar feriado"),
            new("Edite o dé de baja desde la tabla",
                "Use los iconos de la columna Acciones en cada fila para editar un feriado o programar su baja con la fila precargada.", Ancla: "TablaFeriadosCalendario", NombreObjetivo: "Actualizar datos")
        ]),

        [typeof(PantallaPoliticasRiesgoViewModel)] = new("Consultar y revisar políticas de riesgo y cumplimiento", "sistema riesgo provisión bandas reglas matriz segmento",
        [
            new("Defina los filtros de la consulta",
                "Seleccione Tipo de activo y, si corresponde, segmento, matriz o grupo de caja. Revise la fecha de referencia y la opción Solo vigentes.", NombreObjetivo: "Tipo de activo"),
            new("Compare las reglas que encontró",
                "Use Actualizar datos y revise las pestañas Bandas de calificación, Políticas de provisión y Reglas de cumplimiento.", Ancla: "TablaBandasCalificacion", NombreObjetivo: "Bandas de calificación"),
            new("Revise la política antes de guardarla",
                "Si va a registrar cambios, abra Nueva política / regla y compruebe el alcance y la vigencia antes de guardar.", Ancla: "BotonNuevaPoliticaRiesgo")
        ]),

        [typeof(PantallaNormasYAlertasViewModel)] = new("Consultar normas y dar seguimiento a alertas", "sistema cumplimiento norma artículo obligación alerta derogación",
        [
            new("Consulte normas y obligaciones",
                "En Normas y artículos, filtre por ente o norma y revise la fecha de referencia. Pulse Consultar normas y compruebe los artículos y las obligaciones de reporte.", Ancla: "BotonConsultarNormas", NombreObjetivo: "Normas y artículos"),
            new("Compruebe el artículo y el respaldo",
                "Para un cambio, abra Registrar norma o consulte los artículos de la fila con Ver artículos y obligaciones. Compare la fecha y el registro con el respaldo antes de confirmar cualquier modificación autorizada.", Ancla: "BotonRegistrarNorma"),
            new("Verifique la gestión de una alerta",
                "En Alertas de cumplimiento, filtre por estado o responsable, y seleccione la alerta. Revise evidencia y acción correctiva; documente la justificación antes de confirmar un cierre.", Ancla: "BotonConsultarAlertasCumplimiento", NombreObjetivo: "Alertas de cumplimiento")
        ]),

        [typeof(PantallaSelladoYMigracionBaseViewModel)] = new("Sellar la bitácora y migrar el esquema", "sistema administración bitácora sellado hash migración esquema respaldo",
        [
            new("Revise los sellos existentes",
                "Al abrir la pantalla se cargan los sellos de bitácora disponibles. Filtre por fecha o pulse el icono de detalle para consultar el hash raíz.", Ancla: "FiltroFechaSellos"),
            new("Emita un nuevo sello desde el botón principal",
                "Pulse Emitir sello para abrir el formulario flotante, indique fecha o rango de eventos opcional y elija la política de retención.", NombreObjetivo: "Emitir sello"),
            new("Verifique el respaldo antes de migrar",
                "En la tarjeta de migración, ingrese la versión objetivo únicamente después de contar con un respaldo cifrado verificado.", Ancla: "VersionObjetivoMigracion")
        ]),

        [typeof(PantallaProcesosFinancierosViewModel)] = new("Ejecutar procesos financieros por lote", "sistema administración devengo capitalización intereses mora débitos",
        [
            new("Elija el proceso y la fecha de corte",
                "Complete la fecha requerida en la tarjeta de devengo diario, capitalización mensual o generación de mora y débitos.", NombreObjetivo: "Fecha de devengo"),
            new("Confirme el efecto antes de ejecutar",
                "Revise el resumen en el diálogo de confirmación antes de autorizar cambios sobre saldos o cuotas vencidas.", Ancla: "BotonEjecutarDevengoDiario"),
            new("Verifique el resultado en la sesión",
                "Compruebe las cifras registradas en la tabla de ejecuciones de esta sesión antes de lanzar otro proceso.", Ancla: "TablaEjecucionesProcesosFinancieros")
        ]),

        [typeof(PantallaCuentasGrupoYCumplimientoViewModel)] = new("Evaluar cuentas, grupo normativo y reglas", "sistema administración cuentas inactivas reclasificación grupo cumplimiento alertas",
        [
            new("Defina la fecha de corte del proceso",
                "Use la tarjeta de cuentas inactivas, reclasificación de grupo o evaluación de reglas según la operación requerida.", Ancla: "BotonMarcarCuentasInactivas"),
            new("Seleccione el responsable cuando evalúe reglas",
                "Elija el momento y, si corresponde, busque al responsable de la alerta y registre los valores medidos antes de ejecutar.", Ancla: "BotonEvaluarReglasCumplimiento"),
            new("Revise evaluaciones y ejecuciones recientes",
                "Consulte el detalle en la tabla de evaluaciones y el resumen en las ejecuciones registradas en esta sesión.", Ancla: "TablaEvaluacionesCumplimiento")
        ]),

        [typeof(PantallaNormativaViewModel)] = new("Consultar y gestionar productos de ahorro", "administración producto ahorro tasa saldo mínimo vigencia",
        [
            new("Consulte los productos",
                "Use Solo activos si necesita acotar la consulta y pulse Consultar productos. Revise el estado, la apertura, el saldo mínimo y la vigencia de la tasa.", Ancla: "SoloActivos", NombreObjetivo: "Actualizar datos"),
            new("Compare los datos antes de crear",
                "Para configurar otro producto, pulse Nuevo producto de ahorro y revise los importes y condiciones que permite el formulario antes de guardar.", Ancla: "NuevoProductoAhorro"),
            new("Seleccione la acción en la fila correcta",
                "Compruebe el producto y su estado antes de usar Activar, Suspender, Fijar tasa o Retirar. Revise el resumen de la acción antes de confirmar.", Ancla: "TablaProductosAhorro", NombreObjetivo: "Actualizar datos")
        ]),

        [typeof(PantallaProductosCreditoViewModel)] = new("Consultar productos de crédito y su ciclo de vida", "administración producto crédito catálogo evaluación riesgo activación suspensión retiro",
        [
            new("Consulte el producto",
                "Busque por código, nombre o método y use Solo activos si corresponde. Verifique el estado del producto antes de abrir Definir producto para un registro nuevo.", Ancla: "FiltroProductosCredito"),
            new("Revise la evaluación de riesgo",
                "En la evaluación de riesgo del formulario, compruebe la fecha, el nivel de riesgo y los controles propuestos contra el respaldo disponible.", NombreObjetivo: "Definir producto de crédito"),
            new("Verifique la decisión y la resolución",
                "Abra la acción de activar, suspender o retirar en la fila correcta. Compruebe el producto, la resolución aprobatoria cuando aplique y la vigencia antes de confirmar.", Ancla: "TablaProductosCredito", NombreObjetivo: "Actualizar datos")
        ]),

        [typeof(PantallaCanalesPagoViewModel)] = new("Configurar canales y revisar descuentos por nómina", "administración producto crédito canal pago imputación descuento nómina cédula RUC",
        [
            new("Consulte los canales",
                "En Consultar canales de pago, revise los registros de Canales configurados antes de preparar un cambio.", Ancla: "TablaCanalesPago", NombreObjetivo: "Actualizar datos"),
            new("Seleccione el producto y la resolución",
                "Abra Configurar canal de pago y use los selectores del producto y de la resolución. Revise el orden de imputación antes de pulsar Guardar configuración.", NombreObjetivo: "Configurar canal de pago"),
            new("Compruebe una validación de descuento",
                "Abra Validar rol de pagos y busque al socio por cédula o RUC. Verifique el respaldo de autorización, la remuneración y el importe antes de pulsar Validar descuento.", Ancla: "BotonValidarDescuentoNomina")
        ]),

        [typeof(PantallaManualCreditoViewModel)] = new("Consultar y versionar el manual de crédito", "administración crédito manual versión requisitos niveles aprobación vigencia",
        [
            new("Busque el manual aplicable",
                "En Consultar manual de crédito, ingrese una fecha de referencia para recuperar la versión que corresponde. Compruebe que la fecha coincide con la consulta.", Ancla: "FiltroFechaManualCredito"),
            new("Revise la versión encontrada",
                "Compare los niveles de aprobación, los requisitos documentales y el historial de versiones. Compruebe la fecha de la versión consultada.", Ancla: "TablaNivelesManualCredito", NombreObjetivo: "Versión vigente"),
            new("Verifique antes de versionar",
                "Si necesita incorporar una versión, pulse Versionar manual y compare su vigencia y los cambios con el documento de respaldo antes de confirmar.", NombreObjetivo: "Versionar manual de crédito")
        ])
    };
}
