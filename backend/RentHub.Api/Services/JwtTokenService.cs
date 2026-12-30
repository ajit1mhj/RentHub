using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using RentHub.Application.DTOs.Auth;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace RentHub.Api.Services;

public class JwtTokenService
{
    private readonly IConfiguration _configuration;

    public JwtTokenService(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public object GenerateToken(LoginResult user)
    {
        var key = new SymmetricSecurityKey(
            Convert.FromBase64String(
                _configuration["Jwt:Key"]!));

        var credentials = new SigningCredentials(
            key, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new Claim(JwtRegisteredClaimNames.Sub,
                user.UserId.ToString()),

            new Claim(JwtRegisteredClaimNames.Jti,
                Guid.NewGuid().ToString()),

            new Claim("name", user.FullName),

            new Claim("organizationId",
                user.OrganizationId.ToString()),

            new Claim(JwtRegisteredClaimNames.Email,
                user.Email),

            new Claim(JwtRegisteredClaimNames.Iat,
                DateTimeOffset.UtcNow.ToUnixTimeSeconds()
                    .ToString(),
                ClaimValueTypes.Integer64),

            new Claim(
                    "token_version",
                 user.TokenVersion.ToString("D"))

        };

        foreach (var role in user.Roles)
        {
            claims.Add(new Claim("role", role));
        }

        var expiration = DateTime.UtcNow.AddMinutes(
            _configuration.GetValue<int>(
                "Jwt:ExpirationMinutes", 15));

        var token = new JwtSecurityToken(
            issuer: _configuration["Jwt:Issuer"],
            audience: _configuration["Jwt:Audience"],
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: expiration,
            signingCredentials: credentials
        );

        return new
        {
            AccessToken = new JwtSecurityTokenHandler()
                .WriteToken(token),

            ExpiresAtUtc = expiration
        };
    }
}