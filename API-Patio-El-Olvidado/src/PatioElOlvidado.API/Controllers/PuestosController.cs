using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PatioElOlvidado.Application.DTOs.Puestos;
using PatioElOlvidado.Application.Interfaces;
using PatioElOlvidado.Domain.Enums;

namespace PatioElOlvidado.API.Controllers;

/// <summary>Catálogo de puestos (id, nombre). Solo lectura y solo Admin.</summary>
[ApiController]
[Route("api/puestos")]
[Authorize(Roles = RolesSistema.Admin)]
public class PuestosController : ControllerBase
{
    private readonly IPuestoService _puestoService;

    public PuestosController(IPuestoService puestoService) => _puestoService = puestoService;

    [HttpGet]
    [Authorize(Roles = RolesSistema.Admin)]
    [ProducesResponseType(typeof(IReadOnlyList<PuestoCatalogoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<PuestoCatalogoDto>>> List(CancellationToken cancellationToken)
    {
        var result = await _puestoService.ListAsync(cancellationToken);
        return Ok(result);
    }
}
