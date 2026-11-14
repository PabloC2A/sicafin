using System.Globalization;

namespace SICAFIN.Domain.Catalogos;

/// <summary>CRON numérico de cinco campos, o seis con segundos; listas, rangos y pasos.</summary>
public sealed class ExpresionCron
{
    private readonly HashSet<int>[] _fields;
    private readonly bool _anyDay, _anyWeekday;
    public bool ConSegundos { get; }
    public ExpresionCron(string expression)
    {
        var parts = (expression ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length is not (5 or 6)) throw new FormatException("CRON requiere cinco campos, o seis con segundos.");
        ConSegundos = parts.Length == 6;
        var offset = ConSegundos ? 1 : 0;
        _fields = new HashSet<int>[6];
        _fields[0] = ConSegundos ? Parse(parts[0], 0, 59) : [0];
        var limits = new[] { (0, 59), (0, 23), (1, 31), (1, 12), (0, 7) };
        for (var i = 0; i < 5; i++) _fields[i + 1] = Parse(parts[i + offset], limits[i].Item1, limits[i].Item2);
        if (_fields[5].Remove(7)) _fields[5].Add(0);
        _anyDay = parts[2 + offset].StartsWith('*'); _anyWeekday = parts[4 + offset].StartsWith('*');
    }
    public bool Coincide(DateTime local)
    {
        var day = _fields[3].Contains(local.Day); var weekday = _fields[5].Contains((int)local.DayOfWeek);
        var days = _anyDay || _anyWeekday ? day && weekday : day || weekday;
        return (!ConSegundos || _fields[0].Contains(local.Second)) && _fields[1].Contains(local.Minute)
            && _fields[2].Contains(local.Hour) && _fields[4].Contains(local.Month) && days;
    }
    private static HashSet<int> Parse(string field, int min, int max)
    {
        var result = new HashSet<int>();
        int Number(string text) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : throw new FormatException("Campo CRON inválido.");
        foreach (var item in field.Split(','))
        {
            var stepParts = item.Split('/');
            if (stepParts.Length > 2) throw new FormatException("Paso CRON inválido.");
            var step = stepParts.Length == 2 ? Number(stepParts[1]) : 1;
            if (step < 1 || step > max - min + 1) throw new FormatException("Paso CRON fuera de rango.");
            var range = stepParts[0].Split('-');
            if (range.Length > 2) throw new FormatException("Rango CRON inválido.");
            var start = range[0] == "*" ? min : Number(range[0]);
            var end = range[0] == "*" ? max : range.Length == 2 ? Number(range[1]) : stepParts.Length == 2 ? max : start;
            if (start < min || end > max || start > end || (range[0] == "*" && range.Length != 1)) throw new FormatException("Campo CRON fuera de rango.");
            for (var value = start; value <= end; value += step) result.Add(value);
        }
        if (result.Count == 0) throw new FormatException("Campo CRON vacío.");
        return result;
    }
}
