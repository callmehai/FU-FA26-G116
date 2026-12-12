using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace TrustCabinet.Infrastructure.Encryption;

public static class EncryptionServiceCollectionExtensions
{
    /// <summary>
    /// ADR-0105 — the at-rest key, for the file stores and for the encrypted columns' value converters. Throws, so the
    /// app does not start, when it is missing outside Development (<see cref="AtRestKeyRing.FromConfiguration"/>).
    /// </summary>
    public static IServiceCollection AddTrustCabinetEncryption(this IServiceCollection services, IConfiguration configuration,
        bool development)
    {
        var keys = AtRestKeyRing.FromConfiguration(configuration, development);
        ColumnEncryption.Use(keys);
        services.AddSingleton(keys);
        return services;
    }
}
