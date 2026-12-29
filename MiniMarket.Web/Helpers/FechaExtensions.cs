namespace MiniMarket.Web.Helpers
{
    public static class FechaExtensions
    {
        // Las fechas se guardan en UTC. República Dominicana es UTC-4 todo el año
        public static DateTime AHoraLocal(this DateTime utc) => utc.AddHours(-4);

        // Las 12:00 a. m. de hoy en República Dominicana, expresadas en UTC
        public static DateTime InicioDeHoyUtc() => DateTime.UtcNow.AHoraLocal().Date.AddHours(4);

        // Lo mismo, para cualquier día
        public static DateTime InicioEnUtc(this DateOnly dia) => dia.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(4);
    }
}