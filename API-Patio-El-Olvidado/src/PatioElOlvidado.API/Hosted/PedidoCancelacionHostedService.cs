using PatioElOlvidado.Application.Interfaces;

namespace PatioElOlvidado.API.Hosted;

/// <summary>RN-21: cada minuto cancela pedidos EnPreparacion o Listo con 2 horas o más.</summary>
public sealed class PedidoCancelacionHostedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<PedidoCancelacionHostedService> _logger;

    public PedidoCancelacionHostedService(
        IServiceScopeFactory scopeFactory,
        ILogger<PedidoCancelacionHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var pedidos = scope.ServiceProvider.GetRequiredService<IPedidoService>();
                await pedidos.CancelarVencidosAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "No se pudieron cancelar los pedidos vencidos.");
            }

            try
            {
                await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}
