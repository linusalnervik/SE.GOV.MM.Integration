using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SE.GOV.MM.Integration.Core.Interface;
using SE.GOV.MM.Integration.Infrastructure.Configuration;
using SE.GOV.MM.Integration.Infrastructure.Handler;
using SE.GOV.MM.Integration.Infrastructure.Helper;
using SE.GOV.MM.Integration.Infrastructure.Services;

namespace Microsoft.Extensions.DependencyInjection;

public static class MinaMeddelandenServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="IMessageService"/> and its parts, bound to a configuration section
    /// (normally <c>configuration.GetSection("MinaMeddelanden")</c>).
    /// </summary>
    public static IServiceCollection AddMinaMeddelanden(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        services.AddOptions<MinaMeddelandenOptions>().Bind(configuration);
        return services.AddMinaMeddelandenCore();
    }

    /// <summary>Registers <see cref="IMessageService"/> and its parts, configured in code.</summary>
    public static IServiceCollection AddMinaMeddelanden(this IServiceCollection services, Action<MinaMeddelandenOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        services.AddOptions<MinaMeddelandenOptions>().Configure(configure);
        return services.AddMinaMeddelandenCore();
    }

    private static IServiceCollection AddMinaMeddelandenCore(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddOptions<MinaMeddelandenOptions>()
            .Validate(o => o.Timeout > TimeSpan.Zero, "MinaMeddelanden:Timeout must be greater than zero.")
            .Validate(o => o.AuthorityEndpoint is null || o.AuthorityEndpoint.IsAbsoluteUri, "MinaMeddelanden:AuthorityEndpoint must be an absolute URL.")
            .Validate(o => o.RecipientEndpoint is null || o.RecipientEndpoint.IsAbsoluteUri, "MinaMeddelanden:RecipientEndpoint must be an absolute URL.")
            .ValidateOnStart();

        services.AddLogging();
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<ISigningHandler, SigningHandler>();
        services.TryAddSingleton<ISerializeHelper, SerializeHelper>();
        services.TryAddSingleton<ISigningCertificateProvider, ConfiguredSigningCertificateProvider>();
        services.TryAddSingleton<IMinaMeddelandenClient, MinaMeddelandenClient>();
        services.TryAddSingleton<IMessageService, MessageService>();
        return services;
    }
}
