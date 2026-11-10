using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// El estado del producto distingue lo que aún no opera de lo que una persona retiró. Un producto nace sin habilitar; el
/// sistema, al detectar que opera sin roles, lo deja otra vez sin habilitar (pendiente); una persona lo desactiva y entonces
/// no está pendiente de nada. Rige igual para ahorro, crédito y aporte.
/// </summary>
public sealed class EstadoProductoTests
{
    /// <summary>Operaciones comunes de los tres productos, para probar la misma regla en cada uno.</summary>
    public sealed record Producto(
        Func<EstadoProducto> Estado, Func<bool> Activo, Action Habilitar, Action<string?, bool> Desactivar);

    private static Producto DeAhorro()
    {
        var p = ProductoAhorro.Crear("Vista", "VIST", TipoProductoAhorro.Vista, 2m);
        return new(() => p.Estado, () => p.Activo, p.Habilitar, (m, f) => p.Desactivar(m, f));
    }

    private static Producto DeCredito()
    {
        var p = ProductoCredito.Crear("Consumo", 18m, 100m, 5000m, 24);
        return new(() => p.Estado, () => p.Activo, p.Habilitar, (m, f) => p.Desactivar(m, f));
    }

    private static Producto DeAporte()
    {
        var p = ProductoAporte.Crear("Certificados", 10m);
        return new(() => p.Estado, () => p.Activo, p.Habilitar, (m, f) => p.Desactivar(m, f));
    }

    public static TheoryData<string> Tipos => ["Ahorro", "Crédito", "Aporte"];

    private static Producto Nuevo(string tipo) => tipo switch
    {
        "Ahorro" => DeAhorro(),
        "Crédito" => DeCredito(),
        _ => DeAporte()
    };

    [Theory, MemberData(nameof(Tipos))]
    public void Nuevo_NaceSinHabilitar(string tipo)
    {
        var p = Nuevo(tipo);

        Assert.Equal(EstadoProducto.SinHabilitar, p.Estado());
        Assert.False(p.Activo());
    }

    [Theory, MemberData(nameof(Tipos))]
    public void Habilitar_LoDejaActivo(string tipo)
    {
        var p = Nuevo(tipo);

        p.Habilitar();

        Assert.Equal(EstadoProducto.Activo, p.Estado());
        Assert.True(p.Activo());
    }

    [Theory, MemberData(nameof(Tipos))]
    public void DesactivarUnActivo_PorUnaPersona_LoDejaDesactivado(string tipo)
    {
        var p = Nuevo(tipo);
        p.Habilitar();

        p.Desactivar("Fuera de vigencia", false);

        Assert.Equal(EstadoProducto.Desactivado, p.Estado());
        Assert.False(p.Activo());
    }

    [Theory, MemberData(nameof(Tipos))]
    public void DesactivarUnActivo_PorFaltaDeRoles_LoDejaSinHabilitar(string tipo)
    {
        var p = Nuevo(tipo);
        p.Habilitar();

        p.Desactivar("Faltan los roles", true);

        Assert.Equal(EstadoProducto.SinHabilitar, p.Estado());
    }

    [Theory, MemberData(nameof(Tipos))]
    public void UnaPersonaPuedeDescartarUnProductoQueNuncaSeHabilito(string tipo)
    {
        var p = Nuevo(tipo);

        p.Desactivar("Creado por error", false);

        Assert.Equal(EstadoProducto.Desactivado, p.Estado());
    }

    [Theory, MemberData(nameof(Tipos))]
    public void ElSistema_NoPisaLoQueUnaPersonaDesactivo(string tipo)
    {
        var p = Nuevo(tipo);
        p.Habilitar();
        p.Desactivar("Fuera de vigencia", false);

        p.Desactivar("Faltan los roles", true);

        Assert.Equal(EstadoProducto.Desactivado, p.Estado());
    }

    [Theory, MemberData(nameof(Tipos))]
    public void HabilitarUnDesactivado_LoVuelveActivoYLimpiaLaMarca(string tipo)
    {
        var p = Nuevo(tipo);
        p.Habilitar();
        p.Desactivar("Fuera de vigencia", false);

        p.Habilitar();
        Assert.Equal(EstadoProducto.Activo, p.Estado());

        // Ya no hay marca de la persona: si el sistema lo retira por falta de roles vuelve a ser pendiente.
        p.Desactivar("Faltan los roles", true);
        Assert.Equal(EstadoProducto.SinHabilitar, p.Estado());
    }

    [Fact]
    public void DesactivarDosVeces_NoRepiteElEvento()
    {
        var ahorro = ProductoAhorro.Crear("Vista", "VIST", TipoProductoAhorro.Vista, 2m);
        ahorro.Habilitar();
        ahorro.Desactivar("Motivo");
        ahorro.LimpiarEventos();

        ahorro.Desactivar("Motivo");

        Assert.Empty(ahorro.Eventos);
    }
}
