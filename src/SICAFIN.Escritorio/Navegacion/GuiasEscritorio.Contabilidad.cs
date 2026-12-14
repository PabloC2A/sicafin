using SICAFIN.Escritorio.Pantallas;

namespace SICAFIN.Escritorio.Navegacion;

internal static partial class GuiasEscritorio
{
    private static Dictionary<Type, GuiaEscritorio> CrearContabilidad() => new()
    {
        [typeof(PantallaContabilidadViewModel)] = new("Revisar el plan de cuentas", "contabilidad catálogo matriz cuenta padre",
        [
            new("Abra el plan de cuentas",
                "Entre a Cuentas contables y seleccione la pestaña Plan de cuentas. La matriz contable y la importación CSV están en pestañas separadas."),
            new("Busque la cuenta",
                "Use la consulta del plan y, si corresponde, los filtros Solo vigentes y Solo movimiento. Si no encuentra una cuenta, revise los filtros antes de crear otra."),
            new("Revise la jerarquía",
                "Compruebe el código, el nombre y la relación con su cuenta padre. Si está preparando una cuenta hija, use Usar como cuenta padre sobre la fila correcta."),
            new("Verifique el resultado",
                "Si su tarea es crear o actualizar una cuenta, revise la ficha antes de Guardar cuenta y vuelva a consultar el listado para verificarla.")
        ]),

        [typeof(PantallaAsientosContablesViewModel)] = new("Registrar y revisar un asiento", "contabilidad debe haber diario glosa",
        [
            new("Prepare el encabezado",
                "En Asiento manual, revise la fecha contable, el tipo de asiento y la glosa descriptiva."),
            new("Agregue los movimientos",
                "Seleccione la cuenta de cada línea, ingrese el importe en Debe o Haber según corresponda y use Agregar línea. Revise las cuentas y los valores en la tabla."),
            new("Compare los totales",
                "Compare el total del Debe con el total del Haber. Si difieren, revise las líneas antes de pulsar Registrar asiento manual."),
            new("Separe el registro de la revisión",
                "Revise el resultado del registro. Si corresponde una aprobación o un rechazo, la persona autorizada usa la pestaña Aprobar / rechazar y verifica el asiento antes de decidir.")
        ]),

        [typeof(PantallaCuadreAuxiliaresViewModel)] = new("Comparar auxiliares con el libro mayor", "contabilidad cuadre auxiliares diferencia mayor fecha corte período",
        [
            new("Defina el corte",
                "En Parámetros de cuadre, ingrese la fecha de corte y seleccione el período contable si lo necesita. Si usa Precargar desde sesión, confirme el período."),
            new("Ejecute la consulta de cuadre",
                "Pulse Ejecutar cuadre y espere los resultados. Si cambió el corte, use Limpiar y repita la consulta con los parámetros correctos."),
            new("Revise las partidas y sus diferencias",
                "Compare Saldo auxiliar con Saldo mayor por cuenta. Si encuentra una diferencia, anote el corte y la partida que necesita investigar antes de evaluar un ajuste por separado.")
        ]),

        [typeof(PantallaCierresContablesViewModel)] = new("Revisar un cierre contable", "contabilidad período ejercicio cierre mensual anual propuesta",
        [
            new("Identifique el tipo de cierre",
                "Distinga Cierre de período del Cierre de ejercicio. Use únicamente la pestaña que corresponda y esté habilitada para su sesión."),
            new("Verifique el período o ejercicio",
                "Para el cierre mensual, seleccione el período y revise el directorio de respaldo si corresponde. Para el anual, confirme el ejercicio seleccionado."),
            new("Revise antes de confirmar",
                "En Cierre de ejercicio, use Consultar propuesta y revise el resultado antes de que la persona autorizada decida si corresponde aprobar. No confunda la consulta con la aprobación."),
            new("Compruebe el resultado del cierre",
                "Si está autorizado y corresponde ejecutar el cierre, revise después el mensaje de resultado. La guía no confirma el cierre ni aprueba la propuesta.")
        ]),

        [typeof(PantallaNominaViewModel)] = new("Liquidar y revisar el rol de pagos", "contabilidad nómina rol pagos ajuste liquidación doble firma",
        [
            new("Compruebe el período",
                "En Liquidar rol de pagos, verifique el período contable. Use Precargar desde sesión solo si corresponde al registro que ya tiene vinculado."),
            new("Prepare los ajustes",
                "Si necesita ajustar un concepto, revise el empleado, el concepto y el valor en USD antes de pulsar Agregar ajuste. Revise la lista antes de liquidar."),
            new("Separe la liquidación de la aprobación",
                "Compare los conceptos y valores en Detalle del rol liquidado. Para aprobar un rol ya liquidado, verifique el registro, el respaldo y la doble firma cuando corresponda antes de confirmar.")
        ]),

        [typeof(PantallaPresupuestoViewModel)] = new("Consultar ejecución y registrar presupuesto", "contabilidad presupuesto ejecución ejercicio mes reforma partida resolución",
        [
            new("Consulte la ejecución",
                "En Ejecución, seleccione el ejercicio y, si necesita acotar la consulta, el mes o la cuenta contable. Pulse Consultar ejecución y compare los valores presupuestados con los ejecutados."),
            new("Prepare las partidas",
                "En Registro y reforma, seleccione la resolución de aprobación y la cuenta de cada partida. Revise el mes y el valor antes de pulsar Agregar partida."),
            new("Separe el registro de la reforma",
                "Verifique las partidas antes de registrar el presupuesto. Para reformar una partida, seleccione su cuenta y la resolución de reforma, compruebe el nuevo valor y documente el motivo antes de confirmar.")
        ]),

        [typeof(PantallaNotasDebitoCreditoViewModel)] = new("Registrar una nota de débito o crédito", "contabilidad nota débito crédito ahorro cuenta doble firma",
        [
            new("Identifique la cuenta de ahorro",
                "Busque la cuenta por su número o use Precargar desde sesión si ya la tiene vinculada. Compare el registro con el documento de soporte."),
            new("Seleccione el tipo y el monto",
                "En Datos de la nota contable, compruebe si corresponde débito o crédito y revise el monto. En Respaldo y motivo, documente el motivo y seleccione la doble firma si corresponde."),
            new("Revise el comprobante",
                "Pulse Registrar nota después de revisar la cuenta y los datos. En Notas registradas en esta sesión, compruebe el comprobante, el asiento y el saldo.")
        ]),

        [typeof(PantallaEntidadesYCuentasViewModel)] = new("Gestionar entidades y cuentas institucionales", "tesorería banco entidad SFN RUC cuenta institucional firmas",
        [
            new("Busque la entidad",
                "En Entidades del SFN, busque a la persona jurídica por RUC o cédula. Revise el tipo y código antes de guardar; si va a actualizar una entidad, compruebe la fila seleccionada."),
            new("Prepare la cuenta institucional",
                "En Cuentas institucionales, seleccione la entidad y la cuenta contable vinculada. Revise el número y tipo de cuenta y las firmas autorizadas."),
            new("Verifique el registro guardado",
                "Después de confirmar el registro, revise la fila de la cuenta en Cuentas registradas en esta sesión y compruebe que corresponde a la entidad esperada.")
        ]),

        [typeof(PantallaConciliacionBancariaViewModel)] = new("Registrar extractos y conciliar cuentas bancarias", "tesorería cuenta institucional banco extracto conciliación referencia mensual",
        [
            new("Identifique la cuenta y el extracto",
                "En Movimientos bancarios, seleccione la cuenta institucional. Revise el tipo, la fecha, el valor y la referencia de cada movimiento antes de pulsar Agregar movimiento."),
            new("Revise el lote antes de registrar",
                "Compare Movimientos preparados para registrar con el extracto. Quite o corrija cualquier partida incorrecta antes de pulsar Registrar lote de movimientos."),
            new("Compruebe el período y el saldo",
                "En Conciliación bancaria, seleccione la cuenta, ingrese el período y el saldo del estado de cuenta. Tras confirmar, revise el Resultado de la conciliación y las partidas que requieren seguimiento.")
        ]),

        [typeof(PantallaInversionesViewModel)] = new("Registrar y consultar una inversión", "tesorería inversión cronograma rendimiento fechas entidad",
        [
            new("Abra el formulario de inversión",
                "Pulse Registrar inversión, seleccione la entidad del SFN y la cuenta contable y revise el monto, la tasa, el plazo y la periodicidad."),
            new("Verifique antes de confirmar",
                "Compare los datos con el respaldo de la inversión. Después de guardar, compruebe el resultado antes de usar Precargar desde sesión."),
            new("Revise el cronograma",
                "En Consultar inversión, recupere la inversión correcta. Compare las fechas de pago y el rendimiento estimado en Cronograma de rendimientos.")
        ]),

        [typeof(PantallaOrdenesTesoreriaViewModel)] = new("Registrar órdenes de ingreso y pago", "tesorería ventanilla orden ingreso pago beneficiario proveedor turno cédula RUC",
        [
            new("Elija el tipo de orden",
                "Abra Orden de pago u Orden de ingreso. Seleccione el turno y compruebe el monto y el concepto de la operación."),
            new("Identifique a la contraparte",
                "Busque por cédula o RUC a la persona beneficiaria o a quien realiza la entrega cuando corresponda. Si usa Precargar desde sesión, confirme los datos vinculados."),
            new("Revise el respaldo antes de confirmar",
                "Compruebe el documento de soporte y las secciones de doble firma o licitud que correspondan. Pulse Registrar orden de pago o Registrar orden de ingreso solo después de revisar lo que ingresó.")
        ]),

        [typeof(PantallaCalificacionYProvisionesViewModel)] = new("Revisar calificación, provisiones e informes", "riesgo cartera provisión otros activos calificación informe resolución",
        [
            new("Compruebe la fecha de corte",
                "En Calificar cartera, revise la fecha y la glosa antes de ejecutar. Compare las cifras y provisiones que muestra el resultado por categoría."),
            new("Identifique otros activos",
                "En Otros activos, seleccione el tipo de activo y la cuenta contable. Revise el saldo, los días de mora y el fundamento ingresado antes de pulsar Calificar otro activo."),
            new("Separe elaboración, aprobación y presentación",
                "En Informes, revise el ajuste y los renglones antes de elaborar o consultar. Verifique el representante, las resoluciones y el respaldo antes de que la persona autorizada decida el siguiente paso.")
        ]),

        [typeof(PantallaCastigoCreditoViewModel)] = new("Revisar y registrar el castigo de un crédito", "riesgo cartera crédito castigo resolución aprobada incobrabilidad doble firma",
        [
            new("Verifique el crédito seleccionado",
                "Use Precargar desde sesión si el crédito ya está vinculado. Compare el registro con el expediente: esta pantalla no lista los créditos elegibles."),
            new("Revise la resolución y el respaldo",
                "Seleccione la Resolución aprobada y compruebe que corresponde al crédito. Revise la solicitud de doble firma y el documento de soporte si aplican."),
            new("Confirme solo tras revisar los datos",
                "Compruebe el crédito, la resolución y la glosa antes de que la persona autorizada pulse Castigar crédito. Revise luego el mensaje del registro.")
        ]),

        [typeof(PantallaReportesContablesViewModel)] = new("Consultar reportes contables", "contabilidad balance mayor comprobación PDF Excel",
        [
            new("Seleccione el reporte",
                "En Reportes básicos, elija el tipo de reporte que necesita. Use Otros reportes o Vista previa cuando esa sea la opción habilitada para su consulta."),
            new("Defina las fechas",
                "Revise la fecha de corte y, cuando corresponda, complete la fecha desde. Si cambia cualquiera de las fechas, vuelva a consultar antes de exportar."),
            new("Revise la consulta",
                "Pulse Consultar o Vista previa, según la pestaña. Compruebe que el reporte y sus fechas correspondan a lo que necesita."),
            new("Exporte el resultado disponible",
                "Use Exportar PDF o Exportar Excel cuando la consulta esté lista. Verifique el archivo antes de compartirlo.")
        ]),

        [typeof(PantallaEstadosFinancierosViewModel)] = new("Emitir, firmar o reemplazar estados financieros", "reportes estados financieros período emisión firmas dignatario contabilidad",
        [
            new("Seleccione el período y el reporte",
                "En Emisión, seleccione el período contable y el tipo de estado, o revise si necesita emitir el juego completo. Compruebe el adjunto cuando corresponda."),
            new("Compruebe lo que se emitió",
                "Revise el tipo, fecha de corte, versión y estado del reporte. Seleccione la fila correcta para cargarla en Firmas y reemplazo."),
            new("Distinga firmar de reemplazar",
                "Para firmar, verifique el reporte y seleccione el representante. Para reemplazar, compare también la emisión anterior antes de confirmar la acción autorizada.")
        ]),

        [typeof(PantallaEstructurasReporteViewModel)] = new("Preparar estructuras y registrar su envío manual", "reportes estructura catálogo regulador archivo cuadre envío manual acuse",
        [
            new("Consulte la estructura aplicable",
                "En Catálogo de estructuras, seleccione la fecha de referencia y revise código, versión y formato. Si configura una estructura, compruebe sus campos y reglas antes de guardar."),
            new("Prepare y revise el archivo",
                "En Preparar y enviar, seleccione el período, el código de estructura y la emisión anterior si corresponde. Pulse Preparar estructura y revise las reglas de cuadre antes de guardar el archivo."),
            new("Registre envío y acuse por separado",
                "Seleccione el Reporte emitido y compruebe la fecha, el número de acuse y el archivo. Use Registrar envío manual o Registrar acuse después del trámite externo; estos botones no envían el archivo.")
        ])
    };
}
