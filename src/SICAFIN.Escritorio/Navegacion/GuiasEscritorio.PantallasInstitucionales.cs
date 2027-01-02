using SICAFIN.Escritorio.Pantallas;

namespace SICAFIN.Escritorio.Navegacion;

internal static partial class GuiasEscritorio
{
    private static Dictionary<Type, GuiaEscritorio> CrearPantallasInstitucionales() => new()
    {
        [typeof(PantallaCapacidadesInstitucionalesViewModel)] = new(
            "Configurar capacidades institucionales", "organización configuración capacidad categoría vigencia habilitación",
        [
            new("Cargue las capacidades",
                "Pulse Actualizar y revise la categoría y el estado de la capacidad que necesita configurar.", NombreObjetivo: "Actualizar capacidades"),
            new("Revise la configuración",
                "Seleccione la capacidad y revise los valores de configuración antes de habilitarla o deshabilitarla.", Ancla: "TablaCapacidadesInstitucionales"),
            new("Guarde y verifique",
                "Abra Configurar capacidad en la fila correspondiente y pulse Guardar configuración. Después, vuelva a actualizar las capacidades y compruebe el estado.", Ancla: "TablaCapacidadesInstitucionales")
        ]),

        [typeof(PantallaHistorialAuditoriaViewModel)] = new(
            "Consultar el historial de auditoría", "auditoría historial eventos cadena integridad filtros exportar CSV",
        [
            new("Acote la consulta",
                "Complete los filtros que necesite y pulse Consultar historial. Revise los eventos devueltos y ajuste los filtros si es necesario.", Ancla: "ConsultarHistorial"),
            new("Verifique la integridad",
                "Si tiene la capacidad correspondiente, pulse Verificar integridad de cadena y revise el resultado de la comprobación.", Ancla: "VerificarIntegridadHistorial"),
            new("Exporte los resultados",
                "Si necesita conservar la consulta, pulse Exportar CSV. Revise el contenido antes de compartirlo y use solo un destino autorizado.", NombreObjetivo: "Exportar historial de auditoría CSV")
        ]),

        [typeof(PantallaAutorizacionesExternasViewModel)] = new(
            "Registrar y consultar autorizaciones externas", "organización autorización externa consentimiento titular vigencia consulta",
        [
            new("Revise el respaldo",
                "Busque el respaldo por referencia y compruebe que corresponde al sujeto y al alcance de la gestión.", Ancla: "FiltrosAutorizacionesExternas"),
            new("Registre la autorización",
                "Abra Registrar autorización y complete los datos del respaldo. Revise la información antes de confirmar.", NombreObjetivo: "Registrar autorización"),
            new("Confirme el resultado",
                "En la sección de consulta, complete los filtros y pulse Buscar. Compruebe que la autorización registrada coincide con el respaldo.", Ancla: "TablaAutorizacionesExternas")
        ]),

        [typeof(PantallaRecaudacionCompuestaViewModel)] = new(
            "Operar la recaudación compuesta, las aportaciones y los fondos", "caja ventanilla recaudación cuota aportación fondo beneficio socio",
        [
            new("Identifique al socio",
                "Busque al socio por cédula o RUC y seleccione el resultado correcto antes de registrar una operación.", Ancla: "GuiaFiltroSocioRecaudacion"),
            new("Seleccione una política activa",
                "En Recaudación compuesta, pulse Consultar políticas activas. Seleccione la política aplicable y revise los valores antes del registro.", Ancla: "GuiaPestanaRecaudacionCompuesta"),
            new("Gestione aportaciones patrimoniales",
                "En Aportaciones patrimoniales, liste y seleccione el producto correspondiente. Consulte la cuenta del socio antes de abrirla o registrar una aportación.", Ancla: "GuiaPestanaAportacionesPatrimoniales"),
            new("Gestione fondos institucionales",
                "En Fondos institucionales, liste y seleccione el fondo. Revise el socio y el monto antes de registrar un ingreso o pagar un beneficio.", Ancla: "GuiaPestanaFondosInstitucionales")
        ]),

        [typeof(PantallaGestionDocumentalViewModel)] = new(
            "Gestionar expedientes, documentos y políticas", "organización documentos expediente versión firma política adjunto socio",
        [
            new("Consulte el expediente",
                "En Expedientes y documentos financieros, busque al socio por cédula o RUC, seleccione el resultado y pulse Consultar expediente.", Ancla: "ConsultarExpedienteDocumental"),
            new("Registre el documento",
                "Abra Registrar documento y revise los datos y el respaldo antes de confirmar. Para incorporar una versión firmada, seleccione el documento correcto del expediente.", Ancla: "AbrirRegistroDocumento"),
            new("Documente el cambio de política",
                "En Políticas institucionales versionadas, revise el ámbito y los datos del documento. Elija Registrar nueva política o Registrar nueva versión según corresponda.", Ancla: "RegistrarNuevaPolitica", NombreObjetivo: "Políticas institucionales versionadas")
        ]),
    };
}
