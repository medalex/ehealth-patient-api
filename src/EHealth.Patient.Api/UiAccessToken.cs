using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace EHealth.PatientApi;

// Access of the patient's own application (the PHR portal) to the /api endpoints. The patient signs in at
// POST /auth/login with login and password, or registers at POST /auth/register (see AuthEndpoints); the API
// answers with a short-lived JWT access token (RFC 9068, ES256) that it signs itself, and the UI sends it as a
// bearer token with every /api request.
//   - iss = Issuer, aud = Audience, typ = at+jwt, alg = ES256, signed with the key of this API
//   - sub = the id of the patient; the PHR is theirs, and the API gives them their own records only
// Kept apart from MFSSIA access tokens (see MfssiaAccessToken): another issuer, audience and key, so a token
// of one kind opens no endpoint of the other. The signing key is made at start and kept in memory only: a
// restart ends every session, and the UI signs in again.
public static class UiAccessToken
{
    public const string Scheme = "UiAccessToken";
    public const string Policy = "UiAccessToken";
    public const string Issuer = "ehealth-patient-api";
    public const string Audience = "ehealth-patient-app";
    public const string TtlConfigKey = "UiTokenTtlMinutes";

    private static readonly TimeSpan ClockSkew = TimeSpan.FromSeconds(30);

    public static void AddUiAccess(this IServiceCollection services)
    {
        var key = new UiSigningKey(new ECDsaSecurityKey(ECDsa.Create(ECCurve.NamedCurves.nistP256))
        {
            KeyId = Guid.NewGuid().ToString("N"),
        });
        services.AddSingleton(key);
        services.AddAuthentication().AddJwtBearer(Scheme, o =>
        {
            o.MapInboundClaims = false;
            o.TokenValidationParameters = new TokenValidationParameters
            {
                ValidIssuer = Issuer,
                ValidAudience = Audience,
                IssuerSigningKey = key.Key,
                ValidTypes = ["at+jwt"],
                ValidAlgorithms = [SecurityAlgorithms.EcdsaSha256],
                ClockSkew = ClockSkew,
            };
        });
        services.AddAuthorizationBuilder().AddPolicy(Policy, p => p
            .AddAuthenticationSchemes(Scheme)
            .RequireAuthenticatedUser()
            .RequireClaim(JwtRegisteredClaimNames.Sub));
    }

    // A token for the patient signed in, and its lifetime in seconds.
    public static (string Token, int ExpiresIn) Issue(UiSigningKey key, Guid patientId, string name, IConfiguration config)
    {
        var ttl = TimeSpan.FromMinutes(int.TryParse(config[TtlConfigKey], out var minutes) && minutes > 0 ? minutes : 30);
        var now = DateTime.UtcNow;
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = Audience,
            TokenType = "at+jwt",
            IssuedAt = now,
            NotBefore = now,
            Expires = now + ttl,
            Claims = new Dictionary<string, object>
            {
                [JwtRegisteredClaimNames.Sub] = patientId.ToString(),
                ["name"] = name,
                [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString("N"),
            },
            SigningCredentials = new SigningCredentials(key.Key, SecurityAlgorithms.EcdsaSha256),
        });
        return (token, (int)ttl.TotalSeconds);
    }

    // The id of the patient the token was issued to.
    public static Guid PatientId(ClaimsPrincipal user) => Guid.Parse(user.FindFirst(JwtRegisteredClaimNames.Sub)!.Value);

    // 403 for a request that names another patient than the one signed in.
    public static IResult NotYours() => Results.Json(
        new { error = "not_your_record", reason = "the PHR gives a patient their own records only" },
        statusCode: StatusCodes.Status403Forbidden);
}

public sealed record UiSigningKey(ECDsaSecurityKey Key);
