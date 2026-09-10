using SICAFIN.Domain.Clientes;

namespace SICAFIN.Application.Clientes;

internal static class ClienteMapper
{
    public static Dtos.CambioEstadoDto ADto(CambioEstadoCliente cambio) => new(
        cambio.EstadoAnterior.ToString(),
        cambio.EstadoNuevo.ToString(),
        cambio.FechaCambio,
        cambio.UsuarioId,
        cambio.Motivo);

    public static Dtos.IdentificadorDto ADto(IdentificadorCliente i) => new(
        i.Id,
        i.TipoDocumento.ToString(),
        i.Numero,
        i.Descripcion,
        i.FechaEmision,
        i.FechaVencimiento,
        i.Estado.ToString());

    public static Dtos.DireccionClienteDto ADto(DireccionCliente d) => new(
        d.Id,
        d.Tipo.ToString(),
        d.Calle,
        d.Linea1,
        d.Linea2,
        d.Recinto,
        d.Ciudad,
        d.Provincia,
        d.Pais,
        d.CodigoPostal,
        d.EsActiva,
        d.Observacion);

    public static Dtos.FamiliarDto ADto(FamiliarCliente f) => new(
        f.Id,
        f.Nombres,
        f.Apellidos,
        f.NombreCompleto,
        f.Parentesco.ToString(),
        f.Telefono,
        f.FechaNacimiento,
        f.Edad,
        f.Genero?.ToString(),
        f.EsDependiente,
        f.Ocupacion);

    public static Dtos.AbonoCargoDto ADto(AbonoCargo abono) => new(
        abono.Tipo.ToString(),
        abono.Monto,
        abono.Fecha,
        abono.MedioPagoId,
        abono.TurnoId,
        abono.UsuarioId,
        abono.Motivo,
        abono.Referencia,
        abono.Banco);

    public static Dtos.CargoClienteDto ADto(CargoCliente cargo) => new(
        cargo.Id,
        cargo.ClienteId,
        cargo.CargoId,
        cargo.Nombre,
        cargo.Monto,
        cargo.EsMulta,
        cargo.FechaVencimiento,
        cargo.MontoPagado,
        cargo.MontoExonerado,
        cargo.SaldoPendiente,
        cargo.Estado.ToString(),
        cargo.Abonos.Select(ADto).ToList().AsReadOnly());

    public static Dtos.ClienteDto ADto(Cliente cliente) => new(
        cliente.Id,
        cliente.NumeroCliente,
        cliente.NumeroDocumento,
        cliente.TipoDocumento.ToString(),
        cliente.Nombres,
        cliente.Apellidos,
        cliente.NombreCompleto,
        cliente.FechaNacimiento,
        cliente.Genero?.ToString(),
        cliente.Estado.ToString(),
        cliente.Direccion?.Calle,
        cliente.Direccion?.Numero,
        cliente.Direccion?.Ciudad,
        cliente.Direccion?.Provincia,
        cliente.Telefono,
        cliente.Email,
        cliente.Celular,
        cliente.SucursalId,
        cliente.OficialId,
        cliente.FechaIngreso,
        cliente.Observaciones,
        cliente.FechaAprobacion,
        cliente.AprobadoPorUsuarioId,
        cliente.FechaRechazo,
        cliente.RechazadoPorUsuarioId,
        cliente.MotivoRechazo,
        cliente.FechaCierre,
        cliente.CerradoPorUsuarioId,
        cliente.MotivoCierre,
        cliente.HistorialEstados.Select(ADto).ToList().AsReadOnly(),
        cliente.Identificadores.Select(ADto).ToList().AsReadOnly(),
        cliente.Direcciones.Select(ADto).ToList().AsReadOnly(),
        cliente.Familiares.Select(ADto).ToList().AsReadOnly(),
        cliente.CreadoEn);

    public static Dtos.SucursalDto ADto(Sucursal sucursal) => new(
        sucursal.Id,
        sucursal.Nombre,
        sucursal.Codigo,
        sucursal.Direccion?.Calle,
        sucursal.Direccion?.Ciudad,
        sucursal.Direccion?.Provincia,
        sucursal.Activa,
        sucursal.PadreId,
        sucursal.EsMatriz);
}
