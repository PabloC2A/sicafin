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
                "Pulse Cargar capacidades y revise la categoría y el estado de la capacidad que necesita configurar."),
            new("Revise la configuración",
                "Seleccione la capacidad y revise los valores de configuración antes de habilitarla o deshabilitarla."),
            new("Guarde y verifique",
                "Pulse Guardar configuración. Cuando se confirme el cambio, vuelva a cargar las capacidades y compruebe el estado.")
        ]),

        [typeof(PantallaHistorialAuditoriaViewModel)] = new(
            "Consultar el historial de auditoría", "auditoría historial eventos cadena integridad filtros exportar CSV",
        [
            new("Acote la consulta",
                "Complete los filtros que necesite y pulse Consultar historial. Revise los eventos devueltos y ajuste los filtros si es necesario."),
            new("Verifique la integridad",
                "Si tiene la capacidad correspondiente, pulse Verificar integridad de cadena y revise el resultado de la comprobación."),
            new("Exporte los resultados",
                "Si necesita conservar la consulta, pulse Exportar CSV. Revise el contenido antes de compartirlo y use solo un destino autorizado.")
        ]),

        [typeof(PantallaAutorizacionesExternasViewModel)] = new(
            "Registrar y consultar autorizaciones externas", "organización autorización externa consentimiento titular vigencia consulta",
        [
            new("Revise el respaldo",
                "Antes de registrar, compruebe que la autorización externa corresponde al sujeto y al alcance de la gestión que va a realizar."),
            new("Registre la autorización",
                "Complete los datos con la información del respaldo. Revise los datos antes de pulsar Registrar autorización."),
            new("Confirme el resultado",
                "En la sección de consulta, complete los filtros y pulse Buscar. Compruebe que la autorización registrada coincide con el respaldo.")
        ]),

        [typeof(PantallaRecaudacionCompuestaViewModel)] = new(
            "Operar la recaudación compuesta, las aportaciones y los fondos", "caja ventanilla recaudación cuota aportación fondo beneficio socio",
        [
            new("Identifique al socio",
                "Busque al socio por cédula o RUC y seleccione el resultado correcto antes de registrar una operación."),
            new("Seleccione una política activa",
                "En Recaudación compuesta, pulse Consultar políticas activas. Seleccione la política aplicable y revise los valores antes del registro."),
            new("Gestione aportaciones patrimoniales",
                "En Aportaciones patrimoniales, liste y seleccione el producto correspondiente. Consulte la cuenta del socio antes de abrirla o registrar una aportación."),
            new("Gestione fondos institucionales",
                "En Fondos institucionales, liste y seleccione el fondo. Revise el socio y el monto antes de registrar un ingreso o pagar un beneficio.")
        ]),

        [typeof(PantallaGestionDocumentalViewModel)] = new(
            "Gestionar expedientes, documentos y políticas", "organización documentos expediente versión firma política adjunto socio",
        [
            new("Consulte el expediente",
                "En Expedientes y documentos financieros, busque al socio por cédula o RUC, seleccione el resultado y pulse Consultar expediente."),
            new("Registre el documento",
                "Revise los datos y el respaldo antes de pulsar Registrar documento financiero. Para incorporar una versión firmada, seleccione el documento correcto del expediente."),
            new("Documente el cambio de política",
                "En Políticas institucionales versionadas, revise el ámbito y los datos del documento. Elija Registrar nueva política o Registrar nueva versión según corresponda.")
        ]),
    };
}
