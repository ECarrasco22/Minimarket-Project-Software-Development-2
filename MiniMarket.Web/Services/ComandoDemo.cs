using System.Text;
using Microsoft.EntityFrameworkCore;
using MiniMarket.Infrastructure.Demo;
using MiniMarket.Infrastructure.Persistence;

namespace MiniMarket.Web.Services;

// Lo que se ve en la ventana negra al ejecutar el perfil "Cargar demo"
public static class ComandoDemo
{
    public const string Argumento = "--cargar-demo";

    public static async Task EjecutarAsync(IServiceProvider servicios)
    {
        Console.OutputEncoding = Encoding.UTF8;

        var db = servicios.GetRequiredService<AppDbContext>();
        var conexion = db.Database.GetDbConnection();

        Console.WriteLine();
        Console.WriteLine("CARGAR DATOS DE EJEMPLO");
        Console.WriteLine($"Servidor:      {conexion.DataSource}");
        Console.WriteLine($"Base de datos: {conexion.Database}");
        Console.WriteLine();
        Console.WriteLine("Se va a BORRAR TODO lo que hay en esa base de datos:");
        Console.WriteLine($"  {await db.Tiendas.CountAsync()} tiendas y {await db.Users.CountAsync()} usuarios, incluida tu cuenta");
        Console.WriteLine($"  {await db.Productos.IgnoreQueryFilters().CountAsync()} productos y {await db.Clientes.IgnoreQueryFilters().CountAsync()} clientes");
        Console.WriteLine($"  {await db.Ventas.IgnoreQueryFilters().CountAsync()} ventas y {await db.Compras.IgnoreQueryFilters().CountAsync()} compras");
        Console.WriteLine();
        Console.Write("Escribe BORRAR para continuar, o pulsa Enter para salir: ");

        if (Console.ReadLine()?.Trim() != "BORRAR")
        {
            Console.WriteLine("No se cambió nada.");
            return;
        }

        Console.Write("Contraseña para las cuentas de ejemplo (6 caracteres o más): ");
        var password = Console.ReadLine()?.Trim() ?? string.Empty;

        if (password.Length < 6)
        {
            Console.WriteLine("Es muy corta. No se cambió nada.");
            return;
        }

        try
        {
            var cargador = ActivatorUtilities.CreateInstance<CargadorDemo>(servicios);
            await cargador.CargarAsync(password, DateTime.UtcNow, Console.WriteLine);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Falló, y los datos de antes siguen como estaban: {ex.GetBaseException().Message}");
            return;
        }

        Console.WriteLine();
        Console.WriteLine("Listo. Entra con la contraseña que escribiste:");
        Console.WriteLine($"  Admin: {CargadorDemo.CorreoAdmin}");
        Console.WriteLine($"  Caja:  {CargadorDemo.CorreoManana} y {CargadorDemo.CorreoTarde}");
    }
}