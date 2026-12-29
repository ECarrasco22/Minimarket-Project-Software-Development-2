using MiniMarket.Domain.Entities;
using MiniMarket.Domain.Enums;
using static MiniMarket.Domain.Enums.TasaItbis;

namespace MiniMarket.Infrastructure.Demo;

// Un producto del catálogo, con lo que el simulador necesita para venderlo y reponerlo.
// Popularidad: cuántas veces sale comparado con los demás (0 = nadie lo compra).
// Maximo: cuántas unidades se lleva un cliente como mucho
public record ProductoDemo(Producto Producto, Suplidor Suplidor, double Popularidad, int Maximo);

// Lo que la tienda tiene antes de empezar a vender.
// Todo es inventado: ninguna persona, empresa ni teléfono es real,
// y las tasas de ITBIS son de ejemplo, no una referencia fiscal
public class CatalogoDemo
{
    public List<Categoria> Categorias { get; } = new();
    public List<Suplidor> Suplidores { get; } = new();
    public List<Cliente> Clientes { get; } = new();
    public List<ProductoDemo> Productos { get; } = new();

    public CatalogoDemo()
    {
        LlenarProductos();
        LlenarClientes();
    }

    private void LlenarProductos()
    {
        // Categoría, suplidor y sus productos:
        // nombre, costo, precio, tasa, popularidad y máximo por venta
        Grupo("Víveres y vegetales", "Finca Valle Hondo",
            ("Plátano verde (unidad)", 17, 25, Exento, 9, 8),
            ("Plátano maduro (unidad)", 17, 25, Exento, 5, 6),
            ("Yuca (libra)", 22, 35, Exento, 4, 5),
            ("Papa (libra)", 32, 48, Exento, 5, 4),
            ("Cebolla roja (libra)", 48, 70, Exento, 5, 3),
            ("Ajo (cabeza)", 14, 25, Exento, 5, 3),
            ("Ají cubanela (libra)", 45, 70, Exento, 3, 2),
            ("Tomate de ensalada (libra)", 35, 55, Exento, 4, 3),
            ("Limón (unidad)", 5, 10, Exento, 5, 8),
            ("Aguacate (unidad)", 35, 55, Exento, 4, 3),
            ("Guineo maduro (unidad)", 6, 10, Exento, 4, 8));

        Grupo("Granos y pastas", "Almacenes Tres Puentes",
            ("Arroz selecto (libra)", 32, 40, Exento, 9, 10),
            ("Arroz selecto 10 libras", 310, 375, Exento, 3, 1),
            ("Habichuelas rojas (libra)", 68, 90, Exento, 5, 3),
            ("Habichuelas negras (libra)", 62, 85, Exento, 2, 3),
            ("Guandules en lata 15 oz", 62, 85, General, 3, 2),
            ("Habichuelas en lata 15 oz", 58, 80, General, 3, 2),
            ("Espaguetis 400 g", 38, 55, General, 5, 3),
            ("Coditos 400 g", 38, 55, General, 2, 2),
            ("Avena en hojuelas 400 g", 65, 95, Exento, 3, 1),
            ("Harina de maíz 400 g", 32, 48, Exento, 2, 2),
            ("Harina de trigo (libra)", 26, 40, Exento, 2, 3));

        Grupo("Aceites y sazones", "Almacenes Tres Puentes",
            ("Aceite de soya 16 oz", 88, 115, Reducida, 5, 1),
            ("Aceite de soya 128 oz", 560, 680, Reducida, 1, 1),
            ("Azúcar crema (libra)", 32, 42, Reducida, 6, 4),
            ("Azúcar blanca (libra)", 38, 50, Reducida, 2, 3),
            ("Sal molida (libra)", 12, 20, General, 3, 2),
            ("Sazón completo en polvo 8 oz", 58, 85, General, 3, 1),
            ("Sazón líquido 10 oz", 42, 65, General, 3, 1),
            ("Cubito de pollo (unidad)", 6, 10, General, 7, 5),
            ("Pasta de tomate 8 oz", 38, 55, General, 5, 2),
            ("Salsa de tomate 14 oz", 78, 110, General, 2, 1),
            ("Mayonesa 8 oz", 78, 110, General, 2, 1),
            ("Vinagre blanco 16 oz", 28, 45, General, 1.5, 1),
            ("Orégano molido (sobre)", 10, 15, General, 2, 2));

        Grupo("Enlatados y conservas", "Almacenes Tres Puentes",
            ("Sardinas en salsa 15 oz", 72, 100, General, 3, 2),
            ("Atún en agua 5 oz", 62, 90, General, 3, 2),
            ("Maíz dulce en lata 15 oz", 58, 80, General, 2.5, 2),
            ("Salchichas en lata 5 oz", 38, 55, General, 4, 3),
            ("Leche evaporada 12 oz", 58, 80, Exento, 4, 2),
            ("Leche condensada 14 oz", 88, 120, General, 2, 1),
            ("Mermelada de guayaba 10 oz", 92, 135, General, 0.8, 1));

        Grupo("Lácteos y huevos", "Lácteos Loma Clara",
            ("Huevo (unidad)", 6, 9, Exento, 10, 12),
            ("Huevos (cartón de 30)", 178, 225, Exento, 2, 1),
            ("Leche entera 1 litro", 62, 80, Exento, 6, 2),
            ("Leche en polvo (sobre 120 g)", 72, 95, Exento, 5, 2),
            ("Queso de freír (libra)", 165, 225, Exento, 3, 2),
            ("Queso amarillo (libra)", 205, 275, General, 3, 1),
            ("Mantequilla 4 oz", 48, 70, Reducida, 3, 1),
            ("Yogur de fresa 8 oz", 34, 50, Reducida, 3, 3),
            ("Jugo de naranja 1 litro", 78, 110, General, 2, 1));

        Grupo("Embutidos y congelados", "Carnes El Mirador",
            ("Salami (libra)", 98, 140, General, 7, 2),
            ("Salami pequeño 8 oz", 58, 85, General, 4, 2),
            ("Jamón de sándwich (libra)", 145, 200, General, 2.5, 1),
            ("Salchichas para freír 10 unid.", 88, 125, General, 2, 1),
            ("Pollo fresco (libra)", 72, 90, Exento, 7, 5),
            ("Muslos de pollo congelados (libra)", 62, 80, Exento, 3, 4),
            ("Chuleta ahumada (libra)", 128, 175, General, 2, 2),
            ("Hielo en funda 5 libras", 28, 50, General, 5, 2));

        Grupo("Panadería y desayuno", "Panificadora Aurora Nueva",
            ("Pan de agua (unidad)", 7, 10, Exento, 10, 10),
            ("Pan sobao (unidad)", 9, 13, Exento, 7, 8),
            ("Pan de molde 20 oz", 92, 125, Exento, 3, 1),
            ("Café molido 1 libra", 285, 360, Reducida, 1.5, 1),
            ("Café molido (sobre 2 oz)", 38, 50, Reducida, 7, 2),
            ("Chocolate de mesa (barra)", 22, 35, Reducida, 3, 3),
            ("Galletas de soda (paquete)", 14, 20, General, 6, 4),
            ("Cereal de maíz 300 g", 135, 185, General, 1.5, 1),
            ("Bizcocho individual", 24, 35, General, 3, 2));

        Grupo("Bebidas", "Distribuidora Costa Serena",
            ("Refresco de cola 20 oz", 36, 50, General, 9, 3),
            ("Refresco de cola 2 litros", 82, 110, General, 5, 2),
            ("Refresco de uva 20 oz", 34, 50, General, 4, 2),
            ("Refresco de naranja 20 oz", 34, 50, General, 3, 2),
            ("Agua 16 oz", 10, 20, General, 9, 4),
            ("Botellón de agua 5 galones", 42, 65, General, 5, 2),
            ("Jugo en cajita 200 ml", 19, 30, General, 5, 4),
            ("Malta 12 oz", 38, 55, General, 4, 3),
            ("Bebida energizante 16 oz", 72, 105, General, 3, 2),
            ("Bebida hidratante 20 oz", 58, 85, General, 2, 2));

        Grupo("Cervezas y licores", "Licorera Punta Coral",
            ("Cerveza rubia 12 oz", 82, 110, General, 7, 6),
            ("Cerveza rubia grande 22 oz", 138, 180, General, 8, 5),
            ("Cerveza ligera 12 oz", 84, 115, General, 5, 6),
            ("Ron blanco 350 ml", 235, 315, General, 1.5, 1),
            ("Ron añejo 700 ml", 520, 675, General, 1.2, 1),
            ("Vino tinto de mesa 750 ml", 310, 430, General, 0.6, 1),
            ("Whisky 750 ml", 1180, 1500, General, 0.25, 1));

        Grupo("Dulces y picaderas", "Distribuidora Costa Serena",
            ("Papitas fritas 40 g", 24, 35, General, 7, 3),
            ("Platanitos 40 g", 20, 30, General, 5, 3),
            ("Maní salado (sobre)", 9, 15, General, 4, 3),
            ("Galletas rellenas (paquete)", 14, 20, General, 6, 3),
            ("Caramelo de menta (unidad)", 2, 5, General, 6, 8),
            ("Chicle (unidad)", 2, 5, General, 4, 5),
            ("Paleta (unidad)", 6, 10, General, 4, 4),
            ("Barra de chocolate 40 g", 34, 50, Reducida, 3, 2),
            ("Helado en vaso 4 oz", 32, 50, General, 3, 3));

        Grupo("Limpieza del hogar", "Comercial Brisa Limpia",
            ("Detergente en polvo 500 g", 58, 80, General, 5, 2),
            ("Jabón de cuaba (barra)", 26, 38, General, 5, 3),
            ("Cloro 1 litro", 32, 50, General, 4, 2),
            ("Desinfectante 1 litro", 62, 90, General, 3, 1),
            ("Lavaplatos líquido 500 ml", 68, 95, General, 3, 1),
            ("Esponja de fregar", 14, 25, General, 3, 2),
            ("Papel de aluminio 25 pies", 62, 90, General, 0.8, 1),
            ("Fundas de basura (paquete)", 48, 70, General, 3, 1),
            ("Escoba plástica", 128, 185, General, 0.4, 1),
            ("Suavizante de ropa 850 ml", 92, 130, General, 1.5, 1),
            ("Fósforos (cajita)", 5, 10, General, 3, 2),
            ("Velas (paquete)", 38, 60, General, 0.8, 1));

        Grupo("Cuidado personal", "Comercial Brisa Limpia",
            ("Papel higiénico (rollo)", 18, 28, General, 8, 4),
            ("Papel higiénico 12 rollos", 215, 290, General, 1, 1),
            ("Jabón de baño (barra)", 36, 55, General, 4, 2),
            ("Pasta dental 75 ml", 62, 90, General, 2.5, 1),
            ("Cepillo de dientes", 32, 55, General, 1.2, 2),
            ("Champú (sobre)", 10, 15, General, 4, 4),
            ("Desodorante 50 ml", 118, 165, General, 1.5, 1),
            ("Toallas sanitarias 10 unid.", 62, 90, General, 3, 1),
            ("Afeitadora desechable", 22, 35, General, 2, 2),
            ("Pañales etapa 3 (unidad)", 18, 25, General, 5, 6),
            ("Pañales etapa 4 (paquete)", 365, 470, General, 1, 1));

        // Casi no se mueven: llenan "Productos sin movimiento" en Análisis
        Grupo("Varios", "Comercial Brisa Limpia",
            ("Bombillo LED 9 W", 78, 125, General, 0.8, 2),
            ("Pilas AA (par)", 62, 95, General, 1, 2),
            ("Cuaderno de 100 páginas", 42, 65, General, 0.8, 2),
            ("Cable cargador de celular", 145, 250, General, 0.3, 1),
            ("Extensión eléctrica 3 m", 225, 350, General, 0.02, 1),
            ("Candado mediano", 185, 295, General, 0.01, 1),
            ("Paraguas plegable", 240, 390, General, 0, 1),
            ("Juego de vasos 6 unid.", 265, 420, General, 0, 1),
            ("Termo de café 1 litro", 480, 750, General, 0, 1));

        // Un ejemplo de cada cosa inactiva
        Categorias.Add(new Categoria { Nombre = "Temporada escolar", Activo = false });
        Suplidores.Add(new Suplidor { Nombre = "Importadora Río Sereno", Telefono = "809-555-0199", Activo = false });
        Productos.Single(p => p.Producto.Nombre == "Juego de vasos 6 unid.").Producto.Activo = false;
    }

    private void Grupo(string categoria, string suplidor,
        params (string Nombre, decimal Costo, decimal Precio, TasaItbis Tasa, double Popularidad, int Maximo)[] productos)
    {
        var suCategoria = new Categoria { Nombre = categoria };
        Categorias.Add(suCategoria);

        var suSuplidor = Suplidores.FirstOrDefault(s => s.Nombre == suplidor);

        if (suSuplidor == null)
        {
            var numero = Suplidores.Count + 1;
            suSuplidor = new Suplidor
            {
                Nombre = suplidor,
                Telefono = $"809-555-01{numero:00}",
                Correo = $"pedidos{numero}@suplidor.example"
            };
            Suplidores.Add(suSuplidor);
        }

        foreach (var p in productos)
        {
            Productos.Add(new ProductoDemo(
                new Producto
                {
                    Codigo = (1001 + Productos.Count).ToString(),
                    Nombre = p.Nombre,
                    CostoCompra = p.Costo,
                    PrecioVenta = p.Precio,
                    TasaItbis = p.Tasa,
                    Categoria = suCategoria
                },
                suSuplidor, p.Popularidad, p.Maximo));
        }
    }

    private void LlenarClientes()
    {
        string[] nombres =
        {
            "Altagracia", "Ramón", "Yokasta", "Domingo", "Mercedes", "Wilkin", "Josefina", "Bienvenido",
            "Rosanna", "Starlin", "Carmen", "Leonel", "Yaniris", "Eladio", "Miguelina", "Anyelo",
            "Francisca", "Confesor", "Dariana", "Porfirio", "Esmeralda", "Junior", "Belkis", "Aneudy"
        };
        string[] apellidos =
        {
            "Peña", "Encarnación", "Tavárez", "Mota", "De la Rosa", "Familia", "Brito", "Cuevas",
            "Santana", "Polanco", "Vargas"
        };
        decimal?[] limites = { 2000, 3000, 5000, 1500, 8000, 3000, null };

        for (var i = 0; i < 48; i++)
        {
            Clientes.Add(new Cliente
            {
                Nombre = $"{nombres[i % nombres.Length]} {apellidos[(i * 7 + i / nombres.Length) % apellidos.Length]}",
                Telefono = i % 6 == 5 ? null : $"829-555-{100 + i:0000}",
                LimiteCredito = limites[i % limites.Length],
                Activo = i % 20 != 19
            });
        }
    }
}