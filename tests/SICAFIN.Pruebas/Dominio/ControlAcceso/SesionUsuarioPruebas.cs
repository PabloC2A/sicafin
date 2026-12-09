using System.Security.Cryptography;
using System.Text;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;


namespace SICAFIN.Pruebas.Dominio.SeguridadAuditoriaYDatosPersonales;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-31")]
public sealed class SesionUsuarioPruebas
{
    [Fact]
    [Trait("Criterio", "SCRUM-31/CA-1")]
    public void CrearExitosa_ConHuellaIndependiente_CreaRegistroExito()
    {
        var sesionId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var huella = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes("secreto-aleatorio-256-bits")));

        var res = SesionUsuario.CrearExitosa(
            sesionId,
            usuarioId,
            new DateTimeOffset(2026, 11, 27, 8, 0, 0, TimeSpan.Zero),
            "192.168.1.50",
            "Caja-Ventanilla-1",
            huella);

        Assert.True(res.EsExito);
        Assert.Equal(ResultadoSesion.Exito, res.Valor.Resultado);
        Assert.Equal("EXITO", res.Valor.ResultadoComoTexto());
        Assert.Equal(huella, res.Valor.HuellaToken);
        Assert.Null(res.Valor.FinUtc);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-31/CA-7")]
    public void CrearExitosa_CuandoHuellaEsSha256DeSesionId_RechazaConEAud006()
    {
        var sesionId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var huellaProhibida = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(sesionId.ToString("D"))));

        var res = SesionUsuario.CrearExitosa(
            sesionId,
            usuarioId,
            new DateTimeOffset(2026, 11, 27, 8, 0, 0, TimeSpan.Zero),
            "192.168.1.50",
            "Caja-Ventanilla-1",
            huellaProhibida);

        Assert.True(res.EsFallo);
        Assert.Equal("E-AUD-006", res.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-31/CA-2")]
    public void CrearFallidaYBloqueo_OmitenHuellaToken()
    {
        var usuarioId = Guid.CreateVersion7();
        var ahora = new DateTimeOffset(2026, 11, 27, 8, 5, 0, TimeSpan.Zero);

        var fallo = SesionUsuario.CrearFallida(Guid.CreateVersion7(), usuarioId, ahora, "10.0.0.10", "Caja-2");
        var bloqueo = SesionUsuario.CrearBloqueo(Guid.CreateVersion7(), usuarioId, ahora, "10.0.0.10", "Caja-2");

        Assert.True(fallo.EsExito);
        Assert.Equal("FALLO", fallo.Valor.ResultadoComoTexto());
        Assert.Null(fallo.Valor.HuellaToken);

        Assert.True(bloqueo.EsExito);
        Assert.Equal("BLOQUEO", bloqueo.Valor.ResultadoComoTexto());
        Assert.Null(bloqueo.Valor.HuellaToken);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-31/CA-3")]
    public void Cerrar_SesionAbierta_PermiteCierreUnicoYRechazaFechaAnterior()
    {
        var inicio = new DateTimeOffset(2026, 11, 27, 8, 0, 0, TimeSpan.Zero);
        var huella = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes("token-valido-123")));
        var sesion = SesionUsuario.CrearExitosa(Guid.CreateVersion7(), Guid.CreateVersion7(), inicio, "127.0.0.1", "Caja-1", huella).Valor;

        var anterior = sesion.Cerrar(inicio.AddMinutes(-1));
        Assert.True(anterior.EsFallo);
        Assert.Equal("E-SEG-FECHA-INVALIDA", anterior.Error.Codigo);

        var cierreOk = sesion.Cerrar(inicio.AddMinutes(31));
        Assert.True(cierreOk.EsExito);
        Assert.Equal(inicio.AddMinutes(31), sesion.FinUtc);

        var segundoCierre = sesion.Cerrar(inicio.AddMinutes(32));
        Assert.True(segundoCierre.EsFallo);
        Assert.Equal("E-AUD-003", segundoCierre.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-31/CA-7")]
    public void CrearExitosa_ParaUsuarioSistema_RechazaConEAud005()
    {
        var huella = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes("token-sistema")));

        var res = SesionUsuario.CrearExitosa(
            Guid.CreateVersion7(),
            Usuario.UsuarioSistemaId,
            new DateTimeOffset(2026, 11, 27, 8, 0, 0, TimeSpan.Zero),
            "127.0.0.1",
            "Servidor",
            huella);

        Assert.True(res.EsFallo);
        Assert.Equal("E-AUD-005", res.Error.Codigo);
    }
}
