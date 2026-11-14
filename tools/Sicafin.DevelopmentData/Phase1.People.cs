using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Personal.Comandos;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Domain.Seguridad;

internal sealed partial class Phase1
{
    private sealed record Person(string Code, string First, string Last, string Role, string Position, bool Officer = false);
    private static readonly Person[] Staff =
    [
        new("valeria.rios", "Valeria", "Ríos", "Administrador", "Coordinadora general"),
        new("diego.cedeno", "Diego", "Cedeño", "Contador", "Contador"),
        new("mariana.ponce", "Mariana", "Ponce", "Cajero", "Cajera principal"),
        new("andres.jaramillo", "Andrés", "Jaramillo", "Cajero", "Cajero de atención"),
        new("lucia.santillan", "Lucía", "Santillán", "Oficial de crédito", "Oficial de crédito", true),
        new("esteban.alcivar", "Esteban", "Alcívar", "Aprobador de crédito", "Responsable de aprobación", true),
        new("paola.velasco", "Paola", "Velasco", "Consulta", "Consulta y seguimiento")
    ];
    private async Task PrepareUsersAsync()
    {
        (string Name, string[] Permissions)[] roles =
        [
            ("Oficial de crédito", [Permisos.ClientesCrear, Permisos.ClientesEditar, Permisos.ClientesConsultar, Permisos.CreditosSolicitar, Permisos.CreditosConsultar, Permisos.AhorrosConsultar, Permisos.CatalogosConsultar]),
            ("Aprobador de crédito", [Permisos.ClientesConsultar, Permisos.ClientesAprobar, Permisos.CreditosAprobar, Permisos.CreditosDesembolsar, Permisos.CreditosConsultar, Permisos.AhorrosConsultar, Permisos.CatalogosConsultar, Permisos.ReportesVer]),
            ("Consulta", [Permisos.ClientesConsultar, Permisos.AhorrosConsultar, Permisos.CreditosConsultar, Permisos.ContabilidadConsultar, Permisos.CatalogosConsultar, Permisos.ReportesVer])
        ];
        foreach (var role in roles)
            if (!await ReadAsync(db => db.Roles.AnyAsync(r => r.Nombre == role.Name)))
                await DoAsync(new CrearRol(role.Name, "Funciones de " + role.Name.ToLowerInvariant(), role.Permissions, session.Codigo));
        foreach (var person in Staff)
        {
            var role = await ReadAsync(db => db.Roles.SingleAsync(r => r.Nombre == person.Role));
            if (!await ReadAsync(db => db.Usuarios.AnyAsync(u => u.Codigo == person.Code)))
                await DoAsync(new RegistrarUsuario(person.Code, person.First + " " + person.Last, credentials[person.Code], role.Id, session.Codigo));
        }
    }
    private async Task PrepareInstitutionAsync()
    {
        var agency = await ReadAsync(db => db.Sucursales.SingleAsync(s => s.Codigo == "01"));
        var config = await ReadAsync(db => db.Configuraciones.SingleAsync(c => c.Clave == "NOMBRE_CAJA"));
        if (config.Valor != "Caja de Ahorro Valle del Río") await DoAsync(new ActualizarConfiguracion("NOMBRE_CAJA", "Caja de Ahorro Valle del Río", Actor));
        config = await ReadAsync(db => db.Configuraciones.SingleAsync(c => c.Clave == "DIAS_GRACIA_MORA"));
        if (config.Valor != "0") await DoAsync(new ActualizarConfiguracion("DIAS_GRACIA_MORA", "0", Actor));
        for (var index = 0; index < Staff.Length; index++)
        {
            var person = Staff[index]; var cedula = Document(index);
            var existing = await ReadAsync(db => db.Personal.SingleOrDefaultAsync(p => p.Cedula == cedula));
            var id = existing?.Id ?? await DoAsync(new CrearPersonal(person.First, person.Last, cedula, $"099555{index + 1:0000}", agency.Id,
                person.Officer, Actor, person.Code + "@example.org", person.Position, start));
            var user = await ReadAsync(db => db.Usuarios.SingleAsync(u => u.Codigo == person.Code));
            if (existing?.UsuarioId != user.Id) await DoAsync(new VincularUsuarioPersonal(id, user.Id, Actor));
        }
        foreach (var name in new[] { "Ventanilla Principal", "Ventanilla Atención" })
            if (!await ReadAsync(db => db.Cajas.AnyAsync(c => c.Nombre == name)))
                await DoAsync(new CrearCaja(name, agency.Id, Actor, "Atención a socios", start));
        for (var month = new DateOnly(start.Year, start.Month, 1); month <= cut; month = month.AddMonths(1))
            if (!await ReadAsync(db => db.PeriodosContables.AnyAsync(p => p.Anio == month.Year && p.Mes == month.Month)))
                await DoAsync(new SICAFIN.Application.Contabilidad.Comandos.AbrirPeriodo(month.Year, month.Month, Actor));
    }
    private static string Document(int index)
    {
        var digits = $"091{70000 + index:000000}";
        var sum = digits.Select((digit, i) => (digit - '0') * (i % 2 == 0 ? 2 : 1)).Sum(n => n > 9 ? n - 9 : n);
        return digits + (10 - sum % 10) % 10;
    }
}
