using System;

public class Tienda
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string? Direccion { get; set; }
    public string? Telefono { get; set; }
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
}
