using System.Reflection;
using SICAFIN.Contratos.Comun;
using SICAFIN.Escritorio.Pantallas;

namespace SICAFIN.Pruebas.Nucleo;

[Trait("Categoria", "Escritorio")]
public sealed class CatalogoPermisosEscritorioPruebas
{
    [Fact]
    public void Codigos_CoincidenExactamenteConLasConstantesContractuales()
    {
        var esperados = typeof(CatalogoPermisos).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(static campo => campo.IsLiteral && campo.FieldType == typeof(string))
            .Select(static campo => (string)campo.GetRawConstantValue()!)
            .Order(StringComparer.Ordinal)
            .ToArray();
        var actuales = CatalogoPermisosEscritorio.Codigos.Order(StringComparer.Ordinal).ToArray();

        Assert.Equal(esperados, actuales);
    }
}
