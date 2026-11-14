using System.Text.Json;
using System.Text.Json.Nodes;
internal static class Phase8
{
    private static readonly JsonSerializerOptions Options=new(){WriteIndented=true};
    public static async Task PrepareAsync(string manifestPath,string output)
    {
        SQLitePCL.Batteries_V2.Init();Directory.CreateDirectory(output);
        var m=JsonNode.Parse(await File.ReadAllTextAsync(manifestPath))!;
        if(m["FaseCompletada"]!.GetValue<int>()!=7||m["Destino"]!.GetValue<string>()!=Phase4.Canonical)throw new InvalidOperationException("Se requiere fase 7 de Desarrollo.");
        var folder=Path.Combine(Path.GetDirectoryName(Phase4.Canonical)!,"escenarios","100-socios-v1","fase8-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
        var before=Path.Combine(folder,"antes.db");await Phase4.Copy(Phase4.Canonical,before);
        var rehearsal=Path.Combine(folder,"ensayo.db");await Phase4.Copy(before,rehearsal);m["CopiaEnsayo"]=rehearsal;
        File.Copy(m["MapaCreditosActual"]!.GetValue<string>(),Path.Combine(output,"creditos-validados.json"),true);
        File.Copy(m["MapaAhorrosActual"]!.GetValue<string>(),Path.Combine(output,"base-ahorros.json"),true);
        File.Copy(m["MapaCasosManuales"]!.GetValue<string>(),Path.Combine(output,"casos-manuales.json"),true);
        await File.WriteAllTextAsync(Path.Combine(output,"manifiesto-ensayo.json"),m.ToJsonString(Options));
        await File.WriteAllTextAsync(Path.Combine(output,"preflight.json"),JsonSerializer.Serialize(new{Origen=Phase4.Canonical,RespaldoAntes=before,CopiaEnsayo=rehearsal,HuellasAntes=await Phase4.Fingerprint(before),RevisionSoloEnCopia=true},Options));
        Console.WriteLine("Fase 8: copia creada sin modificar Desarrollo ni consumir sus casos manuales.");
    }
    public static async Task VerifyAsync(string output)
    {
        SQLitePCL.Batteries_V2.Init();
        using var p=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(output,"preflight.json")));
        var before=JsonSerializer.Deserialize<SortedDictionary<string,string>>(p.RootElement.GetProperty("HuellasAntes").GetRawText())!;
        var after=await Phase4.Fingerprint(Phase4.Canonical);
        var different=before.Keys.Union(after.Keys).Where(k=>before.GetValueOrDefault(k)!=after.GetValueOrDefault(k)).ToArray();
        await File.WriteAllTextAsync(Path.Combine(output,"origen-verificado.json"),JsonSerializer.Serialize(new{Validado=different.Length==0,TablasComparadas=after.Count,TablasDiferentes=different,CasosManualesSinConsumir=different.Length==0,NoSeInstalaLaCopiaConOperacionesDeRevision=true},Options));
        if(different.Length>0)throw new InvalidOperationException("Desarrollo recibió cambios durante la revisión: "+string.Join(", ",different));
        Console.WriteLine("Las tablas de Desarrollo siguen iguales; los ensayos no consumieron sus casos reservados.");
    }
}
