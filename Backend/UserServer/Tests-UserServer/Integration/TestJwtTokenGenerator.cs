using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.IdentityModel.Tokens;
using System.Text;

namespace Tests_UserServer.Integration;

public static class TestJwtTokenGenerator
{
    public const string Issuer = "test-issuer";
    public const string Audience = "test-audience";

    private static readonly byte[] KeyBytes =
        Enumerable.Repeat((byte)42, 32).ToArray();

    public static string GenerateToken(long userId)
        => GenerateTokenWithSubject(userId.ToString(System.Globalization.CultureInfo.InvariantCulture));

    public static string GenerateTokenWithSubject(string? subject)
    {
        Claim[] claims = subject is null
            ? []
            : [new Claim(JwtRegisteredClaimNames.Sub, subject)];

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(KeyBytes),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: Issuer,
            audience: Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(10),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public static string SigningKey =>
        Convert.ToBase64String(KeyBytes);
}
