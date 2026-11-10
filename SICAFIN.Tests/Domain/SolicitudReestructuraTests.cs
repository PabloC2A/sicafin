using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Personal;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.Domain;

/// <summary>Solicitud de reestructura: validaciones, aprobación, rechazo y aplicación.</summary>
public sealed class SolicitudReestructuraTests
{

    private static SolicitudReestructura NuevaSolicitud() =>
        SolicitudReestructura.Solicitar(Guid.CreateVersion7(), TipoReestructura.ExtensionPlazo,
            3, 0, null, "Apoyo", "OFICIAL1", new DateOnly(2026, 2, 1));

    [Fact]
    public void Reestructura_Solicitar_Validaciones_Lanza()
    {
        Assert.Contains("El crédito es obligatorio", Assert.Throws<DomainException>(() => SolicitudReestructura.Solicitar(Guid.Empty,
            TipoReestructura.ExtensionPlazo, 3, 0, null, "M", "O", new DateOnly(2026, 2, 1))).Message);
        Assert.Contains("Los meses no pueden ser negativos", Assert.Throws<DomainException>(() => SolicitudReestructura.Solicitar(Guid.CreateVersion7(),
            TipoReestructura.ExtensionPlazo, -1, 0, null, "M", "O", new DateOnly(2026, 2, 1))).Message);
        Assert.Contains("La extensión exige meses extra", Assert.Throws<DomainException>(() => SolicitudReestructura.Solicitar(Guid.CreateVersion7(),
            TipoReestructura.ExtensionPlazo, 0, 0, null, "M", "O", new DateOnly(2026, 2, 1))).Message);
        Assert.Contains("La gracia exige meses de gracia", Assert.Throws<DomainException>(() => SolicitudReestructura.Solicitar(Guid.CreateVersion7(),
            TipoReestructura.PeriodoGracia, 0, 0, null, "M", "O", new DateOnly(2026, 2, 1))).Message);
        Assert.Contains("La tasa debe estar entre", Assert.Throws<DomainException>(() => SolicitudReestructura.Solicitar(Guid.CreateVersion7(),
            TipoReestructura.ExtensionPlazo, 3, 0, 150m, "M", "O", new DateOnly(2026, 2, 1))).Message);
        Assert.Contains("El motivo es obligatorio", Assert.Throws<DomainException>(() => SolicitudReestructura.Solicitar(Guid.CreateVersion7(),
            TipoReestructura.ExtensionPlazo, 3, 0, null, "  ", "O", new DateOnly(2026, 2, 1))).Message);
        Assert.Contains("El solicitante es obligatorio", Assert.Throws<DomainException>(() => SolicitudReestructura.Solicitar(Guid.CreateVersion7(),
            TipoReestructura.ExtensionPlazo, 3, 0, null, "M", "  ", new DateOnly(2026, 2, 1))).Message);
    }

    [Fact]
    public void Reestructura_Aprobar_SinAprobador_Lanza()
    {
        var s = NuevaSolicitud();
        Assert.Contains("El aprobador es obligatorio", Assert.Throws<DomainException>(() => s.Aprobar("  ", new DateOnly(2026, 2, 2))).Message);
    }

    [Fact]
    public void Reestructura_Rechazar_OkConMotivo()
    {
        var s = NuevaSolicitud();
        s.Rechazar("Sin sustento", "GERENTE1");
        Assert.Equal(EstadoSolicitudReestructura.Rechazada, s.Estado);
        Assert.Equal("Sin sustento", s.MotivoRechazo);
        Assert.Equal("GERENTE1", s.ModificadoPor);
    }

    [Fact]
    public void Reestructura_Rechazar_Errores_Lanza()
    {
        var s = NuevaSolicitud();
        Assert.Contains("El motivo del rechazo es obligatorio", Assert.Throws<DomainException>(() => s.Rechazar("  ", "GERENTE1")).Message);
        Assert.Contains("El usuario que rechaza es obligatorio", Assert.Throws<DomainException>(() => s.Rechazar("Motivo", "  ")).Message);
        s.Aprobar("GERENTE1", new DateOnly(2026, 2, 2));
        Assert.Contains("Solo se rechazan solicitudes pendientes", Assert.Throws<DomainException>(() => s.Rechazar("Tarde", "GERENTE1")).Message);
    }

    [Fact]
    public void Reestructura_MarcarAplicada_Errores_Lanza()
    {
        var s = NuevaSolicitud();
        Assert.Contains("Solo se aplican solicitudes aprobadas", Assert.Throws<DomainException>(() => s.MarcarAplicada("GERENTE1")).Message);
        s.Aprobar("GERENTE1", new DateOnly(2026, 2, 2));
        Assert.Contains("El usuario que aplica es obligatorio", Assert.Throws<DomainException>(() => s.MarcarAplicada("  ")).Message);
    }
}
