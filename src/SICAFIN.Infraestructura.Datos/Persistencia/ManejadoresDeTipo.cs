using System.Data;
using System.Globalization;
using System.Runtime.CompilerServices;
using Dapper;
using SICAFIN.Dominio.Comun;


namespace SICAFIN.Infraestructura.Datos.Persistencia;

/// <summary>
/// Registro único de manejadores de tipo de Dapper para SQLite (U-01 CA-10, ADR-035):
/// <see cref="Guid"/> en 36 caracteres minúsculas, <see cref="DateOnly"/> como <c>yyyy-MM-dd</c>,
/// <see cref="DateTimeOffset"/> en UTC (<c>...Z</c>), <see cref="Dinero"/> y <see cref="Tasa"/> en
/// enteros <see cref="long"/>.
/// </summary>
public static class ManejadoresDeTipo
{
    private static readonly Lock Bloqueo = new();
    private static bool _registrados;

    /// <summary>Registro automático al cargar el ensamblado de datos.</summary>
#pragma warning disable CA2255 // Registro único de TypeHandlers Dapper al cargar la capa de datos
    [ModuleInitializer]
#pragma warning restore CA2255
    internal static void InicializarModulo() => Registrar();

    /// <summary>Registra los manejadores de tipo una sola vez de forma segura entre hilos.</summary>
    public static void Registrar()
    {
        if (_registrados)
        {
            return;
        }

        lock (Bloqueo)
        {
            if (_registrados)
            {
                return;
            }

            SqlMapper.RemoveTypeMap(typeof(Guid));
            SqlMapper.RemoveTypeMap(typeof(Guid?));
            SqlMapper.RemoveTypeMap(typeof(DateOnly));
            SqlMapper.RemoveTypeMap(typeof(DateOnly?));
            SqlMapper.RemoveTypeMap(typeof(DateTimeOffset));
            SqlMapper.RemoveTypeMap(typeof(DateTimeOffset?));
            SqlMapper.RemoveTypeMap(typeof(Dinero));
            SqlMapper.RemoveTypeMap(typeof(Dinero?));
            SqlMapper.RemoveTypeMap(typeof(Tasa));
            SqlMapper.RemoveTypeMap(typeof(Tasa?));
            SqlMapper.AddTypeHandler(new ManejadorGuid());
            SqlMapper.AddTypeHandler(new ManejadorDateOnly());
            SqlMapper.AddTypeHandler(new ManejadorDateTimeOffset());
            SqlMapper.AddTypeHandler(new ManejadorDinero());
            SqlMapper.AddTypeHandler(new ManejadorTasa());
            _registrados = true;
        }
    }

    private sealed class ManejadorGuid : SqlMapper.TypeHandler<Guid>
    {
        public override void SetValue(IDbDataParameter parameter, Guid value)
        {
            parameter.DbType = DbType.String;
            parameter.Value = value.ToString("D", CultureInfo.InvariantCulture);
        }

        public override Guid Parse(object value) => value switch
        {
            Guid guid => guid,
            string texto => Guid.ParseExact(texto, "D"),
            _ => Guid.Parse(Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty),
        };
    }

    private sealed class ManejadorDateOnly : SqlMapper.TypeHandler<DateOnly>
    {
        private const string Formato = "yyyy-MM-dd";

        public override void SetValue(IDbDataParameter parameter, DateOnly value)
        {
            parameter.DbType = DbType.String;
            parameter.Value = value.ToString(Formato, CultureInfo.InvariantCulture);
        }

        public override DateOnly Parse(object value) => value switch
        {
            DateOnly fecha => fecha,
            DateTime dt => DateOnly.FromDateTime(dt),
            string texto => DateOnly.ParseExact(texto, Formato, CultureInfo.InvariantCulture),
            _ => DateOnly.ParseExact(Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty, Formato, CultureInfo.InvariantCulture),
        };
    }

    private sealed class ManejadorDateTimeOffset : SqlMapper.TypeHandler<DateTimeOffset>
    {
        private const string Formato = "yyyy-MM-ddTHH:mm:ss.fffZ";

        public override void SetValue(IDbDataParameter parameter, DateTimeOffset value)
        {
            parameter.DbType = DbType.String;
            parameter.Value = value.ToUniversalTime().ToString(Formato, CultureInfo.InvariantCulture);
        }

        public override DateTimeOffset Parse(object value) => value switch
        {
            DateTimeOffset dto => dto.ToUniversalTime(),
            DateTime dt => new DateTimeOffset(DateTime.SpecifyKind(dt, DateTimeKind.Utc)),
            string texto => DateTimeOffset.Parse(texto, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal),
            _ => DateTimeOffset.Parse(Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal),
        };
    }

    private sealed class ManejadorDinero : SqlMapper.TypeHandler<Dinero>
    {
        public override void SetValue(IDbDataParameter parameter, Dinero value)
        {
            parameter.DbType = DbType.Int64;
            parameter.Value = value.Centavos;
        }

        public override Dinero Parse(object value) => value switch
        {
            Dinero dinero => dinero,
            long centavos => Dinero.DeCentavos(centavos),
            int centavos => Dinero.DeCentavos(centavos),
            _ => Dinero.DeCentavos(Convert.ToInt64(value, CultureInfo.InvariantCulture)),
        };
    }

    private sealed class ManejadorTasa : SqlMapper.TypeHandler<Tasa>
    {
        public override void SetValue(IDbDataParameter parameter, Tasa value)
        {
            parameter.DbType = DbType.Int64;
            parameter.Value = value.Millonesimas;
        }

        public override Tasa Parse(object value) => value switch
        {
            Tasa tasa => tasa,
            long millonesimas => Tasa.DeMillonesimas(millonesimas),
            int millonesimas => Tasa.DeMillonesimas(millonesimas),
            _ => Tasa.DeMillonesimas(Convert.ToInt64(value, CultureInfo.InvariantCulture)),
        };
    }
}
