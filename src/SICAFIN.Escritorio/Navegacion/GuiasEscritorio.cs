using SICAFIN.Escritorio.Pantallas;

namespace SICAFIN.Escritorio.Navegacion;

internal sealed record PasoGuia(string Titulo, string Explicacion);

internal sealed record GuiaEscritorio(string Titulo, string Temas, IReadOnlyList<PasoGuia> Pasos);

internal static class GuiasEscritorio
{
    private static readonly Dictionary<Type, GuiaEscritorio> PorPantalla = new()
    {
        [typeof(PantallaCajasViewModel)] = new("Configurar una caja", "cajas fondos oficina límite efectivo",
        [
            new("Verifique la oficina institucional",
                "En Cajas y fondos, confirme la oficina institucional antes de crear un registro. Si no aparece, revise primero la configuración de la institución y sus oficinas."),
            new("Abra Nueva caja",
                "En la cabecera de Cajas y fondos, elija Nueva caja. Este formulario registra una caja o un fondo; no abre un turno de ventanilla."),
            new("Complete el tipo y el límite",
                "Seleccione el tipo de caja e ingrese el límite de efectivo en USD. Revise los datos antes de usar el botón de guardar; el asistente no guarda por usted."),
            new("Compruebe el resultado",
                "Revise el mensaje de confirmación y use Consultar cajas para comprobar que el registro aparezca en el listado.")
        ]),
        [typeof(PantallaSociosViewModel)] = new("Consultar el padrón y gestionar contactos", "socios ficha identificación persona padrón contacto",
        [
            new("Elija la consulta correcta",
                "Use Padrón de socios para consultar el listado o Ficha y contactos para buscar una persona por su identificación. Use la pestaña disponible para su sesión."),
            new("Consulte el padrón",
                "Pulse Consultar padrón. Revise el número de socio, el cantón, el celular y el estado cuando estén disponibles. Use Anterior o Siguiente para recorrer las páginas."),
            new("Busque una persona",
                "En Ficha y contactos, seleccione el tipo de identificación, ingrese el número y pulse Buscar. Verifique que la ficha sea la que necesita."),
            new("Revise los contactos",
                "Seleccione un contacto y pulse el lápiz para corregirlo o el signo más para agregar otro. Registrar persona crea una ficha; no admite a la persona como socia.")
        ]),
        [typeof(PantallaTurnosCajaViewModel)] = new("Abrir turno y realizar el arqueo", "ventanilla cajero arqueo saldo inicial cierre conteo turno",
        [
            new("Identifique la caja",
                "En Apertura de turno, use Cargar cajas y seleccione la caja de su puesto. Verifique el identificador antes de continuar."),
            new("Declare el saldo inicial",
                "Revise el saldo inicial declarado en USD antes de pulsar Abrir turno. Compruebe el resultado; registrar una caja en Administración no abre un turno."),
            new("Revise el conteo",
                "En Conteo y cierre de caja, compruebe el turno. Si es el de esta sesión, puede usar Precargar turno de sesión. Ingrese el conteo y pulse Calcular arqueo."),
            new("Compruebe el cierre",
                "Revise las diferencias y complete la justificación, el testigo o el acta cuando corresponda. Verifique el resultado después de Cerrar turno con arqueo.")
        ]),
        [typeof(PantallaCobrosVentanillaViewModel)] = new("Cobrar una cuota o un cargo", "ventanilla cobro cuota crédito cargo socio turno",
        [
            new("Identifique el tipo de cobro",
                "Seleccione Cuotas de crédito o Cargos del socio según lo que va a cobrar y la pestaña disponible para su sesión."),
            new("Seleccione el pendiente correcto",
                "Consulte las cuotas pendientes o los cargos del socio. Compare el registro seleccionado con el documento de la operación."),
            new("Revise el monto y el turno",
                "Verifique el importe, el turno abierto y el documento de soporte. Use Precargar turno solo si corresponde al turno de esta sesión."),
            new("Verifique antes de registrar",
                "Complete la referencia de doble firma si corresponde. Use Cobrar cuota o Cobrar cargo solo después de revisar los datos, y compruebe el resultado.")
        ]),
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
        [typeof(PantallaCierresContablesViewModel)] = new("Revisar un cierre contable", "contabilidad período ejercicio cierre mensual anual propuesta",
        [
            new("Identifique el tipo de cierre",
                "Distinga Cierre de período del Cierre de ejercicio. Use únicamente la pestaña que corresponda y esté habilitada para su sesión."),
            new("Verifique el identificador",
                "Para el cierre mensual, compruebe el identificador del período y revise el directorio de respaldo si corresponde. Para el anual, compruebe el identificador del ejercicio."),
            new("Revise antes de confirmar",
                "En Cierre de ejercicio, use Consultar propuesta y revise el resultado antes de que la persona autorizada decida si corresponde aprobar. No confunda la consulta con la aprobación."),
            new("Compruebe el resultado del cierre",
                "Si está autorizado y corresponde ejecutar el cierre, revise después el mensaje de resultado. La guía no confirma el cierre ni aprueba la propuesta.")
        ])
    };

    internal static GuiaEscritorio? Para(IPantalla? pantalla) =>
        pantalla is null ? null : PorPantalla.GetValueOrDefault(pantalla.GetType());
}
