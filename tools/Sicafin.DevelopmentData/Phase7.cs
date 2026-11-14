using System.Text.Json;
using System.Text.Json.Nodes;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Common;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Services;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Creditos;
using SICAFIN.Infrastructure;
using SICAFIN.Infrastructure.Persistence;

internal static partial class Phase7
{
    private static readonly JsonSerializerOptions Options=new(){WriteIndented=true};
    private const string FeeName="Emisión de estado de cuenta";
    private const string RequestReason="Revisión de ampliación de plazo por variación estacional de ingresos del negocio";
    private sealed class Clock(DateOnly date):IFechaOperativa
    {public DateOnly Hoy=>date;public DateTime Ahora=>date.ToDateTime(TimeOnly.FromDateTime(DateTime.Now),DateTimeKind.Local);}
    public static async Task PrepareAsync(string manifestPath,string output)
    {
        SQLitePCL.Batteries_V2.Init();Directory.CreateDirectory(output);
        var m=JsonNode.Parse(await File.ReadAllTextAsync(manifestPath))!;
        if(m["FaseCompletada"]!.GetValue<int>()!=6||m["Destino"]!.GetValue<string>()!=Phase4.Canonical)throw new InvalidOperationException("Se requiere fase 6 de Desarrollo.");
        var folder=Path.Combine(Path.GetDirectoryName(Phase4.Canonical)!,"escenarios","100-socios-v1","fase7-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
        var before=Path.Combine(folder,"antes.db");await Phase4.Copy(Phase4.Canonical,before);
        var rehearsal=Path.Combine(folder,"ensayo.db");await Phase4.Copy(before,rehearsal);m["CopiaEnsayo"]=rehearsal;
        await File.WriteAllTextAsync(Path.Combine(output,"manifiesto-ensayo.json"),m.ToJsonString(Options));
        await File.WriteAllTextAsync(Path.Combine(output,"preflight.json"),JsonSerializer.Serialize(new{Origen=Phase4.Canonical,RespaldoAntes=before,CopiaEnsayo=rehearsal,HuellasAntes=await Phase4.Fingerprint(before),InstalacionPermitida=true,AmpliacionIncremental=true},Options));
        Console.WriteLine("Copia incremental de Desarrollo preparada; no se reconstruyen ni reemplazan sus operaciones anteriores.");
    }
    public static async Task RunAsync(string manifestPath,string output)
    {
        var m=JsonNode.Parse(await File.ReadAllTextAsync(manifestPath))!;
        var path=m["CopiaEnsayo"]!.GetValue<string>();
        var scenario=Path.Combine(Path.GetDirectoryName(Phase4.Canonical)!,"escenarios","100-socios-v1");
        if(!Path.GetFullPath(path).StartsWith(scenario+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)||Path.GetFullPath(path)==Phase4.Canonical)throw new InvalidOperationException("Solo se opera sobre copia de Desarrollo.");
        var today=DateOnly.FromDateTime(DateTime.Now);
        if(today!=DateOnly.Parse(m["FechaOperativaEntrega"]!.GetValue<string>(),System.Globalization.CultureInfo.InvariantCulture))throw new InvalidOperationException("Revisar el corte antes de avanzar la fecha del escenario.");
        using var boot=Bootstrapper.Iniciar(["--environment","Development","--Serilog:MinimumLevel:Default","Warning"],rutaDbOverride:path,claveDbOverride:RutaBaseDatos.ClaveCifrado("Development"),rutaLogsOverride:Path.Combine(output,"logs"),configureServicesOverride:s=>s.AddSingleton<IFechaOperativa>(new Clock(today)));
        var credentials=JsonSerializer.Deserialize<Dictionary<string,string>>(await File.ReadAllTextAsync(m["CredencialesLocales"]!.GetValue<string>()))!;
        async Task<T> Read<T>(Func<SicafinDbContext,Task<T>> query){using var scope=boot.Services.CreateScope();return await query(scope.ServiceProvider.GetRequiredService<SicafinDbContext>());}
        async Task<Resultado<T>> Try<T>(IRequest<Resultado<T>> command,string actor="valeria.rios")
        {
            using var scope=boot.Services.CreateScope();var mediator=scope.ServiceProvider.GetRequiredService<IMediator>();
            var login=await mediator.Send(new AutenticarUsuario(actor,credentials[actor]));if(!login.EsExitoso)throw new InvalidOperationException("No se pudo ingresar: "+actor);
            scope.ServiceProvider.GetRequiredService<SesionActual>().Iniciar(login.Valor);return await mediator.Send(command);
        }
        async Task<T> Send<T>(IRequest<Resultado<T>> command,string actor="valeria.rios")
        {var result=await Try(command,actor);if(!result.EsExitoso)throw new InvalidOperationException(command.GetType().Name+": "+string.Join("; ",result.Errores.Select(e=>e.Mensaje)));return result.Valor;}
        var roster=JsonSerializer.Deserialize<Phase2.Person[]>(await File.ReadAllTextAsync("docs/datos-desarrollo/fase-2/padron.json"))!;
        var clients=await Read(db=>db.Clientes.AsNoTracking().ToListAsync());
        Guid Person(int i)=>clients.Single(c=>c.NumeroDocumento==roster.Single(p=>p.Escenario==$"S{i:000}").Documento).Id;
        var savingsMap=JsonNode.Parse(await File.ReadAllTextAsync(m["MapaAhorrosActual"]!.GetValue<string>()))!;
        var loanMap=JsonNode.Parse(await File.ReadAllTextAsync(m["MapaCreditosActual"]!.GetValue<string>()))!;
        Guid Savings(string key)=>savingsMap["Cuentas"]!.AsArray().Single(c=>c!["Key"]!.GetValue<string>()==key)!["Id"]!.GetValue<Guid>();
        Guid Loan(string key)=>loanMap["Casos"]!.AsArray().Single(c=>c!["Key"]!.GetValue<string>()==key)!["Id"]!.GetValue<Guid>();
        foreach(var i in new[]{96,97,98,99,100})
        {
            var id=Person(i);var current=await Read(db=>db.Clientes.AsNoTracking().SingleAsync(c=>c.Id==id));
            var target=i<=98?EstadoCliente.Retirado:EstadoCliente.Cerrado;
            if(current.Estado==target)continue;
            if(i<=98)await Send(new RetirarCliente(id,"valeria.rios","Retiro voluntario por cambio de residencia y ausencia de productos abiertos"));
            else await Send(new CerrarCliente(id,"valeria.rios","Cierre solicitado tras finalizar los productos de ahorro"));
        }
        var fee=await Read(db=>db.Cargos.AsNoTracking().SingleOrDefaultAsync(c=>c.Nombre==FeeName));
        var feeId=fee?.Id??await Send(new CrearCargo(FeeName,2m,"Ahorro","FechaEspecifica","valeria.rios",CuentaIngresoCodigo:"5.4.90.05.01"));
        foreach(var (key,date) in new[]{("V007",today),("V008",today.AddDays(7)),("V060",today.AddDays(-1))})
        {
            var id=Savings(key);var existing=await Read(db=>db.CargosCuentaAhorro.AsNoTracking().SingleOrDefaultAsync(c=>c.CuentaId==id&&c.CargoId==feeId&&c.FechaVencimiento==date));
            var assigned=existing?.Id??await Send(new AsignarCargoACuentaAhorro(id,feeId,"valeria.rios",FechaVencimiento:date));
            if(key=="V007"&&existing?.Estado!=EstadoCargoCuenta.Pagado)await Send(new PagarCargoCuentaAhorro(assigned,"valeria.rios"));
        }
        var creditId=Loan("C035");
        if(!await Read(db=>db.SolicitudesReestructura.AnyAsync(s=>s.CreditoId==creditId&&s.Motivo==RequestReason)))
            await Send(new SolicitarReestructura(creditId,TipoReestructura.ExtensionPlazo,3,0,null,RequestReason,"lucia.santillan"),"lucia.santillan");
        var beforeNegative=await Phase4.Fingerprint(path);
        var zero=Savings("V060");var zeroFee=await Read(db=>db.CargosCuentaAhorro.Where(c=>c.CuentaId==zero&&c.CargoId==feeId).Select(c=>c.Id).SingleAsync());
        var rejected=await Try(new PagarCargoCuentaAhorro(zeroFee,"valeria.rios"));if(rejected.EsExitoso)throw new InvalidOperationException("Se cobró un cargo sin fondos.");
        var closed=await Try(new CerrarCliente(Person(1),"valeria.rios","Verificación de salvaguarda de productos"));if(closed.EsExitoso)throw new InvalidOperationException("Se cerró un socio con obligaciones.");
        var afterNegative=await Phase4.Fingerprint(path);
        if(beforeNegative.Any(p=>p.Key is not ("Usuarios" or "AuditoriaComandos")&&afterNegative[p.Key]!=p.Value))throw new InvalidOperationException("Un rechazo modificó datos operativos.");
        await ValidateAsync(m,output,path,today,Person,Savings,Loan,feeId,boot.Services);
        Console.WriteLine("Fase 7 validada: estados especiales, cargos y reservas operables; libro, caja y contabilidad conciliados.");
    }
}
