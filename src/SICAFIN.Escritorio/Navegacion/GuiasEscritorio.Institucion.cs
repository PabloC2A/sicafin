using SICAFIN.Escritorio.Pantallas;

namespace SICAFIN.Escritorio.Navegacion;

internal static partial class GuiasEscritorio
{
    private static Dictionary<Type, GuiaEscritorio> CrearInstitucion() => new()
    {
        [typeof(PantallaSociosViewModel)] = new("Consultar el padrón de socios", "socios padrón lista registro persona",
        [
            new("Busque en el padrón", "Escriba un nombre, documento o número de socio. Presione Enter para filtrar o seleccione una sugerencia para abrir la ficha.", Ancla: "GuiaFiltroPadronSocios"),
            new("Ajuste los filtros", "Use el estado del socio y los controles de paginación. Pulse Limpiar para quitar los filtros.", NombreObjetivo: "Estado del socio"),
            new("Registre una persona", "Registrar persona crea una ficha; para admitirla, use Admisión de socio cuando esté habilitada.", Ancla: "BotonNuevaPersona")
        ]),

        [typeof(PantallaFichaSocioViewModel)] = new("Consultar fichas y gestionar contactos", "socios ficha identificación persona cédula RUC contacto",
        [
            new("Busque a la persona", "Ingrese el documento o seleccione el socio sugerido. Verifique que sea la ficha que necesita.", Ancla: "GuiaFiltroFichaSocio"),
            new("Revise los datos personales", "Compruebe la identidad y consulte las direcciones y los vínculos registrados en sus pestañas.", Ancla: "IdentidadFichaSocio"),
            new("Revise los contactos", "Seleccione un contacto para editarlo o agregue uno nuevo. Revise los datos antes de guardar.", Ancla: "GuiaPestanaContactos"),
            new("Abra una operación", "En el menú de la ficha aparecen las acciones autorizadas para la persona seleccionada.", Ancla: "AccionesFicha")
        ]),

        [typeof(PantallaAdmisionSocioViewModel)] = new("Registrar la admisión de un socio", "admisión socio vínculo evidencia",
        [
            new("Seleccione a la persona", "Busque por nombre o número de documento; para una persona sin afiliación, ingrese el documento completo.", Ancla: "GuiaFiltroPersonaAdmision"),
            new("Adjunte el respaldo", "Seleccione el vínculo común y adjunte la solicitud firmada y la evidencia antes de registrar la admisión.", Ancla: "AdjuntosAdmision"),
            new("Verifique el resultado", "Revise el número y el estado del socio en la tarjeta de resultado.", Ancla: "ResultadoAdmision")
        ]),

        [typeof(PantallaBajaSocioViewModel)] = new("Registrar la baja de un socio", "baja retiro exclusión fallecimiento",
        [
            new("Seleccione al socio activo", "Busque al socio o use Dar de baja desde su fila en el padrón; verifique sus datos antes de registrar la salida."),
            new("Documente la salida", "Indique la causa, fecha y motivo. Adjunte el respaldo cuando corresponda."),
            new("Revise el resultado", "Confirme el nuevo estado y si la liquidación quedó pendiente.")
        ]),

        [typeof(PantallaLiquidacionHaberesViewModel)] = new("Liquidar haberes y registrar el pago", "haberes compensación liquidación pago",
        [
            new("Seleccione al socio", "Busque al socio dado de baja y compruebe su identidad.", Ancla: "GuiaFiltroSocioLiquidacion"),
            new("Calcule la liquidación", "Revise los haberes y las compensaciones; si se solicita una firma, espere su aprobación y vuelva a calcular.", Ancla: "GuiaAccionCalcularLiquidacion"),
            new("Registre el pago", "Seleccione el medio de pago y revise el comprobante o el estado de la aprobación.", NombreObjetivo: "Medio de pago")
        ]),

        [typeof(PantallaConsentimientoViewModel)] = new("Consultar y registrar consentimiento de datos", "consentimiento finalidad historial datos personales cédula RUC respaldo",
        [
            new("Identifique a la persona titular",
                "Busque a la persona por cédula, RUC o pasaporte. Compruebe el resultado antes de pulsar Consultar historial.", Ancla: "BuscadorTitular"),
            new("Seleccione la finalidad",
                "En Registrar consentimiento, seleccione la finalidad y compare su estado con el Historial por finalidad.", Ancla: "FinalidadConsentimiento"),
            new("Revise el respaldo y decida",
                "Para otorgar el consentimiento, elija el archivo firmado y seleccione la política de retención. Pulse Otorgar consentimiento o Revocar finalidad solo después de revisar los datos.", Ancla: "GuiaAccionElegirRespaldoConsentimiento")
        ]),

        [typeof(PantallaEmpleadosProveedoresViewModel)] = new("Gestionar roles de empleados y proveedores", "personal empleado proveedor identificación cédula RUC sueldo IESS bienes servicios",
        [
            new("Busque a la persona",
                "En Buscar persona, escriba el nombre o documento. Seleccione una sugerencia o presione Enter para consultar un documento completo. Verifique a la persona antes de registrar el rol.", Ancla: "BuscarPersonaParaRol"),
            new("Complete los datos del rol",
                "Seleccione el Tipo de rol. Revise el cargo y las condiciones del empleado, o el bien o servicio del proveedor, antes de pulsar Registrar rol.", Ancla: "SeleccionarTipoRolOperativo"),
            new("Revise un cambio de estado",
                "En Terminar o cambiar estado del rol, confirme el rol vinculado y la fecha de salida o el nuevo estado, según corresponda. Revise el resultado después de confirmar la acción.", Ancla: "ActualizarEstadoRolOperativo")
        ]),

        [typeof(PantallaAperturaAhorroViewModel)] = new("Abrir una cuenta de ahorro", "apertura cuenta ahorro socio depósito cédula RUC",
        [
            new("Identifique al titular",
                "Pulse Abrir cuenta de ahorro para abrir el formulario. Busque al socio por su cédula o RUC y compruebe su nombre; use Precargar desde sesión si corresponde al socio que ya tiene vinculado.", NombreObjetivo: "Abrir cuenta de ahorro"),
            new("Revise los datos de apertura",
                "En Datos de la apertura, indique el documento de soporte. Si ingresa un depósito inicial, seleccione el turno y compruebe el importe en el Resumen de la apertura antes de confirmar.", NombreObjetivo: "Abrir cuenta de ahorro"),
            new("Compruebe la cuenta",
                "Revise el mensaje y busque el número de cuenta en Cuentas de ahorro.", Ancla: "GuiaEncabezadoCuentasAhorro")
        ]),

        [typeof(PantallaBloqueosCuentaViewModel)] = new("Consultar bloqueos y registrar una medida", "ahorros bloqueo orden oficio retención levantamiento BCE UAFE",
        [
            new("Consulte la cuenta",
                "Busque la cuenta de ahorro por su número. Compare sus datos con los de la orden y revise las filas de Bloqueos consultados.", Ancla: "GuiaFiltroCuentaBloqueos"),
            new("Revise la orden nueva",
                "Si necesita registrar una orden, pulse Aplicar orden y revise el tipo de medida, la cuenta y el respaldo antes de confirmar.", NombreObjetivo: "Aplicar orden"),
            new("Verifique el bloqueo y el oficio",
                "Para actuar sobre una medida vigente, seleccione la fila correcta y revise el número de oficio, el archivo digital y la política documental. Decida qué botón usar según el oficio y sus permisos.", Ancla: "GuiaEncabezadoBloqueosConsultados")
        ]),

        [typeof(PantallaOperacionesAhorroViewModel)] = new("Registrar depósitos, retiros y transferencias", "ahorro efectivo depósito retiro transferencia cuenta origen destino turno fondos",
        [
            new("Seleccione el movimiento",
                "Abra Depósito, Retiro o Transferencia. Busque cada cuenta por su número; si el registro ya está vinculado, use Precargar desde sesión y verifique la cuenta que aparece.", Ancla: "GuiaPestanaDeposito", NombreObjetivo: "Precargar desde sesión"),
            new("Compruebe el monto y las cuentas",
                "Revise el importe en USD y, en una transferencia, confirme cuál es la cuenta de origen y cuál es la de destino.", NombreObjetivo: "Monto a depositar (USD)"),
            new("Revise turno y respaldo",
                "Si el movimiento pasa por ventanilla, confirme el Turno operativo y el Documento soporte. Revise las secciones de licitud o doble firma cuando correspondan.", Ancla: "GuiaDocumentoDeposito"),
            new("Confirme y verifique",
                "Una vez revisados los datos, use Registrar depósito, Registrar retiro o Transferir entre cuentas, según la pestaña. Compruebe el mensaje de resultado.", Ancla: "GuiaAccionRegistrarDeposito")
        ]),

        [typeof(PantallaTurnosCajaViewModel)] = new("Abrir turno y realizar el arqueo", "ventanilla cajero arqueo saldo inicial cierre conteo turno",
        [
            new("Identifique la caja",
                "En Apertura de turno, use Cargar cajas y seleccione la caja de su puesto. Revise que la caja seleccionada sea la de su puesto.", Ancla: "GuiaCargarCajasTurno", NombreObjetivo: "Apertura de turno"),
            new("Declare el saldo inicial",
                "Revise el saldo inicial declarado en USD antes de pulsar Abrir turno. Compruebe el resultado; registrar una caja en Administración no abre un turno.", Ancla: "GuiaAbrirTurnoCaja", NombreObjetivo: "Apertura de turno"),
            new("Revise el conteo",
                "En Conteo y cierre de caja, compruebe el turno. Si es el de esta sesión, puede usar Precargar turno de sesión. Ingrese el conteo y pulse Calcular arqueo.", Ancla: "TarjetaConteoCaja", NombreObjetivo: "Conteo y cierre de caja"),
            new("Compruebe el cierre",
                "Revise las diferencias y complete la justificación, el testigo o el acta cuando corresponda. Verifique el resultado después de Cerrar turno con arqueo.", Ancla: "GuiaCerrarTurnoCaja", NombreObjetivo: "Conteo y cierre de caja")
        ]),

        [typeof(PantallaCobrosVentanillaViewModel)] = new("Cobrar una cuota o un cargo", "ventanilla cobro cuota crédito cargo socio turno",
        [
            new("Identifique el tipo de cobro",
                "Seleccione Cuotas de crédito o Cargos del socio según lo que va a cobrar y la pestaña disponible para su sesión.", Ancla: "GuiaPestanaCuotasVentanilla", NombreObjetivo: "Cargos del socio"),
            new("Seleccione el pendiente correcto",
                "Consulte las cuotas pendientes o los cargos del socio. Compare el registro seleccionado con el documento de la operación.", Ancla: "GuiaCuotasPendientes", NombreObjetivo: "Cargos del socio"),
            new("Revise el monto y el turno",
                "Verifique el importe, el turno abierto y el documento de soporte. Use Precargar turno solo si corresponde al turno de esta sesión.", Ancla: "GuiaPrecargarTurnoCobro"),
            new("Verifique antes de registrar",
                "Complete la referencia de doble firma si corresponde. Use Cobrar cuota o Cobrar cargo solo después de revisar los datos, y compruebe el resultado.", Ancla: "GuiaCobrarCuota", NombreObjetivo: "Cobrar cargo")
        ]),

        [typeof(PantallaMovimientosBovedaViewModel)] = new("Registrar un movimiento con bóveda", "caja efectivo bóveda ingreso egreso traslado turno doble firma",
        [
            new("Identifique el sentido del movimiento",
                "Seleccione el Sentido del movimiento, revise el monto en USD y compruebe si la bóveda es el origen o el destino.", NombreObjetivo: "Sentido del movimiento"),
            new("Verifique turno y bóveda",
                "Seleccione el Turno operativo y la bóveda, o revise la opción predeterminada de la oficina. Si usa Precargar desde sesión, compruebe lo que quedó vinculado.", NombreObjetivo: "Bóveda de destino o origen"),
            new("Revise el respaldo",
                "Verifique el Documento de soporte y la Solicitud de doble firma cuando corresponda. Confirme usted con Registrar movimiento con bóveda y revise el resultado.", Ancla: "TarjetaRespaldoBoveda")
        ]),

        [typeof(PantallaSupervisionCajaViewModel)] = new("Revisar doble firma, arqueos y reversos", "supervisión caja autorización doble firma arqueo sorpresivo reverso anulación",
        [
            new("Consulte la solicitud de doble firma",
                "En Doble firma, consulte la solicitud y verifique la operación asociada. Si usted decide rechazarla, registre el motivo antes de pulsar Rechazar solicitud.", Ancla: "TarjetaConsultaDobleFirma", NombreObjetivo: "Doble firma"),
            new("Previsualice el arqueo sorpresivo",
                "Seleccione la caja y el Turno operativo, ingrese el conteo por denominación y pulse Previsualizar arqueo sorpresivo. Revise el resultado y adjunte el acta antes de cerrar el arqueo.", Ancla: "GuiaPrevisualizarArqueoSorpresivo", NombreObjetivo: "Arqueo sorpresivo"),
            new("Verifique el movimiento antes de revertirlo",
                "En Reversos y anulación, puede usar Precargar desde sesión si la transacción o el crédito ya está vinculado. Compruebe el registro y el motivo antes de confirmar la acción autorizada.", Ancla: "GuiaPestanaReversosCaja")
        ]),

        [typeof(PantallaListadoCreditoViewModel)] = new("Consultar créditos y solicitudes", "crédito cartera solicitudes expediente comité desembolso",
        [
            new("Filtre el listado", "Seleccione Créditos o Solicitudes, el estado y la búsqueda. Pulse Buscar para consultar.", NombreObjetivo: "Buscar créditos o solicitudes"),
            new("Abra el registro", "Use las acciones de la fila para abrir el expediente, comité o desembolso disponible.", Ancla: "GuiaTablaListadoCredito", NombreObjetivo: "Buscar créditos o solicitudes"),
            new("Vuelva al listado", "Cambie los filtros o la página para consultar otros registros sin modificar el crédito.", NombreObjetivo: "Estado")
        ]),
        [typeof(PantallaSolicitudCreditoViewModel)] = new("Presentar y completar una solicitud de crédito", "crédito solicitud expediente 5C socio cédula RUC línea desistimiento",
        [
            new("Busque al socio solicitante",
                "En Recibir solicitud, busque por nombre o identificación y confirme el socio. Revise el resultado antes de continuar.", Ancla: "GuiaBuscadorSocioSolicitante", NombreObjetivo: "Recibir solicitud"),
            new("Cargue y seleccione la línea de crédito",
                "Pulse Cargar productos vigentes, seleccione una línea y revise monto, plazo, capacidad de pago y destino antes de pulsar Presentar solicitud.", Ancla: "GuiaCargarProductosCredito", NombreObjetivo: "Recibir solicitud"),
            new("Revise los requisitos documentales",
                "En Expediente documental, consulte los requisitos faltantes y elija el requisito y el archivo correctos antes de pulsar Adjuntar al expediente.", Ancla: "GuiaAdjuntarExpedienteCredito", NombreObjetivo: "Expediente documental"),
            new("Distinga el análisis del desistimiento",
                "En Análisis 5C y desistimiento, verifique la solicitud vinculada y elija la acción que necesita. Revise el análisis o el motivo antes de enviar.", Ancla: "GuiaPestanaAnalisisCredito")
        ]),

        [typeof(PantallaComiteYDesembolsoViewModel)] = new("Revisar comité, concesión y desembolso", "crédito comité resolución votos pagaré amortización desembolso",
        [
            new("Revise la sesión y la resolución",
                "En Comité de crédito, seleccione la sesión registrada y compruebe el texto de la resolución, los votos y el acta antes de registrar la decisión.", Ancla: "GuiaResolverComiteCredito", NombreObjetivo: "Comité de crédito"),
            new("Compruebe la concesión",
                "En Concesión y tabla, seleccione la solicitud aprobada, revise los datos del pagaré y el método de amortización. Si concede el crédito, compruebe la tabla que se genera.", Ancla: "GuiaConcederCredito", NombreObjetivo: "Concesión y tabla"),
            new("Seleccione el canal de desembolso",
                "En Desembolso y anulación, verifique el crédito. Use Precargar desde sesión si ya lo tiene vinculado; para abonar a una cuenta, búsquela por su número.", Ancla: "GuiaCanalDesembolsoCredito", NombreObjetivo: "Desembolso y anulación"),
            new("Confirme el movimiento que corresponde",
                "Revise el canal, la cuenta o el turno y los respaldos aplicables antes de desembolsar. Si la acción es anular una concesión, compruebe el crédito y registre el motivo antes de confirmar.", Ancla: "GuiaDesembolsarCredito", NombreObjetivo: "Desembolso y anulación")
        ]),

        [typeof(PantallaGarantiasYGarantesViewModel)] = new("Gestionar garantías reales y garantes", "crédito garantía garante avalúo bloqueo liberación cédula RUC",
        [
            new("Revise las garantías reales",
                "Pulse Registrar garantía real para abrir el formulario, o seleccione una garantía de la sesión si necesita revaluarla. Revise la fecha, el valor y el perito.", Ancla: "GuiaRegistrarGarantiaReal"),
            new("Busque a la persona garante",
                "En Garantes y liberación, revise el Crédito vinculado y busque al socio garante por cédula o RUC. Compruebe el porcentaje de bloqueo antes de registrar.", Ancla: "GuiaBuscadorSocioGarante", NombreObjetivo: "Garantes y liberación"),
            new("Verifique el crédito para liberar garantías",
                "Use Precargar desde sesión solo si corresponde al crédito cancelado. Revise el registro antes de decidir si pulsa Liberar garantías del crédito.", Ancla: "GuiaLiberarGarantias", NombreObjetivo: "Garantes y liberación")
        ]),

        [typeof(PantallaCobranzaYPrecancelacionViewModel)] = new("Consultar mora y revisar precancelaciones", "crédito mora cobranza gestión diferimiento precancelación cartera",
        [
            new("Localice el crédito en mora",
                "En Mora y cobranza, revise la operación, el saldo vencido y los días de atraso. Use Registrar gestión si necesita dejar constancia del seguimiento.", Ancla: "GuiaFiltroMora", NombreObjetivo: "Mora y cobranza"),
            new("Revise el diferimiento",
                "En Diferimiento extraordinario, compruebe el crédito vinculado, seleccione la medida y la resolución y revise las evidencias antes de confirmar.", Ancla: "GuiaTablaCarteraMora", NombreObjetivo: "Mora y cobranza"),
            new("Simule antes de decidir",
                "En Precancelación, use el número de operación o Precargar desde sesión si ya tiene el crédito vinculado. Revise el tipo de recálculo y ejecute Simular precancelación.", Ancla: "GuiaSimularPrecancelacion", NombreObjetivo: "Precancelación"),
            new("Verifique el pago",
                "Si decide ejecutar la precancelación en ventanilla, revise el turno, la forma de pago y los respaldos antes de confirmar. La simulación no registra el pago.", Ancla: "GuiaConfirmarPrecancelacion", NombreObjetivo: "Precancelación")
        ]),

        [typeof(PantallaRegistroOrganoViewModel)] = new("Consultar y registrar un órgano", "gobierno órgano integración asamblea fecha operativa",
        [
            new("Consulte los órganos registrados",
                "Revise la lista y compare tipo, modalidad e integración para evitar registrar un órgano que ya existe.", Ancla: "TablaOrganos"),
            new("Complete la ficha del órgano",
                "En Datos del órgano, seleccione el tipo. Si la pantalla solicita la modalidad de asamblea o la integración, compruebe que coincide con el respaldo.", Ancla: "AbrirRegistroOrgano"),
            new("Revise antes de registrar",
                "Confirme que haya una fecha operativa abierta. Registre solo después de revisar la ficha y compruebe el mensaje.", Ancla: "AbrirRegistroOrgano")
        ]),

        [typeof(PantallaRegistroSesionViewModel)] = new("Registrar una sesión de órgano", "gobierno sesión convocatoria quórum asistencia hora cierre órgano",
        [
            new("Seleccione el órgano",
                "Pulse Cargar órganos y elija el órgano en el desplegable. Revise la clase de sesión, la modalidad y el número de convocatoria.", Ancla: "AbrirRegistrarSesion"),
            new("Compruebe las fechas y horas",
                "Ingrese el inicio y seleccione el desfase horario utilizado. Si registra el cierre, verifique también su fecha y hora.", Ancla: "AbrirRegistrarSesion"),
            new("Compare los asistentes",
                "Revise los totales de personas habilitadas y presentes con el respaldo. Confirme el registro y compruebe la fila en Sesiones registradas.", Ancla: "TablaSesiones")
        ]),

        [typeof(PantallaAdoptarResolucionViewModel)] = new("Registrar una resolución con su acta", "gobierno sesión resolución acta firmada votación política",
        [
            new("Seleccione la sesión registrada",
                "Consulte las sesiones y elija la que corresponde al acta. Revise el número, la materia y el texto de la resolución.", Ancla: "AbrirAdoptarResolucion"),
            new("Verifique el resultado de la votación",
                "Transcriba votos a favor, en contra y abstenciones. Marque únicamente las opciones que constan en el acta.", Ancla: "AbrirAdoptarResolucion"),
            new("Adjunte y compruebe el acta",
                "Pulse Elegir acta, compruebe el archivo firmado y seleccione su clasificación y política de retención. Confirme la casilla solo si el archivo corresponde a la sesión, antes de pulsar Registrar resolución.", Ancla: "AbrirAdoptarResolucion")
        ]),

        [typeof(PantallaDignatariosYRequisitosViewModel)] = new("Revisar dignatarios y requisitos", "gobierno posesión dignatario requisito verificación cese respaldo",
        [
            new("Identifique al dignatario",
                "Use Precargar desde sesión cuando el dignatario esté vinculado, o recupere el registro disponible mediante Consultar requisitos por dignatario.", Ancla: "GuiaConsultarDignatario", NombreObjetivo: "Requisitos del dignatario"),
            new("Seleccione la acción",
                "Para una posesión, abra Posesionar dignatario y revise los datos del nombramiento. Para una verificación, seleccione el requisito y compruebe la evidencia y su clasificación.", Ancla: "GuiaPosesionarDignatario"),
            new("Revise antes de registrar el cese",
                "En Cesar dignatario, compruebe la persona, el órgano, la fecha y el motivo. Revise los respaldos requeridos por la pantalla antes de confirmar.", Ancla: "GuiaRegistrarCeseDignatario", NombreObjetivo: "Cesar dignatario")
        ]),

        [typeof(PantallaMultasSociosViewModel)] = new("Preparar el registro de multas a socios", "gobierno multa cargo socio cédula RUC sesión causal",
        [
            new("Identifique el respaldo",
                "Seleccione la sesión que aprueba la multa y compruebe la causal y el concepto de cargo contra la resolución. El formulario no ofrece un catálogo general de conceptos.", NombreObjetivo: "Sesión que aprueba la multa"),
            new("Incorpore a los socios",
                "Busque por cédula o RUC y use Agregar socio. Revise quiénes quedaron en la lista y quite el último si agregó a la persona equivocada.", Ancla: "GuiaFiltroSociosMulta"),
            new("Revise los cargos a registrar",
                "Compruebe el monto, los socios y la observación antes de pulsar Aplicar multas. Revise después la sección Cargos generados.", NombreObjetivo: "Aplicar multas")
        ])
    };
}
