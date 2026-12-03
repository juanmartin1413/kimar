using System.Security.Claims;
using KimarApi.Services.Facturacion;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KimarApi.Controllers;

[ApiController, Route("api/configuracion/facturacion"), Authorize(Roles = "admin")]
public class ConfiguracionFiscalController(ConfiguracionFiscalService service) : ControllerBase
{
    [HttpGet]
    public IActionResult Get() => Ok(service.Obtener());

    [HttpPut]
    public async Task<IActionResult> Update(CambiarConfiguracionFiscalRequest req) =>
        Ok(await service.CambiarAsync(req, Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), HttpContext.RequestAborted));
}
