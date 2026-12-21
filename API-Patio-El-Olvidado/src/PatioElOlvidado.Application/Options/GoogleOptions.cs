namespace PatioElOlvidado.Application.Options;

public class GoogleOptions
{
    public const string SectionName = "Google";

    /// <summary>OAuth 2.0 Client ID (Web). En Development puede venir de appsettings.Development.json; en otros ambientes, env Google__ClientId.</summary>
    public string ClientId { get; set; } = string.Empty;
}
