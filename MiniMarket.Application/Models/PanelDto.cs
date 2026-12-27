using System;
using System.Collections.Generic;
using System.Text;

namespace MiniMarket.Application.Models;

    public class PanelDto
    {
        public int VentasHoy { get; set; }
        public decimal TotalVentasHoy { get; set; }
        public int ProductosActivos { get; set; }
        public int ProductosStockBajo { get; set; }

        // Solo se llena para el Admin. En Caja se queda en null

        public decimal? TotalComprasHoy { get; set; }

    }

