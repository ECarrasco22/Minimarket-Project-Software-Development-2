<p align="center">
  <a href="https://colmify.vercel.app">
    <picture>
      <source media="(prefers-color-scheme: dark)" srcset="docs/logo/colmify-oscuro.svg">
      <img src="docs/logo/colmify-claro.svg" alt="Colmify" width="320">
    </picture>
  </a>
</p>

<p align="center">
  Sistema web de ventas, inventario, caja y fiado para los colmados de República Dominicana.
</p>

<p align="center">
  <a href="https://colmify.vercel.app"><b>Probar Colmify</b></a>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/.NET-10-512BD4" alt=".NET 10">
  <img src="https://img.shields.io/badge/PostgreSQL-Neon-4169E1" alt="PostgreSQL en Neon">
  <img src="https://img.shields.io/badge/pruebas-131-0B6B43" alt="131 pruebas unitarias">
  <a href="https://www.intec.edu.do"><img src="https://img.shields.io/badge/Universidad-INTEC-e4002b" alt="Universidad INTEC"></a>
</p>

![Pantalla de venta de Colmify, con el carrito y la devuelta](docs/capturas/vender.png)

> **In English:** Colmify is a multi-tenant point-of-sale and inventory system for small grocery stores in the Dominican Republic. It covers sales, cash register shifts, store credit, purchases, tax receipts and profit analysis. Built with ASP.NET Core MVC (.NET 10), EF Core and PostgreSQL, deployed with Docker on Vercel. The live demo gives every visitor a private store with sample data, no sign-up needed.

## Pruébalo sin registrarte

1. Abre **[colmify.vercel.app](https://colmify.vercel.app)** y pulsa **Probar con datos de ejemplo**.
2. Entras como administrador a un colmado inventado, con un mes de ventas. Es solo tuyo y se borra a las 24 horas.
3. Registra una venta en **Vender** e imprime la factura. Después mira cómo cambian **Caja** y **Análisis**.

La primera visita puede tardar unos segundos, porque el servidor se apaga cuando nadie lo usa.

## Qué resuelve

En un colmado se vende rápido, se fía a los vecinos y varias personas usan la misma gaveta. Colmify responde las preguntas de cada día: qué queda en el tramo, cuánto debe cada cliente, si la caja cuadra y qué productos dejan ganancia.

| Resumen del día | Análisis |
|---|---|
| ![Ventas de hoy y productos por reponer](docs/capturas/inicio.png) | ![Ventas por día y por hora, y productos más vendidos](docs/capturas/analisis.png) |
| **Caja** | **Factura** |
| ![Turno de caja con sus movimientos de efectivo](docs/capturas/caja.png) | ![Factura de consumo con el ITBIS desglosado](docs/capturas/factura.png) |

También tiene modo oscuro y funciona en el teléfono:

<p align="center">
  <img src="docs/capturas/modo-oscuro.png" alt="Resumen del día en modo oscuro" width="66%">
  <img src="docs/capturas/celular.png" alt="Pantalla de venta en el teléfono" width="22%">
</p>

### Módulos y permisos

| Módulo | Admin | Caja |
|---|---|---|
| Panel de resumen | Ventas y compras de hoy de toda la tienda | Solo sus ventas de hoy |
| Ventas | Vende, ve todas y anula con motivo | Vende y ve solo las suyas |
| Caja | Abre, cierra, ve el monto esperado y los cierres anteriores | Abre, cuenta y cierra, sin ver el monto esperado |
| Clientes y fiado | Administra clientes y límites, registra y anula abonos | Fía, consulta cuentas y registra abonos |
| Facturación | Registra el RNC y las secuencias, ve el resumen del día | Emite e imprime facturas |
| Inventario | Consulta, ajusta con motivo y ve los movimientos | Consulta |
| Productos y categorías | Administra | Consulta los activos, sin ver el costo |
| Análisis | Ventas, ganancia y productos sin movimiento | Sin acceso |
| Compras y suplidores | Administra | Sin acceso |
| Usuarios | Crea, activa y desactiva cajeros | Sin acceso |

La facturación es una demostración: calcula el ITBIS y numera los comprobantes, pero no se conecta con la DGII ni tiene valor fiscal.

## Decisiones técnicas

### Cada tienda ve solo sus datos

Todas las tiendas comparten la misma base. Un filtro global de EF Core limita cada consulta a la tienda del usuario, así que un `Where` olvidado no expone datos de otra:

```csharp
private void AplicarFiltroTienda<T>(ModelBuilder builder) where T : EntidadDeTienda
{
    builder.Entity<T>().HasQueryFilter(e => e.TiendaId == TiendaActual);
}
```

El filtro se agrega automáticamente a toda entidad que herede de `EntidadDeTienda`. La tabla de usuarios no lo lleva, porque el inicio de sesión ocurre antes de saber la tienda, así que ahí el servicio filtra a mano. Al guardar, `SaveChanges` asigna la tienda a los registros nuevos y no deja cambiar la de uno existente.

### Dos cajeros no venden el mismo último producto

Las ventas, compras y ajustes de inventario corren en transacciones `Serializable`. Si dos operaciones chocan, una se deshace completa y el usuario recibe un aviso para intentarlo de nuevo. El número de venta y el del comprobante se toman en esa misma transacción: si la venta falla, el número no se gasta.

### El historial no cambia

- Cada línea de venta guarda el precio, el costo y el ITBIS de ese momento. Cambiar un producto no altera facturas ni ganancias anteriores.
- Una venta no se borra, se anula. Queda con fecha, usuario y motivo, y el stock regresa con su propio movimiento.
- La deuda de un cliente no se guarda. Se calcula con lo fiado menos lo abonado, así que no puede quedar descuadrada.

### El servidor no confía en el navegador

El navegador envía productos, cantidades y monto recibido. Los precios, el total y la devuelta los calcula el servidor. Los permisos también se validan ahí: ocultar un botón es solo comodidad visual.

### Una demostración que nadie puede dañar

Con una cuenta compartida, un visitante podría cambiar lo que ve el siguiente. Por eso cada uno recibe su propia tienda. Las vencidas se borran cuando llega alguien nuevo y hay un tope de 150 a la vez, para no llenar la base gratuita.

### De SQL Server a PostgreSQL

El proyecto empezó en SQL Server y pasó a PostgreSQL para poder publicarse gratis. Hubo que adaptar los textos que no distinguen mayúsculas (`citext`), las fechas en UTC, los filtros de los índices y la forma de detectar choques entre operaciones simultáneas.

## Arquitectura

```mermaid
flowchart LR
    Navegador --> Web["MiniMarket.Web<br/>Controladores y vistas"]
    Web --> App["MiniMarket.Application<br/>Interfaces y DTOs"]
    Web --> Infra["MiniMarket.Infrastructure<br/>Servicios, EF Core, Identity"]
    App --> Domain
    Infra --> App
    Infra --> Domain["MiniMarket.Domain<br/>Entidades"]
    Infra --> DB[("PostgreSQL<br/>Neon")]
```

Los proyectos se llaman `MiniMarket.*` porque ese fue el primer nombre del sistema.

| Parte | Tecnología |
|---|---|
| Aplicación | C#, .NET 10, ASP.NET Core MVC (Razor), Bootstrap 5 |
| Datos | Entity Framework Core 10, PostgreSQL |
| Seguridad | ASP.NET Core Identity, roles, límite de intentos y bloqueo temporal |
| Pruebas | xUnit con EF Core InMemory |
| Publicación | Docker, Vercel y Neon, con cada `push` a `master` |

## Pruebas

Hay 131 pruebas unitarias. Cubren el aislamiento entre tiendas, ventas, compras, inventario, fiado, caja, facturación, análisis y la tienda del visitante.

```
dotnet test
```

En Visual Studio: **Prueba > Ejecutar todas las pruebas**.

## Ejecutarlo en tu computadora

Necesitas Visual Studio con la carga de trabajo **Desarrollo de ASP.NET y web**, el SDK de .NET 10 y una base PostgreSQL. Sirve la gratuita de [Neon](https://neon.com).

1. Clona el repositorio y abre `MiniMarketSaaS.slnx`.
2. Clic derecho en `MiniMarket.Web` y elige **Establecer como proyecto de inicio**.
3. Clic derecho en `MiniMarket.Web`, elige **Administrar secretos de usuario** y pega tu conexión. Nunca va en `appsettings.json`, porque ese archivo se sube a GitHub.

   ```json
   {
     "ConnectionStrings": {
       "DefaultConnection": "Host=...;Database=...;Username=...;Password=...;SSL Mode=VerifyFull;Channel Binding=Require"
     }
   }
   ```

4. En **Herramientas > Administrador de paquetes NuGet > Consola del Administrador de paquetes**, elige `MiniMarket.Infrastructure` como proyecto predeterminado y ejecuta `Update-Database`.
5. Pulsa **F5**. Se abre `https://localhost:7200`, donde puedes registrar una tienda o usar los datos de ejemplo.

<details>
<summary>Cargar seis meses de datos</summary>

Elige el perfil **Cargar demo** en la lista junto al botón de ejecutar y pulsa **Ctrl+F5**. **Borra toda la base de datos** y la llena con un colmado inventado: ventas, compras, fiado y cierres de caja. Antes de borrar pide confirmación.

</details>

<details>
<summary>Publicarlo en Vercel</summary>

Vercel construye el `Dockerfile` y necesita dos variables de entorno, solo para **Production**:

| Nombre | Valor |
|---|---|
| `ConnectionStrings__DefaultConnection` | La conexión de la rama `production` de Neon |
| `PORT` | `8080` |

Las migraciones no se aplican solas. Si un cambio trae una, antes del `push` hay que ejecutar este comando, que usa la conexión `Produccion` de los secretos de usuario:

```powershell
Update-Database -Args "produccion"
```

</details>

## Autor

**Enmanuel Vladimir Carrasco Paulino** · [LinkedIn](https://www.linkedin.com/in/enmanuelcarrasco221105/) · [INTEC](https://www.intec.edu.do), República Dominicana
