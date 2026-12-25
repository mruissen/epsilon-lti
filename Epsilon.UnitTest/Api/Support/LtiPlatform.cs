using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Epsilon.UnitTest.Api.Support;

/// <summary>
/// Plays the role of the LTI platform: owns the signing key, publishes it as a JWKS and issues launch tokens.
/// </summary>
public sealed class LtiPlatform : IDisposable
{
    public const string Id = "epsilon-test:canvas-lms";
    public const string Issuer = "https://canvas.test";
    public const string ClientId = "10000000000001";
    public const string JwkSetUrl = "https://canvas.test/api/lti/security/jwks";

    private const string KeyId = "test-key";
    private const string ClaimPrefix = "https://purl.imsglobal.org/spec/lti/claim/";

    private readonly RSA _key = RSA.Create(2048);

    public string GetJwks()
    {
        var parameters = _key.ExportParameters(false);

        return JsonSerializer.Serialize(new
        {
            keys = new[]
            {
                new { kty = "RSA", use = "sig", alg = "RS256", kid = KeyId, n = Encode(parameters.Modulus!), e = Encode(parameters.Exponent!), },
            },
        });
    }

    public string IssueToken(
        int userId,
        bool isTeacher = false,
        string issuer = Issuer,
        string audience = ClientId,
        string platformId = Id,
        TimeSpan? expiresIn = null,
        bool withCustomClaims = true,
        RSA? signingKey = null,
        string algorithm = "RS256"
    )
    {
        var expires = DateTimeOffset.UtcNow + (expiresIn ?? TimeSpan.FromHours(1));
        var role = isTeacher
            ? "Instructor"
            : "Learner";

        var header = new Dictionary<string, object> { ["alg"] = algorithm, ["typ"] = "JWT", ["kid"] = KeyId, };
        var payload = new Dictionary<string, object>
        {
            ["iss"] = issuer,
            ["aud"] = audience,
            ["sub"] = userId.ToString(CultureInfo.InvariantCulture),
            ["iat"] = expires.AddHours(-2).ToUnixTimeSeconds(),
            ["nbf"] = expires.AddHours(-2).ToUnixTimeSeconds(),
            ["exp"] = expires.ToUnixTimeSeconds(),
            [ClaimPrefix + "message_type"] = "LtiResourceLinkRequest",
            [ClaimPrefix + "version"] = "1.3.0",
            [ClaimPrefix + "tool_platform"] = new { guid = platformId, name = "Test", version = "cloud", product_family_code = "canvas", },
            [ClaimPrefix + "custom"] = new { course_id = TestData.CourseId, user_id = userId, },
            [ClaimPrefix + "roles"] = new[]
            {
                "http://purl.imsglobal.org/vocab/lis/v2/institution/person#" + role,
                "http://purl.imsglobal.org/vocab/lis/v2/membership#" + role,
            },
        };

        if (!withCustomClaims)
        {
            payload.Remove(ClaimPrefix + "custom");
        }

        var content = Encode(JsonSerializer.SerializeToUtf8Bytes(header)) + "." + Encode(JsonSerializer.SerializeToUtf8Bytes(payload));
        var signature = algorithm switch
        {
            "none" => [],
            // Signs with the public key as a shared secret.
            "HS256" => HMACSHA256.HashData(_key.ExportSubjectPublicKeyInfo(), Encoding.ASCII.GetBytes(content)),
            _ => (signingKey ?? _key).SignData(Encoding.ASCII.GetBytes(content), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1),
        };

        return content + "." + Encode(signature);
    }

    public void Dispose()
    {
        _key.Dispose();
    }

    private static string Encode(byte[] bytes)
    {
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
