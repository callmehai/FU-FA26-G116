using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using TrustCabinet.Application.VoiceId;

namespace TrustCabinet.Infrastructure.VoiceId;

public static class VoiceIdServiceCollectionExtensions
{
    /// <summary>SCRUM-35 — Voice ID. Needs AddTrustCabinetTranscription for the speech worker client.</summary>
    public static IServiceCollection AddTrustCabinetVoiceId(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<VoiceIdOptions>()
            .Bind(configuration.GetSection(VoiceIdOptions.SectionName))
            // ADR-0107: the periods only ever keep a voice for less; a zero or negative one would delete at once.
            .Validate(o => o.SampleRetentionMonths is >= 1 and <= 24, "VoiceId:SampleRetentionMonths must be 1–24.")
            .Validate(o => o.ExpiryWarningDays >= 1 && o.ExpiryWarningDays < o.SampleRetentionMonths * 28,
                "VoiceId:ExpiryWarningDays must be at least 1 and shorter than the retention period.")
            .Validate(o => o.ProxyConfirmationDays is >= 1 and <= 365, "VoiceId:ProxyConfirmationDays must be 1–365.")
            .Validate(o => o.RetentionIntervalMinutes is >= 1 and <= 1440, "VoiceId:RetentionIntervalMinutes must be 1–1440.")
            .ValidateOnStart();
        services.AddSingleton<IVoiceprintProtector>(provider => new VoiceprintProtector(
            provider.GetRequiredService<IOptions<VoiceIdOptions>>().Value.EncryptionKey,
            Encoding.UTF8.GetBytes(configuration["Authentication:SigningKey"] ?? "")));
        services.AddScoped<IVoiceIdRepository, VoiceIdRepository>();
        return services;
    }
}
