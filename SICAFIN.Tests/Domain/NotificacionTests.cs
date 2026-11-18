using SICAFIN.Domain.Notificaciones;

namespace SICAFIN.Tests.Domain;

public sealed class NotificacionTests
{
    [Fact]
    public void Notificacion_Atajos_ArmanMensaje()
    {
        var suc = Guid.CreateVersion7();
        var n1 = Notificacion.CuotaVencida(suc, "CRE-01-1", 5, new DateOnly(2026, 3, 1));
        var n2 = Notificacion.CreditoPorAprobar(suc, "CRE-01-2", new DateOnly(2026, 3, 1));
        var n3 = Notificacion.TurnoSinCerrar(suc, new DateOnly(2026, 3, 1));

        Assert.Equal(TipoNotificacion.CuotaVencida, n1.Tipo);
        Assert.Equal(TipoNotificacion.CreditoPorAprobar, n2.Tipo);
        Assert.Equal(TipoNotificacion.TurnoSinCerrar, n3.Tipo);
        Assert.Contains("CRE-01-1", n1.Mensaje);
    }

    [Fact]
    public void CuotaVencida_DiasNegativos_Lanza()
    {
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() => Notificacion.CuotaVencida(
            Guid.CreateVersion7(), "CRE-01-000001", -1, new DateOnly(2026, 1, 5)));
    }

    [Fact]
    public void ProvisionGenerada_Atajo_ArmaMensaje()
    {
        var n = Notificacion.ProvisionGenerada(
            Guid.CreateVersion7(), "CRE-01-000001", "B1", new DateOnly(2026, 3, 31));

        Assert.Equal(TipoNotificacion.ProvisionGenerada, n.Tipo);
        Assert.Contains("CRE-01-000001", n.Mensaje);
        Assert.Contains("B1", n.Mensaje);
    }

    [Fact]
    public void Notificacion_MarcarLeida()
    {
        var n = Notificacion.Crear(Guid.CreateVersion7(), TipoNotificacion.CuotaVencida,
            "Cuota vencida CRE-01-1", new DateOnly(2026, 2, 10));
        Assert.False(n.Leida);
        n.MarcarLeida();
        Assert.True(n.Leida);
        var primeraLectura = n.LeidaEn;
        Assert.NotNull(primeraLectura);

        n.MarcarLeida();
        Assert.Equal(primeraLectura, n.LeidaEn);
    }

    [Fact]
    public void Notificacion_Crear_ValidaCamposObligatoriosYNormalizaIdsVacios()
    {
        var fecha = new DateOnly(2026, 2, 10);
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            Notificacion.Crear(Guid.Empty, TipoNotificacion.CuotaVencida, "msg", fecha));
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() =>
            Notificacion.Crear(Guid.CreateVersion7(), TipoNotificacion.CuotaVencida, "   ", fecha));

        var n = Notificacion.Crear(Guid.CreateVersion7(), TipoNotificacion.TurnoSinCerrar,
            " Alerta ", fecha, Guid.Empty, Guid.Empty);
        Assert.Equal("Alerta", n.Mensaje);
        Assert.Null(n.UsuarioDestinoId);
        Assert.Null(n.ReferenciaId);
    }
}
