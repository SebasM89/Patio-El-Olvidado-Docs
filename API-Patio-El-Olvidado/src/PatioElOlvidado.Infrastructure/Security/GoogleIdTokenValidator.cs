using Google.Apis.Auth;
using Microsoft.Extensions.Options;
using PatioElOlvidado.Application.DTOs.Auth;
using PatioElOlvidado.Application.Interfaces;
using PatioElOlvidado.Application.Options;

namespace PatioElOlvidado.Infrastructure.Security;

public class GoogleIdTokenValidator : IGoogleIdTokenValidator
{
    private readonly GoogleOptions _options;

    public GoogleIdTokenValidator(IOptions<GoogleOptions> options)
    {
        _options = options.Value;
    }

    public async Task<GoogleIdTokenInfo?> ValidateAsync(string idToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(idToken) || string.IsNullOrWhiteSpace(_options.ClientId))
            return null;

        try
        {
            var settings = new GoogleJsonWebSignature.ValidationSettings
            {
                Audience = new[] { _options.ClientId }
            };

            var payload = await GoogleJsonWebSignature.ValidateAsync(idToken, settings);
            return new GoogleIdTokenInfo
            {
                Subject = payload.Subject,
                Email = payload.Email ?? string.Empty,
                EmailVerified = payload.EmailVerified,
                Name = payload.Name
            };
        }
        catch (InvalidJwtException)
        {
            return null;
        }
    }
}
