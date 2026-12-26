using System.Security.Cryptography;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Musify.Api.Tests.TestSupport
{
    /// <summary>Stands in for the identity provider: signs tokens and publishes the matching public key.</summary>
    public sealed class TestTokenIssuer : IDisposable
    {
        public const string Issuer = "https://auth.musify.test";

        public const string AdditionalIssuer = "https://auth.lan.musify.test";

        public const string Audience = "musify-api-test";

        readonly RSA _rsa = RSA.Create(2048);

        SigningCredentials Credentials => new SigningCredentials(new RsaSecurityKey(_rsa), SecurityAlgorithms.RsaSha256);

        // Fixed dates: the validation compares them with the system clock, which tests cannot replace.
        public SecurityTokenDescriptor CreateDescriptor(long userId) =>
            new SecurityTokenDescriptor
            {
                Issuer = Issuer,
                Audience = Audience,
                NotBefore = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                IssuedAt = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                Expires = new DateTime(2100, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                Claims = new Dictionary<string, object> { ["sub"] = userId.ToString(System.Globalization.CultureInfo.InvariantCulture) },
                SigningCredentials = Credentials
            };

        public static string CreateToken(SecurityTokenDescriptor descriptor) => new JsonWebTokenHandler().CreateToken(descriptor);

        public IConfigurationManager<OpenIdConnectConfiguration> CreateConfigurationManager()
        {
            var configuration = new OpenIdConnectConfiguration { Issuer = Issuer };
            configuration.SigningKeys.Add(new RsaSecurityKey(_rsa.ExportParameters(includePrivateParameters: false)));
            return new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);
        }

        public void Dispose() => _rsa.Dispose();
    }
}
