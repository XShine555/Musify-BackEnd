using System.Globalization;
using System.Security.Cryptography;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Musify.Application.Contracts;
using Musify.Infrastructure.Configuration;

namespace Musify.Infrastructure.Services
{
    public sealed class StreamTicketService : IStreamTicketService, IDisposable
    {
        readonly StreamTicketConfiguration _configuration;

        readonly TimeProvider _timeProvider;

        readonly RSA _rsa;

        readonly SigningCredentials _signingCredentials;

        readonly JsonWebTokenHandler _tokenHandler = new JsonWebTokenHandler();

        public StreamTicketService(StreamTicketConfiguration configuration, TimeProvider timeProvider)
        {
            _configuration = configuration;
            _timeProvider = timeProvider;

            _rsa = RSA.Create();
            _rsa.ImportFromPem(File.ReadAllText(configuration.PrivateKeyPath));

            var key = new RsaSecurityKey(_rsa);
            _signingCredentials = new SigningCredentials(key, SecurityAlgorithms.RsaSha256);
        }

        public StreamTicket IssueTicket(long? userId, string keyPrefix, long? maxBytes)
        {
            var now = _timeProvider.GetUtcNow();

            var claims = new Dictionary<string, object> { ["prefix"] = keyPrefix };
            if (userId != null)
                claims["sub"] = userId.Value.ToString(CultureInfo.InvariantCulture);

            if (maxBytes != null)
                claims["maxBytes"] = maxBytes.Value.ToString(CultureInfo.InvariantCulture);

            var descriptor = new SecurityTokenDescriptor
            {
                Issuer = _configuration.Issuer,
                Audience = _configuration.Audience,
                IssuedAt = now.UtcDateTime,
                NotBefore = now.UtcDateTime,
                Expires = now.AddSeconds(_configuration.TicketTtlSeconds).UtcDateTime,
                Claims = claims,
                SigningCredentials = _signingCredentials,
            };

            var token = _tokenHandler.CreateToken(descriptor);
            return new StreamTicket(token, _configuration.TicketTtlSeconds);
        }

        public void Dispose() => _rsa.Dispose();
    }
}
