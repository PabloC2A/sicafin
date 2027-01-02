using SICAFIN.Escritorio.Pantallas;

namespace SICAFIN.Escritorio.Navegacion;

internal static partial class GuiasEscritorio
{
    private static Dictionary<Type, GuiaEscritorio> CrearContabilidad() => new()
    {
        [typeof(PantallaContabilidadViewModel)] = new("Revisar el plan de cuentas", "contabilidad catálogo matriz cuenta padre conceptos nómina importación CSV",
        [
            new("Consulte el plan de cuentas",
                "En Plan de cuentas, busque por código o nombre y ajuste Solo vigentes o Solo movimiento. Compruebe la cuenta padre antes de usar una fila como padre. Si va a crear o actualizar una cuenta, revise la ficha antes de guardar y vuelva a consultar el listado.", Ancla: "FiltrosPlanCuentas", NombreObjetivo: "Plan de cuentas"),
            new("Revise la matriz contable",
                "En Matriz contable, filtre por módulo o busque por tipo, cuenta o componente. Compare las cuentas del debe y del haber de la regla vigente antes de modificarla.", Ancla: "FiltrosMatrizContable", NombreObjetivo: "Matriz contable"),
            new("Revise los conceptos de nómina",
                "En Conceptos de nómina, compruebe el código, el nombre, la forma de cálculo y las cuentas del debe y del haber antes de guardar el concepto.", Ancla: "EtiquetaNominaCodigo", NombreObjetivo: "Conceptos de nómina"),
            new("Prepare la importación del plan",
                "En Importar plan de cuentas, descargue la plantilla y elija el CSV. Adjunte la resolución cuando el lote incluya cuentas que usa la caja. Revise los errores por fila después de importar y consulte el plan para comprobar el resultado.", Ancla: "AccionesArchivoPlan", NombreObjetivo: "Importar plan de cuentas")
        ]),

        [typeof(PantallaAsientosContablesViewModel)] = new("Registrar y revisar un asiento", "contabilidad debe haber diario glosa",
        [
            new("Prepare el encabezado",
                "Si tiene permiso, abra Nuevo asiento manual y revise la fecha contable, el tipo de asiento y la glosa descriptiva.", NombreObjetivo: "Nuevo asiento manual"),
            new("Agregue los movimientos",
                "Seleccione la cuenta de cada línea, ingrese el importe en Debe o Haber según corresponda y use Agregar línea. Revise las cuentas y los valores en la tabla.", NombreObjetivo: "Nuevo asiento manual"),
            new("Compare los totales",
                "Compare el total del Debe con el total del Haber. Si difieren, revise las líneas antes de pulsar Registrar asiento manual.", NombreObjetivo: "Nuevo asiento manual"),
            new("Separe el registro de la revisión",
                "Revise el resultado y busque el asiento por número o glosa. Si corresponde aprobarlo o rechazarlo, la persona autorizada usa la acción de la fila y verifica el asiento antes de decidir.", Ancla: "TablaAsientosContables", NombreObjetivo: "Buscar asientos por número o glosa")
        ]),

        [typeof(PantallaCuadreAuxiliaresViewModel)] = new("Comparar auxiliares con el libro mayor", "contabilidad cuadre auxiliares diferencia mayor fecha corte período",
        [
            new("Defina el corte",
                "En Parámetros de cuadre, ingrese la fecha de corte y compruebe si la sesión ya vincula un período contable.", Ancla: "EtiquetaFechaCuadre"),
            new("Ejecute la consulta de cuadre",
                "Pulse Ejecutar cuadre y espere los resultados. Si cambió el corte, use Limpiar y repita la consulta con los parámetros correctos.", Ancla: "BotonEjecutarCuadre"),
            new("Revise las partidas y sus diferencias",
                "Compare Saldo auxiliar con Saldo mayor por cuenta. Si encuentra una diferencia, anote el corte y la partida que necesita investigar antes de evaluar un ajuste por separado.", Ancla: "TablaCuadreAuxiliares", NombreObjetivo: "Buscar partidas del cuadre")
        ]),

        [typeof(PantallaCierresContablesViewModel)] = new("Revisar un cierre contable", "contabilidad período ejercicio cierre mensual anual propuesta",
        [
            new("Identifique el tipo de cierre",
                "Distinga Cierre de período del Cierre de ejercicio. Use únicamente la pestaña que corresponda y esté habilitada para su sesión.", Ancla: "PestanaCierrePeriodo", NombreObjetivo: "Cierre de ejercicio"),
            new("Verifique el período o ejercicio",
                "Para el cierre mensual, revise el período que se muestra y tenga presente que el servidor configura el directorio de respaldo. Para el anual, compruebe el ejercicio que figura en Cierre de ejercicio.", Ancla: "EtiquetaPeriodoMensualCierre", NombreObjetivo: "Cierre de ejercicio"),
            new("Revise antes de confirmar",
                "Si su sesión permite el cierre anual, use Consultar propuesta y revise el resultado antes de que la persona autorizada decida si corresponde aprobar. No confunda la consulta con la aprobación.", Ancla: "BotonConsultarPropuestaCierre", NombreObjetivo: "Cierre de ejercicio"),
            new("Compruebe el resultado del cierre",
                "Si está autorizado y corresponde ejecutar el cierre, revise después el mensaje de resultado. La guía no confirma el cierre ni aprueba la propuesta.", Ancla: "TablaCierresSesion", NombreObjetivo: "Cierre de ejercicio")
        ]),

        [typeof(PantallaNominaViewModel)] = new("Liquidar y revisar el rol de pagos", "contabilidad nómina rol pagos ajuste liquidación doble firma",
        [
            new("Compruebe el período",
                "Abra Liquidar rol de pagos y compruebe el período contable que muestra el formulario.", NombreObjetivo: "Liquidar rol de pagos"),
            new("Prepare los ajustes",
                "Si necesita ajustar un concepto, revise el empleado, el concepto y el valor en USD antes de pulsar Agregar ajuste. Revise la lista antes de liquidar.", NombreObjetivo: "Liquidar rol de pagos"),
            new("Separe la liquidación de la aprobación",
                "Compare los conceptos y valores en Detalle del rol liquidado. Para aprobar un rol ya liquidado, verifique el registro, el respaldo y la doble firma cuando corresponda antes de confirmar.", Ancla: "EncabezadoDetalleRol")
        ]),

        [typeof(PantallaPresupuestoViewModel)] = new("Consultar ejecución y registrar presupuesto", "contabilidad presupuesto ejecución ejercicio mes reforma partida resolución",
        [
            new("Consulte la ejecución",
                "Compruebe el ejercicio que se muestra y, si necesita acotar la consulta, elija el mes o la cuenta contable. Pulse Consultar ejecución y compare los valores presupuestados con los ejecutados.", Ancla: "BotonConsultarEjecucion"),
            new("Prepare las partidas",
                "Abra Registrar presupuesto y seleccione la resolución de aprobación y la cuenta de cada partida. Revise el mes y el valor antes de pulsar Agregar partida.", NombreObjetivo: "Registrar presupuesto"),
            new("Separe el registro de la reforma",
                "Verifique las partidas antes de registrar el presupuesto. Para reformar una partida, use Reformar partida presupuestaria en la fila correspondiente, revise la cuenta y la resolución de reforma y documente el nuevo valor y el motivo antes de confirmar.", Ancla: "EncabezadoPartidasEjecucion")
        ]),

        [typeof(PantallaNotasDebitoCreditoViewModel)] = new("Registrar una nota de débito o crédito", "contabilidad nota débito crédito ahorro cuenta doble firma",
        [
            new("Identifique la cuenta de ahorro",
                "Abra Registrar nota y compruebe la cuenta de ahorro vinculada o ingrese su número. Compárelo con el documento de soporte.", Ancla: "BotonRegistrarNota"),
            new("Seleccione el tipo y el monto",
                "En el formulario, compruebe si corresponde débito o crédito, revise el monto y documente el respaldo y el motivo. Verifique la solicitud de doble firma si corresponde.", Ancla: "BotonRegistrarNota"),
            new("Revise el comprobante",
                "Pulse Registrar nota después de revisar la cuenta y los datos. En Notas registradas en esta sesión, compruebe el comprobante, el asiento y el saldo.", Ancla: "TablaNotasRegistradas", NombreObjetivo: "Buscar notas registradas en la sesión")
        ]),

        [typeof(PantallaEntidadesYCuentasViewModel)] = new("Gestionar entidades y cuentas institucionales", "tesorería banco entidad SFN RUC cuenta institucional firmas",
        [
            new("Busque la entidad",
                "En Entidades del SFN, busque a la persona jurídica por RUC o cédula. Revise el tipo y código antes de guardar; si va a actualizar una entidad, compruebe la fila seleccionada.", NombreObjetivo: "Código, nombre o identificación exacta"),
            new("Prepare la cuenta institucional",
                "En Cuentas institucionales, seleccione la entidad y la cuenta contable vinculada. Revise el número y tipo de cuenta y las firmas autorizadas.", Ancla: "GuiaRegistrarCuentaInstitucional", NombreObjetivo: "Pestaña Cuentas institucionales"),
            new("Verifique el registro guardado",
                "Después de confirmar el registro, revise la fila de la cuenta en Cuentas registradas en esta sesión y compruebe que corresponde a la entidad esperada.", Ancla: "GuiaListadoCuentasInstitucionales", NombreObjetivo: "Pestaña Cuentas institucionales")
        ]),

        [typeof(PantallaConciliacionBancariaViewModel)] = new("Registrar extractos y conciliar cuentas bancarias", "tesorería cuenta institucional banco extracto conciliación referencia mensual",
        [
            new("Identifique la cuenta y el extracto",
                "En Movimientos bancarios, seleccione la cuenta institucional. Revise el tipo, la fecha, el valor y la referencia de cada movimiento antes de pulsar Agregar movimiento.", Ancla: "GuiaCuentaExtractoBancario", NombreObjetivo: "Movimientos bancarios"),
            new("Revise el lote antes de registrar",
                "Compare Movimientos preparados para registrar con el extracto. Quite o corrija cualquier partida incorrecta antes de pulsar Registrar lote de movimientos.", Ancla: "TablaLoteBancario", NombreObjetivo: "Movimientos bancarios"),
            new("Compruebe el período y el saldo",
                "En Conciliación bancaria, seleccione la cuenta, ingrese el período y el saldo del estado de cuenta. Tras confirmar, revise el Resultado de la conciliación y las partidas que requieren seguimiento.", Ancla: "GuiaPeriodoConciliacionBancaria", NombreObjetivo: "Conciliación bancaria")
        ]),

        [typeof(PantallaInversionesViewModel)] = new("Registrar y consultar una inversión", "tesorería inversión cronograma rendimiento fechas entidad",
        [
            new("Abra el formulario de inversión",
                "Pulse Registrar inversión, seleccione la entidad del SFN y la cuenta contable y revise el monto, la tasa, el plazo y la periodicidad.", Ancla: "GuiaRegistrarInversion"),
            new("Verifique antes de confirmar",
                "Compare los datos con el respaldo de la inversión. Después de guardar, compruebe el resultado antes de usar Precargar desde sesión.", Ancla: "GuiaPrecargarInversion"),
            new("Revise el cronograma",
                "En Consultar inversión, recupere la inversión correcta. Compare las fechas de pago y el rendimiento estimado en Cronograma de rendimientos.", Ancla: "ResultadoInversion")
        ]),

        [typeof(PantallaOrdenesTesoreriaViewModel)] = new("Registrar órdenes de ingreso y pago", "tesorería ventanilla orden ingreso pago beneficiario proveedor turno cédula RUC",
        [
            new("Elija el tipo de orden",
                "Abra Orden de pago u Orden de ingreso. Seleccione el turno y compruebe el monto y el concepto de la operación.", Ancla: "GuiaPestanaOrdenPago", NombreObjetivo: "Orden de ingreso"),
            new("Identifique a la contraparte",
                "Busque por cédula o RUC a la persona beneficiaria o a quien realiza la entrega cuando corresponda. Si usa Precargar desde sesión, confirme los datos vinculados.", Ancla: "GuiaBeneficiarioOrdenPago", NombreObjetivo: "Orden de ingreso"),
            new("Revise el respaldo antes de confirmar",
                "Compruebe el documento de soporte y las secciones de doble firma o licitud que correspondan. Pulse Registrar orden de pago o Registrar orden de ingreso solo después de revisar lo que ingresó.", Ancla: "GuiaRespaldoOrdenPago", NombreObjetivo: "Orden de ingreso")
        ]),

        [typeof(PantallaCalificacionYProvisionesViewModel)] = new("Revisar calificación, provisiones e informes", "riesgo cartera provisión otros activos calificación informe resolución",
        [
            new("Compruebe la fecha de corte",
                "En Calificar cartera, revise la fecha y la glosa antes de ejecutar. Compare las cifras y provisiones que muestra el resultado por categoría.", Ancla: "GuiaFechaCorteCartera", NombreObjetivo: "Calificar cartera"),
            new("Identifique otros activos",
                "En Otros activos, seleccione el tipo de activo y la cuenta contable. Revise el saldo, los días de mora y el fundamento ingresado antes de pulsar Calificar otro activo.", Ancla: "GuiaTipoOtroActivo", NombreObjetivo: "Otros activos"),
            new("Separe elaboración, aprobación y presentación",
                "En Informes, revise el ajuste y los renglones antes de elaborar o consultar. Verifique el representante, las resoluciones y el respaldo antes de que la persona autorizada decida el siguiente paso.", Ancla: "GuiaAjusteInformeCalificacion", NombreObjetivo: "Informes")
        ]),

        [typeof(PantallaCastigoCreditoViewModel)] = new("Revisar y registrar el castigo de un crédito", "riesgo cartera crédito castigo resolución aprobada incobrabilidad doble firma",
        [
            new("Verifique el crédito seleccionado",
                "Use Precargar desde sesión si el crédito ya está vinculado. Compare el registro con el expediente: esta pantalla no lista los créditos elegibles.", Ancla: "GuiaCreditoParaCastigo"),
            new("Revise la resolución y el respaldo",
                "Seleccione la Resolución aprobada y compruebe que corresponde al crédito. Revise la solicitud de doble firma y el documento de soporte si aplican.", Ancla: "GuiaResolucionCastigoCredito"),
            new("Confirme solo tras revisar los datos",
                "Compruebe el crédito, la resolución y la glosa antes de que la persona autorizada pulse Castigar crédito. Revise luego el mensaje del registro.", Ancla: "GuiaRegistrarCastigoCredito")
        ]),

        [typeof(PantallaReportesContablesViewModel)] = new("Consultar reportes contables", "contabilidad balance mayor comprobación PDF Excel",
        [
            new("Seleccione el reporte",
                "En Reportes básicos, elija el tipo de reporte que necesita. Use Otros reportes o Vista previa cuando esa sea la opción habilitada para su consulta.", Ancla: "EtiquetaTipoBasico", NombreObjetivo: "Reportes básicos"),
            new("Defina las fechas",
                "Revise la fecha de corte y, cuando corresponda, complete la fecha desde. Si cambia cualquiera de las fechas, vuelva a consultar antes de exportar.", Ancla: "EtiquetaFechaCorteBasico", NombreObjetivo: "Reportes básicos"),
            new("Revise la consulta",
                "Pulse Consultar o Vista previa, según la pestaña. Compruebe que el reporte y sus fechas correspondan a lo que necesita.", Ancla: "GuiaConsultarReporteBasico", NombreObjetivo: "Reportes básicos"),
            new("Exporte el resultado disponible",
                "Use Exportar PDF o Exportar Excel cuando la consulta esté lista. Verifique el archivo antes de compartirlo.", Ancla: "GuiaAccionesReporteBasico", NombreObjetivo: "Reportes básicos")
        ]),

        [typeof(PantallaEstadosFinancierosViewModel)] = new("Emitir, firmar o reemplazar estados financieros", "reportes estados financieros período emisión firmas dignatario contabilidad",
        [
            new("Seleccione el período y el reporte",
                "En Emisión, seleccione el período contable y el tipo de estado, o revise si necesita emitir el juego completo. Compruebe el adjunto cuando corresponda.", Ancla: "GuiaEmitirEstadoFinanciero"),
            new("Compruebe lo que se emitió",
                "Revise el tipo, fecha de corte, versión y estado del reporte. Seleccione la fila correcta para cargarla en Firmas y reemplazo.", Ancla: "GuiaHistorialEmisiones"),
            new("Distinga firmar de reemplazar",
                "Para firmar, verifique el reporte y seleccione el representante. Para reemplazar, compare también la emisión anterior antes de confirmar la acción autorizada.", Ancla: "GuiaAccionesEmisionesFinancieras", NombreObjetivo: "Buscar emisiones")
        ]),

        [typeof(PantallaEstructurasReporteViewModel)] = new("Preparar estructuras y registrar su envío manual", "reportes estructura catálogo regulador archivo cuadre envío manual acuse",
        [
            new("Consulte la estructura aplicable",
                "En Catálogo de estructuras, seleccione la fecha de referencia y revise código, versión y formato. Si configura una estructura, compruebe sus campos y reglas antes de guardar.", Ancla: "EtiquetaFechaReferencia", NombreObjetivo: "Catálogo de estructuras"),
            new("Prepare y revise el archivo",
                "En Preparar y enviar, seleccione el período, el código de estructura y la emisión anterior si corresponde. Pulse Preparar estructura y revise las reglas de cuadre antes de guardar el archivo.", Ancla: "GuiaPrepararEstructuraReporte", NombreObjetivo: "Preparar y enviar"),
            new("Registre envío y acuse por separado",
                "Seleccione el Reporte emitido y compruebe la fecha, el número de acuse y el archivo. Use Registrar envío manual o Registrar acuse después del trámite externo; estos botones no envían el archivo.", Ancla: "GuiaEnvioManualYAcuse", NombreObjetivo: "Preparar y enviar")
        ])
    };
}
