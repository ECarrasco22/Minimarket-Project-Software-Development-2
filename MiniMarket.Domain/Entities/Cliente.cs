namespace MiniMarket.Domain.Entities;

public class Cliente : EntidadDeTienda
{
    public string Nombre { get; set; } = string.Empty;
    public string? Telefono { get; set; }

    // Cédula (11 dígitos) o RNC (9 dígitos), sin guiones
    public string? Documento { get; set; }

    // Hasta cuánto se le fía. null = sin límite
    public decimal? LimiteCredito { get; set; }
    public bool Activo { get; set; } = true;
}