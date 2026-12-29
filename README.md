# Colmify
**Pruébalo:** https://colmify.vercel.app/

![Status](https://img.shields.io/badge/status-work%20in%20progress-yellow)
[![INTEC](https://img.shields.io/badge/Universidad-INTEC-e4002b)](https://www.intec.edu.do)

Sistema web de gestión para mini markets y colmados de República Dominicana. Varias tiendas usan la misma aplicación y cada una ve solo sus propios datos (multi-tenant).

> Los módulos principales están completos. Sigue la publicación en internet.

## Módulos

| Módulo | Admin | Caja |
|---|---|---|
| Panel de resumen | Ventas y compras de hoy de toda la tienda | Solo sus ventas de hoy |
| Ventas | Registra ventas, ve todas y anula con motivo | Registra ventas y ve solo las suyas |
| Caja | Abre, cierra, ve el monto esperado y el historial de cierres | Abre, cuenta y cierra, sin ver el monto esperado |
| Facturación | Registra el RNC y las secuencias, ve el resumen del día | Emite e imprime facturas |
| Clientes y fiado | Administra clientes y límites, registra y anula abonos | Fía, consulta cuentas y registra abonos |
| Inventario | Consulta stock, ajusta con motivo y ve los movimientos | Consulta stock |
| Productos | Crea, edita, activa y desactiva | Consulta los activos, sin ver el costo |
| Categorías | Administra | Consulta las activas |
| Análisis | Ventas por día y hora, productos más vendidos, ganancia y productos sin movimiento | Sin acceso |
| Compras | Registra compras y ve el historial | Sin acceso |
| Suplidores | Administra | Sin acceso |
| Usuarios | Crea, activa y desactiva cajeros | Sin acceso |

## Tecnologías

- C# y .NET 10, ASP.NET Core MVC (Razor)
- Entity Framework Core 10 y PostgreSQL (Neon)
- ASP.NET Core Identity
- Bootstrap 5
- xUnit con EF Core InMemory

## Estructura

| Proyecto | Contenido |
|---|---|
| `MiniMarket.Domain` | Entidades y enumeraciones |
| `MiniMarket.Application` | Interfaces, DTOs y constantes |
| `MiniMarket.Infrastructure` | Base de datos, Identity, servicios y migraciones |
| `MiniMarket.Web` | Controladores, vistas y ViewModels |
| `MiniMarket.UnitTests` | Pruebas unitarias |

## Cómo ejecutarlo

Necesitas Visual Studio con la carga de trabajo **Desarrollo de ASP.NET y web**, el SDK de .NET 10 y una base de datos PostgreSQL. Sirve la gratis de [Neon](https://neon.com).

1. Clona el repositorio y abre `MiniMarketSaaS.slnx` en Visual Studio.
2. Clic derecho en `MiniMarket.Web` y elige **Establecer como proyecto de inicio**.
3. Clic derecho en `MiniMarket.Web`, elige **Administrar secretos de usuario** y pega tu conexión:

   ```json
   {
     "ConnectionStrings": {
       "DefaultConnection": "Host=...;Database=...;Username=...;Password=...;SSL Mode=VerifyFull;Channel Binding=Require"
     }
   }
   ```

4. Abre **Herramientas > Administrador de paquetes NuGet > Consola del Administrador de paquetes**.
5. En **Proyecto predeterminado** elige `MiniMarket.Infrastructure` y ejecuta:

   ```powershell
   Update-Database
   ```

6. Pulsa **F5**. La aplicación abre en `https://localhost:7200`.
7. Registra una tienda. Ese primer usuario queda como Admin y puede crear cajeros en **Usuarios**.

### Datos de ejemplo

Elige el perfil **Cargar demo** en la lista junto al botón de ejecutar y pulsa **Ctrl+F5**. **Borra toda la base de datos** y la llena con un colmado inventado: seis meses de ventas, compras, fiado y cierres de caja. Antes de borrar pide confirmación.

La contraseña de la base de datos nunca va en `appsettings.json`, porque ese archivo se sube a GitHub.

## Publicación

La página corre en Vercel dentro de un contenedor (`Dockerfile`) y la base de datos está en Neon. Cada `push` a `master` publica la versión nueva.

En Vercel hay dos variables de entorno, solo para **Production**:

| Nombre | Valor |
|---|---|
| `ConnectionStrings__DefaultConnection` | La conexión de la rama `production` de Neon |
| `PORT` | `8080` |

Las migraciones no se aplican solas. Si un cambio trae una migración, antes del `push` hay que ejecutar:

```powershell
Update-Database -Args "produccion"
```

Ese comando usa la conexión `Produccion` de los secretos de usuario.

## Pruebas

En Visual Studio: **Prueba > Ejecutar todas las pruebas**. En una terminal: `dotnet test`.

Hay 131 pruebas. Cubren el aislamiento entre tiendas, categorías, productos, suplidores, ventas, compras, inventario, panel, clientes, fiado, caja, facturación, análisis, los datos de ejemplo y la tienda del visitante.

## Decisiones técnicas

- **Aislamiento por tienda:** un filtro global de EF Core limita cada consulta a la tienda del usuario, y `SaveChanges` asigna la tienda a cada registro nuevo.
- **Permisos en el servidor:** los controladores validan el rol. Ocultar un botón es solo comodidad visual.
- **Stock trazable:** cada venta, compra o ajuste guarda un movimiento con la cantidad, el stock resultante y el usuario.
- **Operaciones simultáneas:** ventas, compras y ajustes usan transacciones `Serializable`, para que dos operaciones no se pisen el stock.
- **Precio histórico:** cada venta guarda el precio del momento, así que cambiar un producto no altera ventas anteriores.
- **Pago calculado en el servidor:** el navegador envía la forma de pago y el monto recibido; el total y la devuelta los calcula el servicio.
- **Anular en vez de borrar:** una venta anulada queda en el historial con fecha, usuario y motivo. El stock regresa con su propio movimiento.
- **Deuda calculada:** lo que debe un cliente no se guarda. Es lo fiado menos lo abonado, sin contar lo anulado.
- **Costo histórico:** cada línea de venta guarda también el costo del momento, para poder calcular la ganancia real.
- **Caja con movimientos:** cada entrada o salida de efectivo guarda un movimiento. El monto esperado se calcula con ellos, y una caja cerrada no recibe más.
- **ITBIS incluido:** el precio de venta ya trae el impuesto. Cada línea guarda la tasa y el monto de ese día, así que cambiar un producto no altera facturas anteriores.
- **Comprobantes sin saltos:** el número se toma en la misma transacción que la venta. Si la venta falla, el número no se gasta.
- **Ganancia sin adivinar:** es lo vendido menos el ITBIS y el costo de ese día. Las ventas que no guardaron esos datos se informan aparte, no se cuentan como ganancia.
- **Una tienda por visitante:** quien prueba la página recibe su propio colmado inventado, que se borra después de 24 horas. Nadie ve ni daña lo de otro.
- **Llaves en la base de datos:** el servidor se apaga cuando nadie lo usa. Las llaves de las sesiones viven en PostgreSQL, así que nadie pierde su sesión.
- **Modo oscuro con variables:** todos los colores están al inicio de `site.css`. El modo oscuro solo cambia esos valores, y lo impreso siempre sale en claro.
