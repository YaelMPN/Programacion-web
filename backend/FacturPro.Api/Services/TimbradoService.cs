using FacturPro.Api.Models;

namespace FacturPro.Api.Services;

// Timbrado SIMULADO. Para integrar un PAC real solo se cambia este método:
// enviar la factura al PAC y regresar el UUID que devuelva.
public class TimbradoService
{
    public Task<string> TimbrarAsync(Factura factura)
    {
        return Task.FromResult(Guid.NewGuid().ToString().ToUpper());
    }
}
