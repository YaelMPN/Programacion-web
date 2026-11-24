using FacturPro.Api.Models;

namespace FacturPro.Api.Services;

// Timbrado SIMULADO. Para integrar un PAC real solo se cambian estos métodos:
// enviar el comprobante al PAC y regresar el UUID que devuelva.
public class TimbradoService
{
    public Task<string> TimbrarAsync(Factura factura)
    {
        return Task.FromResult(NuevoUuid());
    }

    public Task<string> TimbrarPagoAsync(Pago pago)
    {
        return Task.FromResult(NuevoUuid());
    }

    public Task CancelarAsync(Factura factura, string motivo)
    {
        return Task.CompletedTask;
    }

    private static string NuevoUuid() => Guid.NewGuid().ToString().ToUpper();
}
