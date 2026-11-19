using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Musify.StreamingGateway.Configuration;

namespace Musify.StreamingGateway.Authentication
{
    public sealed class TicketValidator : IDisposable
    {
        readonly StreamTicketValidationOptions _options;

        readonly RSA _rsa;

        readonly TokenValidationParameters _validationParameters;

        readonly JsonWebTokenHandler _handler = new JsonWebTokenHandler();

        public TicketValidator(IOptions<StreamTicketValidationOptions> options)
        {
            _options = options.Value;

            _rsa = RSA.Create();
            _rsa.ImportFromPem(File.ReadAllText(_options.PublicKeyPath));

            _validationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = _options.Issuer,
                ValidateAudience = true,
                ValidAudience = _options.Audience,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new RsaSecurityKey(_rsa),
                ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
                ClockSkew = TimeSpan.FromSeconds(30),
            };
        }

        public async Task<TicketValidationResult> ValidateTicketAsync(string? token)
        {
            if (string.IsNullOrWhiteSpace(token))
                return TicketValidationResult.Invalid;

            var result = await _handler.ValidateTokenAsync(token, _validationParameters);
            if (!result.IsValid)
                return TicketValidationResult.Invalid;

            var prefix = result.ClaimsIdentity?.FindFirst("prefix")?.Value;
            if (string.IsNullOrEmpty(prefix))
                return TicketValidationResult.Invalid;

            var maxBytesClaim = result.ClaimsIdentity?.FindFirst("maxBytes")?.Value;
            var maxBytes = long.TryParse(maxBytesClaim, out var parsed) ? parsed : (long?)null;

            return new TicketValidationResult(prefix, maxBytes);
        }

        public void Dispose() => _rsa.Dispose();
    }
}
