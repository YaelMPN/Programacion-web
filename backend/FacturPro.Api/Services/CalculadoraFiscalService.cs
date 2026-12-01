using FacturPro.Api.DTOs;
using FacturPro.Api.Models;
using FacturPro.Api.Utils;

namespace FacturPro.Api.Services;

public record CalculoFacturaResult(
    bool EsValido,
    string? Error,
    List<DetalleFactura> Detalles,
    decimal Subtotal,
    decimal TotalDescuento,
    decimal TotalIva,
    decimal TotalRetenciones,
    decimal Total,
    decimal SaldoPendiente,
    string EstadoInicial);

public record ValidacionAbonoResult(
    bool EsValido,
    string? Error,
    decimal NuevoSaldo,
    string NuevoEstado);

public class CalculadoraFiscalService
{
    public CalculoFacturaResult Calcular(IReadOnlyList<ConceptoRequest>? conceptos, string? metodoPago)
    {
        if (conceptos == null || conceptos.Count == 0)
            return Error("La factura debe tener al menos un concepto.");

        if (metodoPago != "PUE" && metodoPago != "PPD")
            return Error("El método de pago debe ser PUE o PPD.");

        var detalles = new List<DetalleFactura>(conceptos.Count);

        foreach (var c in conceptos)
        {
            var descripcion = (c.Descripcion ?? "").Trim();
            if (descripcion.Length < 2 || descripcion.Length > 200)
                return Error("La descripción de cada concepto debe tener entre 2 y 200 caracteres.");

            if (c.Cantidad <= 0 || c.Cantidad > 99999999m)
                return Error("La cantidad de cada concepto debe ser mayor a 0 y dentro del límite permitido.");

            if (c.PrecioUnitario < 0 || c.Descuento < 0 || c.TasaIva < 0 || c.TasaRetencion < 0)
                return Error("No se permiten precios, descuentos ni tasas de impuesto negativos.");

            if (c.PrecioUnitario > 999999999m)
                return Error("El precio unitario excede el límite permitido.");

            if (c.TasaIva > 100 || c.TasaRetencion > 100)
                return Error("Las tasas de IVA y retención deben estar entre 0% y 100%.");

            var importe = Math.Round(c.Cantidad * c.PrecioUnitario, 2, MidpointRounding.AwayFromZero);
            if (importe > 9999999999.99m)
                return Error("El importe del concepto excede el máximo permitido por comprobante.");
            var descuento = Math.Min(Math.Round(c.Descuento, 2, MidpointRounding.AwayFromZero), importe);
            var baseImpuestos = importe - descuento;
            var montoIva = Math.Round(baseImpuestos * c.TasaIva / 100m, 2, MidpointRounding.AwayFromZero);
            var montoRet = Math.Round(baseImpuestos * c.TasaRetencion / 100m, 2, MidpointRounding.AwayFromZero);

            detalles.Add(new DetalleFactura
            {
                IdProducto = c.IdProducto,
                Descripcion = descripcion,
                Cantidad = Math.Round(c.Cantidad, 2, MidpointRounding.AwayFromZero),
                PrecioUnitario = Math.Round(c.PrecioUnitario, 2, MidpointRounding.AwayFromZero),
                Descuento = descuento,
                TasaIva = Math.Round(c.TasaIva, 2, MidpointRounding.AwayFromZero),
                MontoIva = montoIva,
                TasaRetencion = Math.Round(c.TasaRetencion, 2, MidpointRounding.AwayFromZero),
                MontoRetencion = montoRet,
                Importe = importe
            });
        }

        var subtotal = detalles.Sum(d => d.Importe);
        var totalDescuento = detalles.Sum(d => d.Descuento);
        var totalIva = detalles.Sum(d => d.MontoIva);
        var totalRetenciones = detalles.Sum(d => d.MontoRetencion);
        var total = Math.Max(0m, subtotal - totalDescuento + totalIva - totalRetenciones);
        var esPue = metodoPago == "PUE";
        var saldoPendiente = esPue ? 0m : total;
        var estado = esPue ? "PAGADA" : "TIMBRADA";

        return new CalculoFacturaResult(
            true,
            null,
            detalles,
            subtotal,
            totalDescuento,
            totalIva,
            totalRetenciones,
            total,
            saldoPendiente,
            estado);
    }

    public ValidacionAbonoResult ValidarYAplicarAbono(string estadoFactura, decimal saldoPendiente, decimal montoAbono)
    {
        if (estadoFactura == "CANCELADA")
            return new ValidacionAbonoResult(false, "No se pueden registrar pagos en una factura cancelada.", saldoPendiente, estadoFactura);

        if (estadoFactura == "PAGADA" || saldoPendiente <= 0m)
            return new ValidacionAbonoResult(false, "La factura ya se encuentra liquidada.", saldoPendiente, estadoFactura);

        var montoRedondeado = Math.Round(montoAbono, 2, MidpointRounding.AwayFromZero);
        if (montoRedondeado <= 0m || montoRedondeado > saldoPendiente)
        {
            return new ValidacionAbonoResult(
                false,
                $"El monto debe ser mayor a $0.00 MXN y no exceder el saldo pendiente ({MonedaMx.Formatear(saldoPendiente)}).",
                saldoPendiente,
                estadoFactura);
        }

        var nuevoSaldo = Math.Round(saldoPendiente - montoRedondeado, 2, MidpointRounding.AwayFromZero);
        var nuevoEstado = nuevoSaldo == 0m ? "PAGADA" : estadoFactura;
        return new ValidacionAbonoResult(true, null, nuevoSaldo, nuevoEstado);
    }

    private static CalculoFacturaResult Error(string msg) =>
        new(false, msg, new List<DetalleFactura>(), 0m, 0m, 0m, 0m, 0m, 0m, "");
}
