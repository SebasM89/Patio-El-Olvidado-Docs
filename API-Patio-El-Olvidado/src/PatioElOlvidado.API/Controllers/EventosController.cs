using System.Security.Claims;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PatioElOlvidado.Application.DTOs.Ambientes;
using PatioElOlvidado.Application.DTOs.Eventos;
using PatioElOlvidado.Application.Interfaces;
using PatioElOlvidado.Domain.Enums;

namespace PatioElOlvidado.API.Controllers;

/// <summary>CU19 / RN-20 — eventos de staff. El Cliente no opera eventos.</summary>
[ApiController]
[Route("api/eventos")]
[Authorize(Roles = $"{RolesSistema.Admin},{RolesSistema.Empleado}")]
public class EventosController : ControllerBase
{
    private readonly IEventoService _eventoService;
    private readonly IValidator<CreateEventoRequest> _createValidator;
    private readonly IValidator<UpdateEventoRequest> _updateValidator;
    private readonly IValidator<CambiarEstadoEventoRequest> _estadoValidator;

    public EventosController(
        IEventoService eventoService,
        IValidator<CreateEventoRequest> createValidator,
        IValidator<UpdateEventoRequest> updateValidator,
        IValidator<CambiarEstadoEventoRequest> estadoValidator)
    {
        _eventoService = eventoService;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
        _estadoValidator = estadoValidator;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<EventoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<EventoDto>>> List(
        [FromQuery] DateOnly? fecha,
        [FromQuery] int? ambienteId,
        CancellationToken cancellationToken)
    {
        var (_, rol) = GetActor();
        var result = await _eventoService.ListAsync(
            new EventoFilterQuery { Fecha = fecha, AmbienteId = ambienteId },
            rol,
            cancellationToken);
        return Ok(result);
    }

    [HttpGet("disponibilidad")]
    [ProducesResponseType(typeof(DisponibilidadAmbienteDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<DisponibilidadAmbienteDto>> Disponibilidad(
        [FromQuery] int ambienteId,
        [FromQuery] int personas,
        [FromQuery] DateOnly fecha,
        [FromQuery] TimeOnly horaInicio,
        [FromQuery] TimeOnly horaFin,
        [FromQuery] int? eventoId,
        CancellationToken cancellationToken)
    {
        var (_, rol) = GetActor();
        var result = await _eventoService.ConsultarDisponibilidadAsync(
            ambienteId,
            personas,
            fecha,
            horaInicio,
            horaFin,
            eventoId,
            rol,
            cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(EventoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EventoDto>> GetById(int id, CancellationToken cancellationToken)
    {
        var (_, rol) = GetActor();
        var evento = await _eventoService.GetByIdAsync(id, rol, cancellationToken);
        if (evento is null)
            return NotFound(new { message = "Evento no encontrado." });
        return Ok(evento);
    }

    [HttpPost]
    [ProducesResponseType(typeof(EventoDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EventoDto>> Create(
        [FromBody] CreateEventoRequest request,
        CancellationToken cancellationToken)
    {
        await _createValidator.ValidateAndThrowAsync(request, cancellationToken);
        var (usuarioId, rol) = GetActor();
        var created = await _eventoService.CreateAsync(request, usuarioId, rol, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType(typeof(EventoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EventoDto>> Update(
        int id,
        [FromBody] UpdateEventoRequest request,
        CancellationToken cancellationToken)
    {
        await _updateValidator.ValidateAndThrowAsync(request, cancellationToken);
        var (_, rol) = GetActor();
        var updated = await _eventoService.UpdateAsync(id, request, rol, cancellationToken);
        return Ok(updated);
    }

    [HttpPatch("{id:int}/estado")]
    [ProducesResponseType(typeof(EventoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EventoDto>> CambiarEstado(
        int id,
        [FromBody] CambiarEstadoEventoRequest request,
        CancellationToken cancellationToken)
    {
        await _estadoValidator.ValidateAndThrowAsync(request, cancellationToken);
        var (_, rol) = GetActor();
        var updated = await _eventoService.CambiarEstadoAsync(id, request, rol, cancellationToken);
        return Ok(updated);
    }

    private (int UsuarioId, string Rol) GetActor()
    {
        var idClaim = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new InvalidOperationException("Token sin NameIdentifier.");
        if (!int.TryParse(idClaim, out var usuarioId))
            throw new InvalidOperationException("NameIdentifier inválido.");

        var rol = User.FindFirstValue(ClaimTypes.Role)
            ?? throw new InvalidOperationException("Token sin rol.");
        return (usuarioId, rol);
    }
}
