namespace MiniMarket.Web.Helpers
{
    public static class FechaExtensions
    {
        // Las fechas se guardan en UTC. República Dominiacana es UTC-4 todo el añ
        public static DateTime AHoraLocal(this DateTime utc) => utc.AddHours(-4);
    }
}
