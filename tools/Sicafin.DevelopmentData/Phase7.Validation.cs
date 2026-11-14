using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Creditos;
using SICAFIN.Infrastructure.Persistence;

internal static partial class Phase7
{
    private static async Task ValidateAsync(JsonNode m,string output,string path,DateOnly today,Func<int,Guid> person,Func<string,Guid> savings,Func<string,Guid> loan,Guid fee,IServiceProvider services)
    {
        using var scope=services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
        var clients=await db.Clientes.AsNoTracking().ToListAsync();
        var accounts=await db.CuentasAhorro.AsNoTracking().AsSplitQuery().Include(c=>c.Movimientos).Include(c=>c.Retenciones).ToListAsync();
        var ledger=await db.AsientosContables.AsNoTracking().Include(a=>a.Partidas).ToListAsync();
        var turns=await db.TurnosCaja.AsNoTracking().Include(t=>t.Movimientos).ToListAsync();
        var shares=await db.CuentasAporte.AsNoTracking().Include(a=>a.Movimientos).ToListAsync();
        var charges=await db.CargosCuentaAhorro.AsNoTracking().Include(c=>c.Abonos).Where(c=>c.CargoId==fee).ToListAsync();
        if(clients.Count!=100||accounts.Count!=100||shares.Count!=60||await db.Creditos.CountAsync()!=70)throw new InvalidOperationException("Cambió el tamaño del escenario.");
        var states=clients.GroupBy(c=>c.Estado.ToString()).ToDictionary(g=>g.Key,g=>g.Count());
        foreach(var (state,count) in new[]{("Activo",82),("Pendiente",6),("Rechazado",4),("Suspendido",3),("Retirado",3),("Cerrado",2)})
            if(states.GetValueOrDefault(state)!=count)throw new InvalidOperationException("Distribución de socios incorrecta.");
        foreach(var client in clients.Where(c=>c.Estado is EstadoCliente.Retirado or EstadoCliente.Cerrado))
            if(accounts.Any(a=>a.ClienteId==client.Id&&a.EstaVigente)||shares.Any(a=>a.ClienteId==client.Id&&a.EstaActiva)||await db.Creditos.AnyAsync(c=>c.ClienteId==client.Id&&(c.Estado==EstadoCredito.Activo||c.Estado==EstadoCredito.Solicitado||c.Estado==EstadoCredito.Aprobado)))
                throw new InvalidOperationException("Socio terminado conserva productos abiertos.");
        var active=accounts.Where(a=>a.EstaActiva&&!a.EsPlazoFijo).ToArray();
        if(active.Count(a=>a.Actividad==ActividadDeCuenta.Inactiva)!=10||active.Count(a=>a.Actividad==ActividadDeCuenta.Dormida)!=4||accounts.Count(a=>a.Estado==EstadoCuentaAhorro.Cerrada&&a.Actividad==ActividadDeCuenta.Abandonada)!=1)throw new InvalidOperationException("Actividad de ahorros incorrecta.");
        var retained=accounts.Single(a=>a.Id==savings("V010"));var released=accounts.Single(a=>a.Id==savings("V013"));
        if(!accounts.Single(a=>a.Id==savings("V011")).BloqueoDeDebitos||!accounts.Single(a=>a.Id==savings("V012")).BloqueoDeCreditos||retained.FondosRetenidos!=150m||released.FondosRetenidos!=0||!released.Retenciones.Any(r=>r.FechaLiberacion.HasValue))throw new InvalidOperationException("Faltan restricciones o retenciones separadas.");
        if(charges.Count!=3||charges.Single(c=>c.CuentaId==savings("V007")).Estado!=EstadoCargoCuenta.Pagado||charges.Single(c=>c.CuentaId==savings("V008")).FechaVencimiento<=today||accounts.Single(c=>c.Id==savings("V060")).Saldo!=0m||charges.Single(c=>c.CuentaId==savings("V060")).MontoPendiente!=2m)throw new InvalidOperationException("Cargos de revisión incompletos.");
        if(accounts.Sum(a=>a.Saldo)!=m["SaldoAhorros"]!.GetValue<decimal>()-2m||ledger.Count!=m["Conteos"]!["Asientos"]!.GetValue<int>()+1)throw new InvalidOperationException("El único nuevo cobro no concilia.");
        foreach(var account in accounts)
        {
            decimal balance=0;
            foreach(var movement in account.Movimientos.OrderBy(v=>v.Fecha).ThenBy(v=>v.Id))
            {balance+=movement.Tipo.EsCredito()?movement.Monto:-movement.Monto;if(balance!=movement.SaldoPosterior||!ledger.Any(a=>a.GrupoTransaccionId==movement.OperacionId))throw new InvalidOperationException("Libro sin saldo corriente o sin asiento.");}
            if(balance!=account.Saldo)throw new InvalidOperationException("Saldo de cuenta incoherente.");
        }
        if(ledger.Any(a=>a.Partidas.Sum(p=>p.Debe)!=a.Partidas.Sum(p=>p.Haber)))throw new InvalidOperationException("Asiento desbalanceado.");
        var cash=ledger.SelectMany(a=>a.Partidas).Where(p=>p.CuentaCodigo=="1.1.01.05.01").Sum(p=>p.Debe-p.Haber);
        if(cash!=m["EfectivoCajas"]!.GetValue<decimal>()||cash!=turns.Where(t=>t.EstaAbierto).Sum(t=>t.SaldoSistema)||turns.Count(t=>t.EstaAbierto)!=2)throw new InvalidOperationException("Cambió el efectivo reservado de caja.");
        foreach(var (product,code) in new[]{("Ahorro Solidario","2.1.01.35.01"),("Ahorro Programado","2.1.01.35.02"),("DPF Horizonte 90","2.1.03.15.01"),("DPF Horizonte 180","2.1.03.20.01")})
        {
            var productId=await db.ProductosAhorro.Where(p=>p.Nombre==product).Select(p=>p.Id).SingleAsync();
            if(accounts.Where(a=>a.ProductoAhorroId==productId).Sum(a=>a.Saldo)!=ledger.SelectMany(a=>a.Partidas).Where(p=>p.CuentaCodigo==code).Sum(p=>p.Haber-p.Debe))throw new InvalidOperationException("Pasivo de ahorro sin conciliación.");
        }
        var creditHash=await Phase3.CreditFingerprintAsync(db);var shareHash=Phase3.ShareFingerprint(shares);
        if(creditHash!=m["HuellaCreditos"]!.GetValue<string>()||shareHash!=m["HuellaAportes"]!.GetValue<string>())throw new InvalidOperationException("Créditos o aportes cambiaron respecto al punto de partida.");
        var oldSavings=JsonNode.Parse(await File.ReadAllTextAsync(m["MapaAhorrosActual"]!.GetValue<string>()))!;
        foreach(var row in oldSavings["Cuentas"]!.AsArray())
        {var id=row!["Id"]!.GetValue<Guid>();var a=accounts.Single(a=>a.Id==id);if(a.Saldo!=row["Saldo"]!.GetValue<decimal>()-(id==savings("V007")?2m:0m))throw new InvalidOperationException("Cambió una cuenta fuera del cargo previsto.");row["Saldo"]=a.Saldo;row["SaldoDisponible"]=a.SaldoDisponible;}
        var financial=Phase3.FinancialIdentity(accounts,ledger,turns);
        oldSavings["HuellaFinanciera"]=financial;oldSavings["Destino"]=path;oldSavings["SaldoAhorros"]=accounts.Sum(a=>a.Saldo);oldSavings["Conteos"]!["Asientos"]=ledger.Count;oldSavings["Conteos"]!["Movimientos"]=accounts.Sum(a=>a.Movimientos.Count);
        await File.WriteAllTextAsync(Path.Combine(output,"fase7-rehearsal.json"),oldSavings.ToJsonString(Options));
        File.Copy(m["MapaCreditosActual"]!.GetValue<string>(),Path.Combine(output,"creditos-validados.json"),true);File.Copy(m["MapaAportesActual"]!.GetValue<string>(),Path.Combine(output,"aportes-validados.json"),true);
        var restructuring=await db.SolicitudesReestructura.AsNoTracking().SingleAsync(s=>s.CreditoId==loan("C035")&&s.Motivo==RequestReason);
        if(restructuring.Estado!=EstadoSolicitudReestructura.Solicitada)throw new InvalidOperationException("La reestructura de revisión se consumió.");
        var cases=new List<object>();
        void Reserve(string action,int member,Guid id,string number,string screen,string actor,decimal? balance=null)
        {var c=clients.Single(c=>c.Id==person(member));cases.Add(new{Accion=action,Socio=c.Nombres+" "+c.Apellidos,c.NumeroDocumento,ClienteId=c.Id,EntidadId=id,Numero=number,Pantalla=screen,Usuario=actor,Saldo=balance});}
        void ReserveSavings(string action,int member,string key,string screen,string actor)
        {var a=accounts.Single(c=>c.Id==savings(key));Reserve(action,member,a.Id,a.NumeroCuenta,screen,actor,a.Saldo);}
        Reserve("Aprobar socio",83,person(83),clients.Single(c=>c.Id==person(83)).NumeroCliente,"Socios › Solicitudes","valeria.rios");
        ReserveSavings("Activar cuenta aprobada",25,"R005","Ahorros › Solicitudes","valeria.rios");
        ReserveSavings("Depositar",15,"V015","Ficha de ahorro › Depositar","mariana.ponce");
        ReserveSavings("Retirar",16,"V016","Ficha de ahorro › Retirar","mariana.ponce");
        var share=shares.Single(a=>a.ClienteId==person(43));Reserve("Pagar dividendo",43,share.Id,share.NumeroCuenta,"Aportes › Mantenimiento","diego.cedeno",share.ExcedentePorPagar);
        var credit=await db.Creditos.AsNoTracking().SingleAsync(c=>c.Id==loan("C026"));Reserve("Cobrar cuota",26,credit.Id,credit.NumeroCredito,"Créditos › Cobro","mariana.ponce",credit.SaldoCapital);
        ReserveSavings("Liquidar DPF vencido",6,"D006","Ficha de ahorro › Liquidar DPF","andres.jaramillo");
        var review=await db.Creditos.AsNoTracking().SingleAsync(c=>c.Id==loan("C035"));Reserve("Revisar reestructura pendiente",35,restructuring.Id,review.NumeroCredito,"Créditos › Cartera › Reestructura","esteban.alcivar");
        var hashes=await Phase4.Fingerprint(path);var operational=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(hashes.Where(p=>p.Key is not ("Usuarios" or "AuditoriaComandos")))));
        var reportPath=Path.Combine(output,"casos-manuales.json");
        if(File.Exists(reportPath)) {using var previous=JsonDocument.Parse(await File.ReadAllTextAsync(reportPath));if(previous.RootElement.GetProperty("HuellaOperativa").GetString()!=operational)throw new InvalidOperationException("La repetición cambió datos operativos.");}
        await File.WriteAllTextAsync(reportPath,JsonSerializer.Serialize(new{Validado=true,Corte=today,EstadosSocios=states,Casos=cases,HuellaOperativa=operational,ReestructuraId=restructuring.Id,
            Restricciones=new{Debitos=savings("V011"),Creditos=savings("V012"),RetencionVigente=retained.Id,RetencionLiberada=released.Id},
            Cargos=charges.Select(c=>new{c.Id,c.CuentaId,c.Nombre,c.Estado,c.MontoPendiente,c.FechaVencimiento}),CasosNoConsumidos=true,CreditosYAportesSinCambios=true,UnicoCargoCobrado=2m},Options));
    }
}
