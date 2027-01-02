using SICAFIN.Escritorio.Pantallas;

namespace SICAFIN.Escritorio.Navegacion;

internal static partial class GuiasEscritorio
{
    private static Dictionary<Type, GuiaEscritorio> CrearCumplimiento() => new()
    {
        [typeof(PantallaDebidaDiligenciaYLicitudViewModel)] = new("Registrar diligencia y revisar licitud de fondos", "cumplimiento persona cédula RUC diligencia contraparte PEP Conozca efectivo",
        [
            new("Identifique a la contraparte",
                "En Iniciar diligencia, busque por cédula o RUC y seleccione el rol y el tipo de diligencia. Revise los datos antes de registrar el inicio.", NombreObjetivo: "Rol de contraparte"),
            new("Verifique la diligencia vinculada",
                "En Formulario Conozca y PEP, use Precargar desde sesión si el expediente corresponde. Revise las declaraciones y el respaldo antes de pulsar Registrar formulario Conozca.", Ancla: "GuiaRegistrarFormularioConozca", NombreObjetivo: "Formulario Conozca y PEP"),
            new("Distinga evaluación y registro",
                "En Control de efectivo y licitud, compruebe la persona, la cuenta y el monto para Evaluar control. Si registra un formulario, confirme la transacción, la contraparte y la evidencia antes de enviarlo.", Ancla: "GuiaEvaluarControlEfectivo", NombreObjetivo: "Control de efectivo y licitud")
        ]),

        [typeof(PantallaAlertasLavadoViewModel)] = new("Consultar y documentar una alerta de lavado", "cumplimiento alerta lavado decisión revisión análisis cierre",
        [
            new("Busque la alerta",
                "Seleccione Estado y Decisión para acotar Consultar alertas. Si usa Precargar desde sesión, verifique que trae el registro correcto.", Ancla: "GuiaEstadoAlertaLavado"),
            new("Documente la revisión",
                "Seleccione la alerta en Revisión y cierre y revise su evidencia. Explique el análisis antes de pulsar Registrar revisión.", Ancla: "TablaAlertasControl", NombreObjetivo: "Actualizar datos"),
            new("Compruebe la decisión de cierre",
                "La persona autorizada revisa la alerta y selecciona la Decisión para cierre. Si corresponde, confirma con Cerrar alerta y verifica el estado resultante.", Ancla: "TablaAlertasControl", NombreObjetivo: "Actualizar datos")
        ]),

        [typeof(PantallaReportesRosViewModel)] = new("Preparar un ROS y registrar su constancia", "cumplimiento ROS expediente envío manual UAFE comprobante",
        [
            new("Revise el expediente",
                "Use Consultar ROS y filtre por estado de envío. Si debe preparar un expediente, abra Generar ROS y compruebe el resultado antes de usar Guardar expediente local.", Ancla: "GuiaEstadoEnvioRos"),
            new("Seleccione el ROS enviado",
                "En Constancia de envío, seleccione el reporte que ya se remitió por el canal externo. Si usa Precargar desde sesión, compare el reporte con el comprobante.", Ancla: "TablaRosControl", NombreObjetivo: "Actualizar datos"),
            new("Registre la constancia manual",
                "Verifique la fecha, el número de comprobante y la sesión de comité si corresponde. Registrar constancia de envío documenta un envío ya realizado; no lo transmite.", Ancla: "TablaRosControl", NombreObjetivo: "Actualizar datos")
        ]),

        [typeof(PantallaReportesResuViewModel)] = new("Consultar emisiones RESU y documentar el envío", "cumplimiento RESU NO RESU emisión archivo acuse UAFE manual",
        [
            new("Localice la emisión",
                "En Consultar emisiones, filtre por Estado de la emisión. Si necesita generarla, abra Generar RESU y revise el resultado antes de pulsar Guardar archivo local.", Ancla: "GuiaEstadoEmisionResu"),
            new("Verifique el acuse",
                "En Constancia de envío, seleccione la emisión RESU y compare la fecha y el acuse con el documento que recibió. Adjunte el archivo si corresponde.", Ancla: "TablaResuControl", NombreObjetivo: "Actualizar datos"),
            new("Confirme la constancia",
                "Indique si el portal externo reporta un rechazo y revise los datos antes de pulsar Registrar constancia de envío. Este registro no transmite el archivo.", Ancla: "TablaResuControl", NombreObjetivo: "Actualizar datos")
        ]),

        [typeof(PantallaOficialYPlanPrevencionViewModel)] = new("Revisar oficial, plan y capacitaciones", "cumplimiento oficial PLA prevención plan anual capacitación cédula RUC",
        [
            new("Consulte el plan anual",
                "En Planes y capacitaciones, filtre por año y pulse Consultar planes. Revise los resultados antes de preparar otro registro.", Ancla: "GuiaAnioConsultaPlanPrevencion"),
            new("Verifique la designación",
                "En Oficial de cumplimiento, busque a la persona por cédula o RUC cuando corresponda y seleccione la resolución de designación. Compruebe los datos antes de registrar.", NombreObjetivo: "Registrar oficial de cumplimiento"),
            new("Relacione la capacitación con el plan",
                "En Plan anual, revise el año y la resolución; en Capacitaciones, elija el Plan PLA y compruebe el tema, la fecha, las horas y los asistentes antes de enviar.", Ancla: "TablaPlanesControl", NombreObjetivo: "Registrar plan anual")
        ]),

        [typeof(PantallaDerechosTitularViewModel)] = new("Consultar solicitudes y preparar portabilidad", "privacidad titular protección de datos solicitud respuesta portabilidad",
        [
            new("Seleccione la solicitud del titular",
                "En Solicitudes LOPDP, consulte los registros o abra Registrar solicitud si es nueva. Si usa Precargar desde sesión, compruebe qué solicitud quedó vinculada.", NombreObjetivo: "Registrar solicitud LOPDP"),
            new("Revise el resultado y su motivo",
                "En Responder y portabilidad, seleccione el resultado de la respuesta y revise el motivo y el sustento de conservación cuando corresponda antes de registrar.", Ancla: "GuiaTablaSolicitudesTitular", NombreObjetivo: "Cédula o RUC del socio (vacío para todos)"),
            new("Compruebe el archivo de portabilidad",
                "Verifique los datos del titular, elija el formato y revise las opciones aplicables antes de usar Exportar portabilidad. Compruebe el resultado antes de Guardar archivo local.", Ancla: "GuiaTablaSolicitudesTitular", NombreObjetivo: "Cédula o RUC del socio (vacío para todos)")
        ]),

        [typeof(PantallaIncidentesSeguridadViewModel)] = new("Registrar y dar seguimiento a un incidente", "privacidad seguridad incidente contención notificación evidencia cierre",
        [
            new("Localice el incidente",
                "Filtre por alcance y pulse Listar incidentes. Si es un caso nuevo, abra Registrar incidente; si ya está vinculado, compruebe qué registro carga Precargar desde sesión.", Ancla: "GuiaAlcanceIncidentes"),
            new("Revise contención y evidencia",
                "En Contención, notificaciones y cierre, compruebe el incidente, la fecha de conocimiento y las medidas antes de pulsar Actualizar contención.", Ancla: "GuiaTablaIncidentes", NombreObjetivo: "Actualizar datos"),
            new("Distinga notificar del registro manual",
                "Ingrese el destinatario y la fecha solo después de comprobar el aviso externo que va a documentar. Documentar notificación manual no transmite avisos.", Ancla: "GuiaTablaIncidentes", NombreObjetivo: "Actualizar datos"),
            new("Revise el cierre",
                "Verifique las medidas correctivas y las evidencias antes de que la persona autorizada confirme con Cerrar incidente.", Ancla: "GuiaTablaIncidentes", NombreObjetivo: "Actualizar datos")
        ]),

        [typeof(PantallaAuditoriasYHallazgosViewModel)] = new("Gestionar una auditoría y sus hallazgos", "auditor auditoría hallazgo riesgo informe cédula RUC período",
        [
            new("Identifique la auditoría",
                "En Consultar auditoría, revise el expediente y sus hallazgos. Use Precargar desde sesión si ya trabajó ese expediente y compruebe que es el correcto.", Ancla: "GuiaPestanaConsultarAuditoria"),
            new("Revise el auditor y el período",
                "En Auditor y apertura, busque a la persona por cédula o RUC. Revise el tipo de auditoría, el período y el respaldo antes de pulsar Abrir auditoría.", Ancla: "GuiaTipoAuditoriaApertura", NombreObjetivo: "Auditor y apertura"),
            new("Verifique el hallazgo y el informe",
                "En Hallazgos e informe, compruebe el nivel de riesgo, la condición y la evidencia. Revise la opinión y el expediente antes de emitir el informe final.", Ancla: "GuiaNivelRiesgoHallazgo", NombreObjetivo: "Hallazgos e informe")
        ]),

        [typeof(PantallaPlanesAccionAuditoriaViewModel)] = new("Consultar y dar seguimiento a planes de acción", "auditoría hallazgo plan acción seguimiento evidencia",
        [
            new("Consulte el plan",
                "Recupere el expediente en Consultar plan por identificador o use Precargar desde sesión si el plan está vinculado. Revise el hallazgo al que corresponde.", Ancla: "GuiaPrecargarPlanAccion"),
            new("Prepare el compromiso",
                "Pulse Comprometer plan y verifique el hallazgo, la acción, el responsable y los plazos del formulario antes de registrar.", Ancla: "GuiaComprometerPlanAccion"),
            new("Documente el seguimiento",
                "En Registrar seguimiento, compruebe el plan y el avance que va a documentar. Revise el respaldo y confirme el estado registrado.", Ancla: "GuiaRegistrarSeguimientoAuditoria")
        ]),

        [typeof(PantallaIntegridadAuditoriaViewModel)] = new("Verificar bitácora y documentos", "auditoría lectura integridad bitácora sello muestra evidencia",
        [
            new("Defina el alcance de la consulta",
                "En Parámetros de verificación, indique el rango de eventos o el tamaño de la muestra documental, según lo que necesita revisar.", Ancla: "GuiaEventoDesdeIntegridad"),
            new("Compruebe qué documentos se verifican",
                "Revise si corresponde una muestra u otros archivos identificados y si debe incluir los sellos criptográficos. Pulse Ejecutar verificación para obtener el resultado de solo lectura.", Ancla: "GuiaEjecutarVerificacionIntegridad"),
            new("Lea el resultado",
                "Compare los sellos y documentos verificados y revise cualquier inconsistencia de cadena. Deje constancia del alcance que consultó junto con los resultados.", Ancla: "GuiaTablaDocumentosVerificados")
        ]),

        [typeof(PantallaRevisionCarteraAuditoriaViewModel)] = new("Seleccionar una muestra y registrar revisión de cartera", "auditoría cartera muestra morosidad provisiones dictamen",
        [
            new("Defina el rango de muestreo",
                "En Muestreo y dictamen, revise las fechas Desde y Hasta y, si corresponde, el tamaño de muestra. Pulse Seleccionar muestra.", Ancla: "GuiaSeleccionarMuestraCartera", NombreObjetivo: "Muestreo y dictamen"),
            new("Revise los expedientes",
                "Compruebe el Resultado del muestreo. Documente la periodicidad, los expedientes revisados y sus conclusiones antes de pulsar Registrar revisión.", Ancla: "GuiaRegistrarRevisionCartera", NombreObjetivo: "Muestreo y dictamen"),
            new("Compruebe la revisión registrada",
                "En Consultar revisión, recupere el registro o use Precargar desde sesión si le corresponde. Verifique que el resultado es el del período que revisó.", Ancla: "GuiaPestanaConsultarRevisionCartera")
        ])
    };
}
