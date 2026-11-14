using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Personal.Comandos;
using SICAFIN.Application.Productos.Consultas;

internal sealed partial class Phase1
{
    private async Task<object> ValidateAsync(string destination, string credentialPath)
    {
        var logins = new List<object>();
        foreach (var person in Staff)
        {
            await LoginAsync(person.Code);
            if (session.Rol != person.Role) throw new InvalidOperationException("El rol de " + person.Code + " no coincide.");
            logins.Add(new { Usuario = person.Code, Nombre = session.Nombres, Rol = session.Rol, IngresoVerificado = true });
        }
        var agency = await ReadAsync(db => db.Sucursales.SingleAsync(s => s.Codigo == "01"));
        var denial = await SendAsync(new CrearCaja("Ventanilla de autorización", agency.Id, session.Codigo));
        if (denial.EsExitoso || !denial.Errores.Any(e => e.Codigo == "FORBIDDEN"))
            throw new InvalidOperationException("El usuario de consulta pudo modificar cajas.");
        await LoginAsync(Actor);
        var staff = await ReadAsync(db => db.Personal.AsNoTracking().OrderBy(p => p.Nombres).ToListAsync());
        if (staff.Count != 7 || staff.Any(p => !p.UsuarioId.HasValue)) throw new InvalidOperationException("Faltan vínculos de usuarios y personal.");
        var adminEmployee = staff.Single(p => p.Nombres == "Valeria");
        var cashierEmployee = staff.Single(p => p.Nombres == "Mariana");
        var duplicate = await SendAsync(new VincularUsuarioPersonal(adminEmployee.Id, cashierEmployee.UsuarioId!.Value, Actor));
        if (duplicate.EsExitoso) throw new InvalidOperationException("Se permitió vincular el mismo usuario a dos empleados.");
        var pending = await DoAsync(new ListarProductosPendientesDeHabilitar());
        if (pending.Count != 0) throw new InvalidOperationException("Quedaron productos pendientes de habilitar.");
        var counts = await ReadAsync(async db => new
        {
            Usuarios = await db.Usuarios.CountAsync(), Roles = await db.Roles.CountAsync(), Personal = await db.Personal.CountAsync(),
            Agencias = await db.Sucursales.CountAsync(), Cajas = await db.Cajas.CountAsync(), CuentasContables = await db.CuentasContables.CountAsync(),
            Periodos = await db.PeriodosContables.CountAsync(), ProductosAhorro = await db.ProductosAhorro.CountAsync(),
            CuentasManualesAdministrativas = await db.CuentasContables.CountAsync(c => c.Posteable && c.PermiteAsientoManual),
            ProductosCredito = await db.ProductosCredito.CountAsync(), ProductosAporte = await db.ProductosAporte.CountAsync(),
            Socios = await db.Clientes.CountAsync(), CuentasAhorro = await db.CuentasAhorro.CountAsync(),
            CuentasAporte = await db.CuentasAporte.CountAsync(), Creditos = await db.Creditos.CountAsync(),
            Turnos = await db.TurnosCaja.CountAsync(), Asientos = await db.AsientosContables.CountAsync(),
            MediosPago = await db.MediosPago.CountAsync(), ActividadesFinancieras = await db.MapeosActividadFinanciera.CountAsync(),
            Canastas = await db.CanastasMora.CountAsync(), Rangos = await db.RangosMora.CountAsync(), Cargos = await db.Cargos.CountAsync(),
            MapeosAhorro = await db.MapeosRolProducto.CountAsync(), MapeosCredito = await db.MapeosRolCredito.CountAsync(),
            MapeosAporte = await db.MapeosRolAporte.CountAsync()
        });
        if (counts.Usuarios != 8 || counts.Cajas != 2 || counts.ProductosAhorro != 4 || counts.ProductosCredito != 3 || counts.ProductosAporte != 1
            || counts.CuentasManualesAdministrativas != 2 || counts.Socios != 0 || counts.CuentasAhorro != 0 || counts.CuentasAporte != 0 || counts.Creditos != 0 || counts.Turnos != 0 || counts.Asientos != 0)
            throw new InvalidOperationException("Los conteos no corresponden exclusivamente a fase 1.");
        var products = await ReadAsync(async db => new
        {
            Ahorro = await db.ProductosAhorro.AsNoTracking().Select(p => new { p.Id, p.Nombre, p.NombreCorto, p.TasaInteresAnual, p.PlazoMeses, p.Activo, p.RetieneImpuesto }).ToListAsync(),
            Credito = await db.ProductosCredito.AsNoTracking().Select(p => new { p.Id, p.Nombre, p.TasaInteresAnual, p.MontoMinimo, p.MontoMaximo, p.PlazoMaximoMeses, p.Activo, p.DevengaInteres }).ToListAsync(),
            Aporte = await db.ProductosAporte.AsNoTracking().Select(p => new { p.Id, p.Nombre, p.ValorNominal, p.Activo }).ToListAsync()
        });
        if (products.Ahorro.Any(p => !p.Activo) || products.Credito.Any(p => !p.Activo) || products.Aporte.Any(p => !p.Activo))
            throw new InvalidOperationException("Hay productos inactivos.");
        var ranges = await ReadAsync(db => db.RangosMora.AsNoTracking().Where(r => r.Codigo.StartsWith("CG")).OrderBy(r => r.DiasDesde).ToListAsync());
        foreach (var days in new[] { 0, 1, 7, 8, 30, 31, 60, 61, 90, 91, 180, 181, 1000 })
            if (ranges.Count(r => r.Cubre(days)) != 1) throw new InvalidOperationException("Canasta incompleta o superpuesta en " + days + " días.");
        var pendingMigrations = await ReadAsync(async db => (await db.Database.GetPendingMigrationsAsync()).ToArray());
        if (pendingMigrations.Length != 0) throw new InvalidOperationException("Hay migraciones pendientes.");
        return new
        {
            Version = "100-socios-v1-fase1", Entorno = "Development", Destino = destination, Validado = true,
            Conteos = counts, Productos = products, Accesos = logins, CredencialesLocales = credentialPath,
            PersonalVinculado = staff.Select(p => new { p.Id, p.Nombres, p.Apellidos, p.UsuarioId, p.EsOficialCredito }),
            PermisoConsultaRestringido = true, UsuarioNoSeVinculaDosVeces = true, ProductosPendientes = pending.Count,
            CanastaCompletaSinTraslapes = true, InicioHistoria = start, FechaCortePropuesta = cut,
            NotaTasas = "Valores sintéticos del escenario; no son tarifas comerciales ni determinación de impuestos o provisiones normativas.",
            SinSociosNiOperacionesFinancieras = true, FechaUtc = DateTime.UtcNow
        };
    }
}
