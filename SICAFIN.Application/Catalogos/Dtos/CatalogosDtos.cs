namespace SICAFIN.Application.Catalogos.Dtos;

public sealed record ConfiguracionDto(Guid Id, string Clave, string Valor, string? Descripcion, bool Habilitada);

public sealed record MedioPagoDto(Guid Id, string Nombre, string? Descripcion, bool EsEfectivo, int Orden, bool Activo);

public sealed record CargoDto(
    Guid Id,
    string Nombre,
    decimal Monto,
    string AplicaA,
    string Momento,
    bool EsMulta,
    string? Descripcion,
    bool Activo,
    string TipoCalculo = "Fijo",
    int? MesCobro = null,
    int? DiaCobro = null,
    int? Intervalo = null,
    string? CuentaIngresoCodigo = null);

public sealed record FeriadoDto(
    Guid Id,
    string Nombre,
    DateOnly Desde,
    DateOnly Hasta,
    DateOnly? TrasladaVencimientoA,
    string? Descripcion,
    bool Activo);

public sealed record MonedaDto(Guid Id, string Codigo, string Nombre, int Decimales, decimal Multiplo, bool Activa);

public sealed record FondoDto(Guid Id, string Nombre, string? Descripcion, bool Activo);

public sealed record TramoImpuestoDto(
    string Nombre,
    decimal Porcentaje,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta,
    string CuentaDebeCodigo,
    string CuentaHaberCodigo);

public sealed record GrupoImpuestoDto(
    Guid Id,
    string Nombre,
    string? Descripcion,
    bool Activo,
    IReadOnlyList<TramoImpuestoDto> Tramos);

public sealed record CanastaMoraDto(Guid Id, string Codigo, string Nombre, string? Descripcion, int Orden);

public sealed record RangoMoraDto(
    Guid Id,
    string Codigo,
    string Nombre,
    int? DiasDesde,
    int? DiasHasta,
    decimal ProvisionPorcentaje,
    Guid CanastaId);

public sealed record CalendarioDto(
    Guid Id,
    bool Lunes,
    bool Martes,
    bool Miercoles,
    bool Jueves,
    bool Viernes,
    bool Sabado,
    bool Domingo,
    bool TrasladaVencimiento);

public sealed record PropiedadServicioDto(string Clave, string Valor, bool EsSecreto);

public sealed record ParametroProcesoDto(string Nombre, string Valor, string? Descripcion);

public sealed record ServicioExternoDto(
    Guid Id,
    string Nombre,
    string Tipo,
    string Endpoint,
    string? Parametros,
    bool Habilitado,
    IReadOnlyList<PropiedadServicioDto> Propiedades);

public sealed record ProcesoProgramadoDto(
    Guid Id,
    string Nombre,
    string? Descripcion,
    string ExpresionCron,
    bool Activo,
    DateTime? UltimaEjecucion,
    DateTime? ProximaEjecucion,
    IReadOnlyList<ParametroProcesoDto> Parametros);

public sealed record EjecucionProcesoDto(
    Guid Id,
    Guid ProcesoId,
    DateTime Inicio,
    DateTime? Fin,
    string Estado,
    string? Error,
    string? Parametros);

public sealed record ResumenAnualDto(
    Guid Id,
    int Anio,
    string CuentaCodigo,
    string OficinaCodigo,
    string MonedaCodigo,
    decimal Debe,
    decimal Haber,
    decimal SaldoCierre);
