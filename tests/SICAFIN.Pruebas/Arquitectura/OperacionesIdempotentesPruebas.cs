using System.Reflection;
using SICAFIN.Aplicacion.Aprobaciones;
using SICAFIN.Aplicacion.CajaOperativa;
using SICAFIN.Aplicacion.Contabilidad;
using SICAFIN.Aplicacion.Credito;
using SICAFIN.Aplicacion.Socios;
using SICAFIN.Aplicacion.Tesoreria;
using SICAFIN.Contratos.Comun;

namespace SICAFIN.Pruebas.Arquitectura;

[Trait("Categoria", "Arquitectura")]
public sealed class OperacionesIdempotentesPruebas
{
    [Fact]
    public void TodasLasClavesDeOperacionesIdempotentes_CoincidenConConstantesDeAplicacion()
    {
        var serviciosAplicacion = new[]
        {
            typeof(ServicioCobrarCuotaDeCredito),
            typeof(ServicioCobrarCargoDelSocio),
            typeof(ServicioAprobarOperacionConDobleFirma),
            typeof(ServicioHacerArqueoSorpresivo),
            typeof(ServicioAplicarOrdenJudicialACuenta),
            typeof(ServicioRegistrarEmpleadoOProveedor),
            typeof(ServicioAnalizarCapacidadDePago),
            typeof(ServicioRegistrarNotaDeDebitoODeCredito),
            typeof(ServicioRegistrarOrdenDePago),
            typeof(ServicioRegistrarOrdenDeIngreso),
        };

        var clavesAplicacion = serviciosAplicacion
            .SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
            .Where(f => f.IsLiteral && !f.IsInitOnly && f.FieldType == typeof(string))
            .Select(f => (string)f.GetRawConstantValue()!)
            .ToHashSet(StringComparer.Ordinal);

        var clavesContratos = typeof(OperacionesIdempotentes)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral && !f.IsInitOnly && f.FieldType == typeof(string))
            .Select(f => (Nombre: f.Name, Valor: (string)f.GetRawConstantValue()!))
            .ToArray();

        Assert.NotEmpty(clavesContratos);
        foreach (var (nombre, valor) in clavesContratos)
        {
            Assert.True(
                clavesAplicacion.Contains(valor),
                $"La clave contractual OperacionesIdempotentes.{nombre} ('{valor}') no coincide con ninguna constante persistida en SICAFIN.Aplicacion.");
        }
    }
}
