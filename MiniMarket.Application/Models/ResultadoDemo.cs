namespace MiniMarket.Application.Models;

public class ResultadoDemo
{
    public bool Exitoso { get; set; }

    // El Admin de la tienda creada, para iniciarle la sesión
    public string? UsuarioId { get; set; }
    public List<string> Errores { get; set; } = new();

    public static ResultadoDemo Ok(string usuarioId) => new() { Exitoso = true, UsuarioId = usuarioId };

    public static ResultadoDemo Fallo(string error) => new() { Errores = { error } };
}