using System;
using System.Collections.Generic;
using System.Text;

namespace MiniMarket.Application.Models
{
    public class ProductoAdminDto : ProductoDto
    {
        public decimal CostoCompra { get; set; }
        public int? CategoriaId { get; set; }
    }
}
