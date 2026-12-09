using System.Reflection;
using SICAFIN.Infraestructura.Datos.Seguridad;

namespace SICAFIN.Pruebas.ControlAcceso;

public sealed class DerivadorClavesPruebas
{
    [Theory]
    [InlineData(19455, false)]
    [InlineData(19456, true)]
    [InlineData(262144, true)]
    [InlineData(262145, false)]
    public void FormatoPhc_AceptaSoloMemoriaPermitida(int memoria, bool esperado)
    {
        var metodo = typeof(DerivadorClaves).GetMethod("IntentarParsearPhc", BindingFlags.Static | BindingFlags.NonPublic)!;
        var phc = $"$argon2id$v=19$m={memoria},t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";
        object?[] argumentos = [phc, 0, 0, 0, null, null];
        Assert.Equal(esperado, metodo.Invoke(null, argumentos));
    }

    [Fact]
    public void Derivacion_ConservaVerificacionDeClaveCorrectaEIncorrecta()
    {
        var derivador = new DerivadorClaves();
        var hash = derivador.Derivar("clave de prueba");
        Assert.True(derivador.Verificar("clave de prueba", hash));
        Assert.False(derivador.Verificar("otra clave", hash));
    }
}
