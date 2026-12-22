using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PatioElOlvidado.Application.DTOs.Mesas;
using PatioElOlvidado.Application.Interfaces;
using PatioElOlvidado.Domain.Enums;

namespace PatioElOlvidado.API.Controllers;

/// <summary>CU08 — catálogo de mesas. Alta y edición solo Admin.</summary>
[ApiController]
[Route("api/mesas")]
[Authorize(Roles = $"{RolesSistema.Admin},{RolesSistema.Empleado},{RolesSistema.Cliente}")]
public class MesasController : ControllerBase
{
    private readonly IMesaService _mesaService;

    public MesasController(IMesaService mesaService) => _mesaService = mesaService;

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<MesaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<MesaDto>>> List(
        [FromQuery] int? ambienteId,
        CancellationToken cancellationToken)
    {
        var mesas = await _mesaService.ListAsync(ambienteId, cancellationToken);
        return Ok(mesas);
    }

    [HttpPost]
    [Authorize(Roles = RolesSistema.Admin)]
    [ProducesResponseType(typeof(MesaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MesaDto>> Create(
        [FromBody] CreateMesaRequest request,
        CancellationToken cancellationToken)
    {
        var creada = await _mesaService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(List), new { id = creada.Id }, creada);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = RolesSistema.Admin)]
    [ProducesResponseType(typeof(MesaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MesaDto>> Update(
        int id,
        [FromBody] UpdateMesaRequest request,
        CancellationToken cancellationToken)
    {
        var actualizada = await _mesaService.UpdateAsync(id, request, cancellationToken);
        return Ok(actualizada);
    }
}
