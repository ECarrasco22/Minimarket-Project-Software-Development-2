using System.Text.Json.Serialization;
using MiniMarket.Domain.Enums;

namespace MiniMarket.Application.Models;

public class ConfirmarVentaDto
{
    public List<ItemVentaDto> Items { get; set; } = new();

    // El navegador envía "Efectivo", "Tarjeta", "Transferencia" o "Fiado" como texto
    [JsonConverter(typeof(JsonStringEnumConverter<FormaPago>))]
    public FormaPago FormaPago { get; set; } = FormaPago.Efectivo;

    // Con cuánto paga el cliente. Solo se usa en efectivo
    public decimal? MontoRecibido { get; set; }

    // A quién se le fía. Solo se usa en fiado
    public int? ClienteId { get; set; }
}