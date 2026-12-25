using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;

namespace Epsilon.Host.WebApi;

/// <summary>
/// Limits how many requests one user can send, because most of them lead to several requests to Canvas.
/// </summary>
public static class RequestLimits
{
    /// <summary>Opening Epsilon takes about ten requests, and selecting another student two.</summary>
    public const int RequestsPerMinute = 120;

    /// <summary>Requests without a valid token are counted by address, which a whole school can share.</summary>
    public const int AnonymousRequestsPerMinute = 600;

    public static IServiceCollection AddRequestLimits(this IServiceCollection services)
    {
        // Traefik passes on the address of the visitor. It reaches the API over the private network of Docker.
        services.Configure<ForwardedHeadersOptions>(static options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.Parse("10.0.0.0"), 8));
            options.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.Parse("172.16.0.0"), 12));
            options.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.Parse("192.168.0.0"), 16));
        });

        return services.AddRateLimiter(static options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(static context =>
            {
                var userId = context.User.FindFirst("sub")?.Value;

                return userId != null
                    ? CreatePartition($"user {userId}", RequestsPerMinute)
                    : CreatePartition($"address {context.Connection.RemoteIpAddress}", AnonymousRequestsPerMinute);
            });
        });
    }

    private static RateLimitPartition<string> CreatePartition(string key, int requestsPerMinute)
    {
        return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions { PermitLimit = requestsPerMinute, Window = TimeSpan.FromMinutes(1), });
    }
}
