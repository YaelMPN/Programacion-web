using System.Globalization;

namespace FacturPro.Api.Utils;

public static class TiempoMx
{
    private static readonly TimeZoneInfo ZonaCdmx = ResolverZonaHoraria();

    private static TimeZoneInfo ResolverZonaHoraria()
    {
        string[] ids = ["America/Mexico_City", "Central Standard Time (Mexico)"];
        foreach (var id in ids)
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (TimeZoneNotFoundException) { }
            catch (InvalidTimeZoneException) { }
        }

        return TimeZoneInfo.CreateCustomTimeZone(
            "America/Mexico_City",
            TimeSpan.FromHours(-6),
            "Hora del Centro de México",
            "CST");
    }

    public static DateTime Ahora()
    {
        var convertida = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, ZonaCdmx);
        return DateTime.SpecifyKind(convertida, DateTimeKind.Unspecified);
    }
}

public static class MonedaMx
{
    public static readonly CultureInfo Cultura = new("es-MX");

    public static string Formatear(decimal monto)
    {
        var signo = monto < 0 ? "-" : "";
        var absoluto = Math.Abs(monto);
        return $"{signo}${absoluto.ToString("#,0.00", Cultura)} MXN";
    }

    public static string FormatearCorto(decimal monto)
    {
        var signo = monto < 0 ? "-" : "";
        var absoluto = Math.Abs(monto);
        return $"{signo}${absoluto.ToString("#,0.00", Cultura)}";
    }
}
