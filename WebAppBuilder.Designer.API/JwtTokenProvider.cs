using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace WebAppBuilder.Designer.API
{
    public interface ITokenProvider
    {
        string Create(int userId, IEnumerable<Claim> claims);
    }

    public class JwtTokenProvider : ITokenProvider
    {
        private readonly IOptionsMonitor<AuthenticationConfiguration> _authenticationSettings;

        public JwtTokenProvider(IOptionsMonitor<AuthenticationConfiguration> authenticationSettings)
        {
            _authenticationSettings = authenticationSettings;
        }

        public string Create(int userId, IEnumerable<Claim> claims)
        {
            var tokenHandler = new JwtSecurityTokenHandler();

            var tokenDescriptor = new SecurityTokenDescriptor
            {
                Subject = new ClaimsIdentity(new Claim[] { new(ClaimTypes.Name, userId.ToString()) }.Concat(claims ?? [])),
                Expires = DateTime.UtcNow.Add(_authenticationSettings.CurrentValue.Expiration),
                SigningCredentials = new SigningCredentials(new X509SecurityKey(_authenticationSettings.CurrentValue.OpenCertificate()), SecurityAlgorithms.RsaSha512Signature)
            };

            var token = tokenHandler.CreateToken(tokenDescriptor);

            return tokenHandler.WriteToken(token);
        }
    }
}
