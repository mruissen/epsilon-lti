namespace Epsilon.Host.WebApi.Lti;

/// <summary>
/// Settings of a platform, such as Canvas, that may launch Epsilon.
/// </summary>
public record ToolPlatform
{
    /// <summary>The guid with which the platform names itself in a launch.</summary>
    public required string Id { get; init; }

    public required string Issuer { get; init; }

    public required string ClientId { get; init; }

    /// <summary>Address of the public keys that the platform signs its launches with.</summary>
    public required Uri JwkSetUrl { get; init; }
}
