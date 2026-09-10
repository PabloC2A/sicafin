using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Application.Clientes.Handlers;

internal sealed class RegistrarClienteHandler
    : IManejadorComando<RegistrarCliente, Guid>
{
    private readonly IClienteRepositorio _clientes;
    private readonly ISucursalRepositorio _sucursales;
    private readonly ISecuenciaNumeroCliente _secuencias;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IFechaOperativa _fecha;

    public RegistrarClienteHandler(
        IClienteRepositorio clientes,
        ISucursalRepositorio sucursales,
        ISecuenciaNumeroCliente secuencias,
        IUnitOfWork unitOfWork,
        IFechaOperativa fecha)
    {
        _clientes = clientes;
        _sucursales = sucursales;
        _secuencias = secuencias;
        _unitOfWork = unitOfWork;
        _fecha = fecha;
    }

    public async Task<Resultado<Guid>> Handle(RegistrarCliente comando, CancellationToken ct)
    {
        var sucursal = await _sucursales.ObtenerPorIdAsync(comando.SucursalId, ct);
        if (sucursal is null)
            return DomainError.NotFound("Sucursal", comando.SucursalId);

        if (!sucursal.Activa)
            return DomainError.BusinessRule("La sucursal no está activa.");

        var existente = await _clientes.ObtenerPorDocumentoAsync(comando.NumeroDocumento, ct);
        if (existente is not null)
            return DomainError.Conflict($"Ya existe un cliente con el documento '{comando.NumeroDocumento}'.");

        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario que registra es obligatorio.");

        if (!Enum.TryParse<TipoDocumento>(comando.TipoDocumento, true, out var tipoDoc))
            return DomainError.Invalid($"Tipo de documento '{comando.TipoDocumento}' no válido.");

        // Unicidad global (Tipo, Numero): unique_identifier_key de Fineract.
        var porIdentificador = await _clientes.ObtenerPorIdentificadorAsync(tipoDoc, comando.NumeroDocumento.Trim(), ct);
        if (porIdentificador is not null)
            return DomainError.Conflict($"Ya existe otro cliente con el identificador '{comando.TipoDocumento} {comando.NumeroDocumento}'.");

        if (comando.TipoDocumento.Equals("Cedula", StringComparison.OrdinalIgnoreCase)
            && !ValidadorCedula.EsValida(comando.NumeroDocumento))
            return DomainError.Invalid("La cédula ecuatoriana no es válida.");

        Direccion? direccion = null;
        if (!string.IsNullOrWhiteSpace(comando.Calle) && !string.IsNullOrWhiteSpace(comando.Ciudad))
            direccion = new Direccion(comando.Calle, comando.NumeroCalle, comando.Ciudad, comando.Provincia ?? "No especificada");

        Genero? genero = Enum.TryParse<Genero>(comando.Genero, true, out var g) ? g : null;

        try
        {
            // Secuencia persistente por sucursal: el incremento queda en el
            // ChangeTracker y se confirma junto con el cliente en un solo
            // SaveChanges. El índice UNIQUE de NumeroCliente es la red final.
            var secuencial = await _secuencias.SiguienteAsync(sucursal.Id, ct);
            var numeroCliente = GeneradorNumeroCliente.Generar(sucursal.Codigo, secuencial);

            var duplicado = await _clientes.ObtenerPorNumeroClienteAsync(numeroCliente, ct);
            if (duplicado is not null)
                return DomainError.Conflict($"Ya existe un cliente con el número '{numeroCliente}'.");

            var cliente = Cliente.Crear(
                numeroCliente,
                comando.NumeroDocumento,
                tipoDoc,
                comando.Nombres,
                comando.Apellidos,
                comando.SucursalId,
                _fecha.Hoy,
                comando.UsuarioId.Trim(),
                direccion: direccion,
                comando.FechaNacimiento,
                genero,
                comando.Telefono,
                comando.Email,
                comando.Celular,
                comando.Observaciones);

            cliente.EstablecerCreadoPor(comando.UsuarioId.Trim());
            await _clientes.AgregarAsync(cliente, ct);
            await _unitOfWork.GuardarCambiosAsync(ct);

            return cliente.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
