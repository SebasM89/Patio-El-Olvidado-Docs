using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PatioElOlvidado.Application.DTOs.Ambientes;
using PatioElOlvidado.Application.Interfaces;
using PatioElOlvidado.Domain.Enums;

namespace PatioElOlvidado.API.Controllers;

/// <summary>Catálogo fijo de ambientes. Sin ABM.</summary>
[ApiController]
[Route("api/ambientes")]
[Authorize(Roles = $"{RolesSistema.Admin},{RolesSistema.Empleado},{RolesSistema.Cliente}")]
public class AmbientesController : ControllerBase
{
    private readonly IAmbienteService _ambienteService;

    public AmbientesController(IAmbienteService ambienteService) => _ambienteService = ambienteService;

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<AmbienteDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<AmbienteDto>>> List(CancellationToken cancellationToken)
    {
        var ambientes = await _ambienteService.ListAsync(cancellationToken);
        return Ok(ambientes);
    }
}
