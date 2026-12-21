using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using TrustCabinet.Application.Summaries;

namespace TrustCabinet.Infrastructure.Summaries;

public static class SummaryServiceCollectionExtensions
{
    /// <summary>
    /// Registers the AI draft (SCRUM-36, ADR-0054). Like the speech worker, a missing Ai section is not an error: the app
    /// starts, and asking for a draft answers that the AI is not ready.
    /// </summary>
    public static IServiceCollection AddTrustCabinetSummaries(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<LanguageModelOptions>(configuration.GetSection(LanguageModelOptions.SectionName));
        // A machine off the tailnet never refuses a connection; give up on it quickly so the backup can take over.
        services.AddHttpClient(LanguageModelClient.HttpClientName).ConfigurePrimaryHttpMessageHandler(provider =>
            new SocketsHttpHandler
            {
                ConnectTimeout = TimeSpan.FromSeconds(
                    Math.Max(1, provider.GetRequiredService<IOptions<LanguageModelOptions>>().Value.ConnectTimeoutSeconds)),
            });
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<ILanguageModel, LanguageModelClient>();
        services.AddScoped<IMeetingTranscriptQuery, MeetingTranscriptQuery>();
        services.AddScoped<IMeetingSummaryRepository, MeetingSummaryRepository>();
        services.AddScoped<IAiPromptRepository, AiPromptRepository>();
        services.AddScoped<ISummarySourceQuery, SummarySourceQuery>();
        services.AddScoped<IMeetingMinutesRepository, MeetingMinutesRepository>();
        services.AddScoped<IMinutesSourceQuery, MinutesSourceQuery>();
        services.AddSingleton<IMinutesRenderer, MinutesRenderer>();
        return services;
    }
}
