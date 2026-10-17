namespace PatioElOlvidado.Application.Options;

public class GoogleOptions
{
    public const string SectionName = "Google";

    /// <summary>OAuth 2.0 Client ID (Web). Vacío en repo; configurar vía env Google__ClientId.</summary>
    public string ClientId { get; set; } = string.Empty;
}
