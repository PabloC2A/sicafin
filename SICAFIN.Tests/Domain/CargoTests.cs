using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// Catálogo de cargos: una multa exige su cuenta de ingreso; en ahorros el momento fija cuándo se cobra, el porcentaje solo vale para retiro y falta de actividad, y los recurrentes llevan
/// calendario.
/// </summary>
public sealed class CargoTests
{
    private static Cargo Fijo(MomentoCargo momento, string nombre = "Cargo", decimal monto = 2.50m,
        int? mes = null, int? dia = null, int? intervalo = null) =>
        Cargo.Crear(nombre, monto, AplicaCargoA.Ahorro, momento, mesCobro: mes, diaCobro: dia, intervalo: intervalo);

    // ---- Momento y destino ---------------------------------------------------------------

    [Theory]
    [InlineData(MomentoCargo.FechaEspecifica)]
    [InlineData(MomentoCargo.ActivacionCuenta)]
    [InlineData(MomentoCargo.CierreCuenta)]
    [InlineData(MomentoCargo.Retiro)]
    [InlineData(MomentoCargo.SinActividad)]
    [InlineData(MomentoCargo.Sobregiro)]
    public void MomentosDeAhorro_SeAceptanParaAhorro(MomentoCargo momento)
    {
        var cargo = Fijo(momento);

        Assert.Equal(momento, cargo.Momento);
        Assert.True(cargo.Momento.EsMomentoDeAhorro());
        Assert.Null(cargo.MesCobro);
        Assert.Null(cargo.DiaCobro);
        Assert.Null(cargo.Intervalo);
    }

    [Theory]
    [InlineData(AplicaCargoA.Cliente)]
    [InlineData(AplicaCargoA.Credito)]
    public void MomentosDeAhorro_NoSeAceptanParaClientesNiCreditos(AplicaCargoA destino)
    {
        var ex = Assert.Throws<DomainException>(() =>
            Cargo.Crear("Comisión", 1m, destino, MomentoCargo.Retiro));

        Assert.Contains("solo corresponde a cargos de ahorros", ex.Message);
    }

    [Theory]
    [InlineData(AplicaCargoA.Cliente, MomentoCargo.Inscripcion)]
    [InlineData(AplicaCargoA.Cliente, MomentoCargo.Manual)]
    [InlineData(AplicaCargoA.Credito, MomentoCargo.Mora)]
    [InlineData(AplicaCargoA.Credito, MomentoCargo.Manual)]
    [InlineData(AplicaCargoA.Ahorro, MomentoCargo.Manual)]
    public void LosMomentosDeSiempreSiguenFuncionando(AplicaCargoA destino, MomentoCargo momento)
    {
        var cargo = Cargo.Crear("Cuota", 5m, destino, momento);

        Assert.Equal(TipoCalculoCargo.Fijo, cargo.TipoCalculo);
        Assert.Equal(5m, cargo.Monto);
    }

    // ---- Cálculo --------------------------------------------------------------------------

    [Theory]
    [InlineData(MomentoCargo.Retiro)]
    [InlineData(MomentoCargo.SinActividad)]
    public void Porcentaje_SoloParaRetiroYFaltaDeActividad(MomentoCargo momento)
    {
        var cargo = Cargo.Crear("Comisión", 2.5m, AplicaCargoA.Ahorro, momento,
            tipoCalculo: TipoCalculoCargo.PorcentajeDelMonto);

        Assert.Equal(TipoCalculoCargo.PorcentajeDelMonto, cargo.TipoCalculo);
        Assert.Equal(2.5m, cargo.Monto);
    }

    [Theory]
    [InlineData(MomentoCargo.ActivacionCuenta)]
    [InlineData(MomentoCargo.Mensual)]
    [InlineData(MomentoCargo.FechaEspecifica)]
    [InlineData(MomentoCargo.Sobregiro)]
    public void Porcentaje_EnOtrosMomentosDeAhorro_SeRechaza(MomentoCargo momento)
    {
        // El porcentaje solo se admite en el retiro y en la falta de actividad.
        var ex = Assert.Throws<DomainException>(() =>
            Cargo.Crear("Comisión", 2.5m, AplicaCargoA.Ahorro, momento,
                mesCobro: 1, diaCobro: 1, intervalo: 1, tipoCalculo: TipoCalculoCargo.PorcentajeDelMonto));

        Assert.Contains("porcentaje solo se admite", ex.Message);
    }

    [Fact]
    public void Porcentaje_NoSeAdmiteParaClientes()
    {
        var ex = Assert.Throws<DomainException>(() =>
            Cargo.Crear("Cuota", 2m, AplicaCargoA.Cliente, MomentoCargo.Manual,
                tipoCalculo: TipoCalculoCargo.PorcentajeDelMonto));

        Assert.Contains("porcentaje solo se admite", ex.Message);
    }

    // Cada valor se rechaza por SU regla: un solo Throws para todas pasaría aunque fallara cualquier otra validación.
    [Theory]
    [InlineData("0", "mayor a cero")]
    [InlineData("-1", "mayor a cero")]
    [InlineData("100.01", "no puede superar 100")]
    [InlineData("2.555", "máximo 2 decimales")]
    public void Porcentaje_FueraDeRangoOConMasDeDosDecimales_SeRechazaPorSuRegla(string porcentaje, string motivo)
    {
        var ex = Assert.Throws<DomainException>(() =>
            Cargo.Crear("Comisión", decimal.Parse(porcentaje, System.Globalization.CultureInfo.InvariantCulture),
                AplicaCargoA.Ahorro, MomentoCargo.Retiro, tipoCalculo: TipoCalculoCargo.PorcentajeDelMonto));

        Assert.Contains(motivo, ex.Message);
    }

    [Theory]
    [InlineData("0", "mayor a cero")]
    [InlineData("-5", "mayor a cero")]
    [InlineData("1.234", "máximo 2 decimales")]
    public void MontoFijo_DebeSerPositivoYConDosDecimales(string monto, string motivo)
    {
        var ex = Assert.Throws<DomainException>(() =>
            Fijo(MomentoCargo.Retiro, monto: decimal.Parse(monto, System.Globalization.CultureInfo.InvariantCulture)));

        Assert.Contains(motivo, ex.Message);
    }

    // ---- Calendario de los recurrentes -------------------------------------------------------

    [Fact]
    public void Anual_ExigeMesYDia()
    {
        var cargo = Fijo(MomentoCargo.Anual, mes: 12, dia: 31);

        Assert.Equal(12, cargo.MesCobro);
        Assert.Equal(31, cargo.DiaCobro);
        Assert.Null(cargo.Intervalo);
        Assert.Contains("mes (1 a 12) y el día",
            Assert.Throws<DomainException>(() => Fijo(MomentoCargo.Anual)).Message);
        Assert.Contains("mes (1 a 12) y el día",
            Assert.Throws<DomainException>(() => Fijo(MomentoCargo.Anual, mes: 12)).Message);
        Assert.Contains("mes (1 a 12) y el día",
            Assert.Throws<DomainException>(() => Fijo(MomentoCargo.Anual, dia: 5)).Message);
    }

    [Theory]
    [InlineData(0, 10, "mes (1 a 12) y el día")]
    [InlineData(13, 10, "mes (1 a 12) y el día")]
    [InlineData(2, 30, "no tiene día 30")]   // febrero no tiene día 30 (ni siquiera en año bisiesto)
    [InlineData(4, 31, "no tiene día 31")]
    [InlineData(1, 0, "mes (1 a 12) y el día")]
    public void Anual_ConUnaFechaInexistente_SeRechaza(int mes, int dia, string motivo)
    {
        var ex = Assert.Throws<DomainException>(() => Fijo(MomentoCargo.Anual, mes: mes, dia: dia));

        Assert.Contains(motivo, ex.Message);
    }

    [Fact]
    public void Anual_AdmiteElVeintinueveDeFebrero()
    {
        var cargo = Fijo(MomentoCargo.Anual, mes: 2, dia: 29);

        Assert.Equal(29, cargo.DiaCobro);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(12)]
    public void Mensual_ExigeIntervaloDeUnoADoceMeses(int intervalo)
    {
        var cargo = Fijo(MomentoCargo.Mensual, mes: 1, dia: 15, intervalo: intervalo);

        Assert.Equal(intervalo, cargo.Intervalo);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(13)]
    public void Mensual_ConIntervaloInvalido_SeRechaza(int? intervalo)
    {
        var ex = Assert.Throws<DomainException>(() =>
            Fijo(MomentoCargo.Mensual, mes: 1, dia: 15, intervalo: intervalo));

        Assert.Contains("intervalo de 1 a 12 meses", ex.Message);
    }

    [Fact]
    public void Mensual_ExigeMesYDia()
    {
        var ex = Assert.Throws<DomainException>(() => Fijo(MomentoCargo.Mensual, intervalo: 1));

        Assert.Contains("mes (1 a 12) y el día", ex.Message);
    }

    [Fact]
    public void Semanal_ExigeIntervaloYNoLlevaMesNiDia()
    {
        var cargo = Fijo(MomentoCargo.Semanal, intervalo: 2);

        Assert.Equal(2, cargo.Intervalo);
        Assert.Null(cargo.MesCobro);
        Assert.Null(cargo.DiaCobro);
        Assert.Contains("intervalo", Assert.Throws<DomainException>(() => Fijo(MomentoCargo.Semanal)).Message);
        Assert.Contains("intervalo",
            Assert.Throws<DomainException>(() => Fijo(MomentoCargo.Semanal, intervalo: 0)).Message);
        Assert.Contains("no lleva mes ni día",
            Assert.Throws<DomainException>(() => Fijo(MomentoCargo.Semanal, mes: 1, dia: 1, intervalo: 1)).Message);
    }

    [Fact]
    public void Semanal_AdmiteHastaElTopeDelIntervalo()
    {
        var cargo = Fijo(MomentoCargo.Semanal, intervalo: Cargo.MaximoIntervaloSemanal);

        Assert.Equal(Cargo.MaximoIntervaloSemanal, cargo.Intervalo);
    }

    [Theory]
    [InlineData(Cargo.MaximoIntervaloSemanal + 1)]
    [InlineData(1_000_000)]   // 7 × 1 000 000 días ya no cabe en una fecha
    [InlineData(int.MaxValue)]
    public void Semanal_ConIntervaloMayorAlTope_SeRechazaComoReglaDeNegocio(int intervalo)
    {
        // Sin tope, `7 * intervalo` desbordaba y AddDays lanzaba ArgumentOutOfRangeException al abrir las cuentas.
        var ex = Assert.Throws<DomainException>(() => Fijo(MomentoCargo.Semanal, intervalo: intervalo));

        Assert.Contains($"1 a {Cargo.MaximoIntervaloSemanal} semanas", ex.Message);
    }

    [Fact]
    public void ElCalendarioSeDescartaEnLosMomentosQueNoSeRepiten()
    {
        var cargo = Fijo(MomentoCargo.Retiro, mes: 3, dia: 4, intervalo: 5);

        Assert.Null(cargo.MesCobro);
        Assert.Null(cargo.DiaCobro);
        Assert.Null(cargo.Intervalo);
    }

    // ---- Cuenta de ingreso ---------------------------------------------------------------

    [Fact]
    public void CuentaDeIngreso_SeNormalizaYSeValida()
    {
        var cargo = Cargo.Crear("Mantenimiento", 1m, AplicaCargoA.Ahorro, MomentoCargo.Retiro,
            cuentaIngresoCodigo: " 5.4.90.05.15. ");

        Assert.Equal("5.4.90.05.15", cargo.CuentaIngresoCodigo);
        var ex = Assert.Throws<DomainException>(() =>
            Cargo.Crear("Mantenimiento", 1m, AplicaCargoA.Ahorro, MomentoCargo.Retiro, cuentaIngresoCodigo: "no-es-una-cuenta"));
        Assert.Contains("no es un código SEPS válido", ex.Message);
    }

    [Fact]
    public void Actualizar_CambiaElMontoYLaCuentaDeIngresoSinTocarLoDemas()
    {
        var cargo = Cargo.Crear("Mantenimiento", 1m, AplicaCargoA.Ahorro, MomentoCargo.Mensual,
            mesCobro: 1, diaCobro: 15, intervalo: 1, cuentaIngresoCodigo: "5.4.90.05.15");

        cargo.Actualizar(1.5m, descripcion: "Cuota mensual", cuentaIngresoCodigo: "5.4.90.05.20");

        Assert.Equal(1.5m, cargo.Monto);
        Assert.Equal("Cuota mensual", cargo.Descripcion);
        Assert.Equal("5.4.90.05.20", cargo.CuentaIngresoCodigo);
        Assert.Equal(15, cargo.DiaCobro);
        Assert.Equal(1, cargo.Intervalo);
        Assert.Equal(MomentoCargo.Mensual, cargo.Momento);
    }

    [Fact]
    public void Actualizar_ConTextoVacio_BorraLaCuentaDeIngreso()
    {
        var cargo = Cargo.Crear("Mantenimiento", 1m, AplicaCargoA.Ahorro, MomentoCargo.Retiro,
            cuentaIngresoCodigo: "5.4.90.05.15");

        cargo.Actualizar(1m, cuentaIngresoCodigo: "");

        Assert.Null(cargo.CuentaIngresoCodigo);
    }

    [Fact]
    public void Actualizar_ElCalendarioSoloVaConLosRecurrentes()
    {
        var retiro = Fijo(MomentoCargo.Retiro);
        var mensual = Fijo(MomentoCargo.Mensual, mes: 1, dia: 15, intervalo: 1);

        Assert.Contains("tiene calendario de cobro",
            Assert.Throws<DomainException>(() => retiro.Actualizar(2m, diaCobro: 10)).Message);

        mensual.Actualizar(2m, diaCobro: 28, intervalo: 3);
        Assert.Equal(28, mensual.DiaCobro);
        Assert.Equal(3, mensual.Intervalo);
        Assert.Equal(1, mensual.MesCobro);
        Assert.Contains("intervalo de 1 a 12 meses",
            Assert.Throws<DomainException>(() => mensual.Actualizar(2m, intervalo: 13)).Message);
    }

    // ---- ¿Se puede asignar a un producto o a una cuenta? -------------------------------------

    [Fact]
    public void ExigirAplicableAAhorro_RechazaInactivosYNoDeAhorros()
    {
        var inactivo = Fijo(MomentoCargo.Retiro, "Inactivo");
        inactivo.Desactivar();
        var deCredito = Cargo.Crear("Mora", 1m, AplicaCargoA.Credito, MomentoCargo.Mora);
        var inscripcionDeAhorro = Cargo.Crear("Inscripción", 1m, AplicaCargoA.Ahorro, MomentoCargo.Inscripcion);

        Assert.Contains("no está activo", Assert.Throws<DomainException>(inactivo.ExigirAplicableAAhorro).Message);
        Assert.Contains("no es un cargo de ahorros", Assert.Throws<DomainException>(deCredito.ExigirAplicableAAhorro).Message);
        Assert.Contains("no corresponde a una cuenta de ahorros",
            Assert.Throws<DomainException>(inscripcionDeAhorro.ExigirAplicableAAhorro).Message);
        Fijo(MomentoCargo.Manual).ExigirAplicableAAhorro();
    }

    // ---- Producto ↔ cargos -------------------------------------------------------------------

    private static ProductoAhorro Producto() =>
        ProductoAhorro.Crear("Vista", "VIST", TipoProductoAhorro.Vista, 2m);

    [Fact]
    public void Producto_AsociaYQuitaCargos()
    {
        var producto = Producto();
        var retiro = Fijo(MomentoCargo.Retiro, "Retiro");
        var activacion = Fijo(MomentoCargo.ActivacionCuenta, "Activación");

        producto.AsociarCargo(retiro, []);
        producto.AsociarCargo(activacion, [retiro]);

        Assert.Equal(2, producto.Cargos.Count);
        Assert.Contains(producto.Cargos, c => c.CargoId == retiro.Id);

        producto.QuitarCargo(retiro.Id);

        Assert.Single(producto.Cargos);
        Assert.Equal(activacion.Id, producto.Cargos[0].CargoId);
    }

    [Fact]
    public void Producto_NoAdmiteElMismoCargoDosVeces()
    {
        var producto = Producto();
        var retiro = Fijo(MomentoCargo.Retiro, "Retiro");
        producto.AsociarCargo(retiro, []);

        var ex = Assert.Throws<DomainException>(() => producto.AsociarCargo(retiro, [retiro]));

        Assert.Contains("ya está asociado", ex.Message);
        Assert.Single(producto.Cargos);
    }

    [Fact]
    public void Producto_AdmiteUnSoloCargoAnual()
    {
        var producto = Producto();
        var anual = Fijo(MomentoCargo.Anual, "Anual", mes: 12, dia: 31);
        var otroAnual = Fijo(MomentoCargo.Anual, "Anual 2", mes: 6, dia: 30);
        producto.AsociarCargo(anual, []);

        var ex = Assert.Throws<DomainException>(() => producto.AsociarCargo(otroAnual, [anual]));

        Assert.Contains("un solo cargo anual", ex.Message);
        Assert.Single(producto.Cargos);
    }

    [Fact]
    public void Producto_RechazaCargosInactivosOQueNoSonDeAhorros()
    {
        var producto = Producto();
        var inactivo = Fijo(MomentoCargo.Retiro, "Inactivo");
        inactivo.Desactivar();
        var deCliente = Cargo.Crear("Inscripción", 5m, AplicaCargoA.Cliente, MomentoCargo.Inscripcion);

        Assert.Contains("no está activo",
            Assert.Throws<DomainException>(() => producto.AsociarCargo(inactivo, [])).Message);
        Assert.Contains("no es un cargo de ahorros",
            Assert.Throws<DomainException>(() => producto.AsociarCargo(deCliente, [])).Message);
        Assert.Empty(producto.Cargos);
    }

    [Fact]
    public void Producto_QuitarUnCargoQueNoTiene_Lanza()
    {
        var ex = Assert.Throws<DomainException>(() => Producto().QuitarCargo(Guid.CreateVersion7()));

        Assert.Contains("no está asociado al producto", ex.Message);
    }

    // ---- Multa: su cobro es ingreso de la institución --------------------------------------

    [Fact]
    public void Multa_SinCuentaDeIngreso_Lanza()
    {
        var ex = Assert.Throws<DomainException>(() =>
            Cargo.Crear("Multa", 2m, AplicaCargoA.Cliente, MomentoCargo.Manual, esMulta: true));

        Assert.Contains("exige su cuenta de ingreso", ex.Message);
    }

    [Fact]
    public void UnCargoQueNoEsMulta_NoExigeLaCuenta()
    {
        var cargo = Cargo.Crear("Inscripción", 5m, AplicaCargoA.Cliente, MomentoCargo.Inscripcion);

        Assert.Null(cargo.CuentaIngresoCodigo);
    }

    [Fact]
    public void Multa_NoSeLeBorraLaCuenta()
    {
        var multa = Cargo.Crear("Multa", 2m, AplicaCargoA.Cliente, MomentoCargo.Manual, esMulta: true,
            cuentaIngresoCodigo: "5.4.90.05.10");

        var ex = Assert.Throws<DomainException>(() => multa.Actualizar(3m, cuentaIngresoCodigo: ""));

        Assert.Contains("no puede quedar sin su cuenta de ingreso", ex.Message);
        Assert.Equal("5.4.90.05.10", multa.CuentaIngresoCodigo);
    }
}
