using System;
using System.Collections.Generic;
using SICAFIN.Application.Clientes.Dtos;

namespace SICAFIN.Desktop.Navigation.Services;

public sealed record AhorroRegistroContext(SocioOperativoDto Socio, Guid ProductoId);

public sealed partial class NavigationStore
{
    // Intención temporal, sin crear una cuenta ni modificar el estado del socio.
    private readonly Dictionary<(string Usuario, Guid Socio), Guid> _ahorrosRegistro = [];
    public void PrepararAhorroRegistro(string usuario, Guid socio, Guid producto) => _ahorrosRegistro[(usuario, socio)] = producto;
    public Guid? ObtenerAhorroRegistro(string usuario, Guid socio) => _ahorrosRegistro.TryGetValue((usuario, socio), out var producto) ? producto : null;
    public void CompletarAhorroRegistro(string usuario, Guid socio) => _ahorrosRegistro.Remove((usuario, socio));
}
