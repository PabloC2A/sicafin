using SICAFIN.Contratos.Gobierno;

namespace SICAFIN.Escritorio.Pantallas;

internal static class EtiquetasGobierno
{
    public static string TextoTipoOrgano(TipoOrganoContrato tipo) => tipo switch
    {
        TipoOrganoContrato.TipoOrganoGobierno => "Gobierno",
        TipoOrganoContrato.TipoOrganoDirectivo => "Directivo",
        TipoOrganoContrato.TipoOrganoControl => "Control",
        TipoOrganoContrato.TipoOrganoComiteCredito => "Comité de crédito",
        TipoOrganoContrato.TipoOrganoElectoral => "Electoral",
        TipoOrganoContrato.TipoOrganoCumplimiento => "Cumplimiento",
        _ => "No informado",
    };

    public static string TextoModalidadAsamblea(ModalidadAsambleaContrato modalidad) => modalidad switch
    {
        ModalidadAsambleaContrato.ModalidadAsambleaSocios => "De socios",
        ModalidadAsambleaContrato.ModalidadAsambleaRepresentantes => "De representantes",
        _ => "No informada",
    };

    public static string CodigoBusquedaOrgano(string filtro) => filtro.ToUpperInvariant() switch
    {
        "COMITÉ DE CRÉDITO" or "COMITE DE CREDITO" => "COMITE_CREDITO",
        "DE SOCIOS" => "SOCIOS",
        "DE REPRESENTANTES" => "REPRESENTANTES",
        _ => filtro,
    };

    public static string TextoClaseSesion(ClaseSesionContrato clase) => clase switch
    {
        ClaseSesionContrato.ClaseSesionOrdinaria => "Ordinaria",
        ClaseSesionContrato.ClaseSesionExtraordinaria => "Extraordinaria",
        ClaseSesionContrato.ClaseSesionInformativa => "Informativa",
        _ => "No informada",
    };

    public static string TextoModalidadSesion(ModalidadSesionContrato modalidad) => modalidad switch
    {
        ModalidadSesionContrato.ModalidadSesionPresencial => "Presencial",
        ModalidadSesionContrato.ModalidadSesionVirtual => "Virtual",
        _ => "No informada",
    };

    public static string TextoMateriaResolucion(MateriaResolucionContrato materia) => materia switch
    {
        MateriaResolucionContrato.MateriaResolucionAprobacionEeff => "Aprobación de EE.FF.",
        MateriaResolucionContrato.MateriaResolucionCredito => "Crédito",
        MateriaResolucionContrato.MateriaResolucionTasas => "Tasas",
        MateriaResolucionContrato.MateriaResolucionExcedentes => "Excedentes",
        MateriaResolucionContrato.MateriaResolucionAuditor => "Auditoría",
        MateriaResolucionContrato.MateriaResolucionExclusion => "Exclusión",
        MateriaResolucionContrato.MateriaResolucionReglamento => "Reglamento",
        MateriaResolucionContrato.MateriaResolucionOtra => "Otra",
        MateriaResolucionContrato.MateriaResolucionEleccion => "Elección",
        _ => "No informada",
    };
}
