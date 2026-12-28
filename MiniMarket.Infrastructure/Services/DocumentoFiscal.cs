namespace MiniMarket.Infrastructure.Services;

internal static class DocumentoFiscal
{
    // Quita guiones y espacios. Devuelve null si no es un RNC (9 dígitos) ni una cédula (11)
    public static string? Limpiar(string? texto)
    {
        var numeros = texto?.Replace("-", "").Replace(" ", "");

        return numeros is { Length: 9 or 11 } && numeros.All(char.IsAsciiDigit) ? numeros : null;
    }

    // La fecha de hoy en República Dominicana, para revisar vencimientos
    public static DateOnly Hoy() => DateOnly.FromDateTime(DateTime.UtcNow.AddHours(-4));
}