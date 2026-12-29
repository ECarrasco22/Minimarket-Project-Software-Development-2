using System;

public class Tienda
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;

    // Solo dígitos: 9 si es RNC, 11 si es cédula
    public string? Rnc { get; set; }
    public string? Direccion { get; set; }
    public string? Telefono { get; set; }

    // Tienda de un visitante que prueba el sistema. Se borra sola a las 24 horas
    public bool EsDemo { get; set; }
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
}