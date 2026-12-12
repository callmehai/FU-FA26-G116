using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using TrustCabinet.Application.Recordings;

namespace TrustCabinet.Infrastructure.Recordings;

public static class RecordingServiceCollectionExtensions
{
    public static IServiceCollection AddTrustCabinetRecordings(this IServiceCollection services,
        IConfiguration configuration, string contentRoot)
    {
        services.AddRecordingOptions(configuration, contentRoot);
        services.AddSingleton<LocalRecordingStorage>();
        services.AddSingleton<IRecordingStorage>(provider => provider.GetRequiredService<LocalRecordingStorage>());
        services.AddSingleton<IPlaybackCopyStore>(provider => provider.GetRequiredService<LocalRecordingStorage>());
        services.AddSingleton<IAudioTranscoder, FfmpegAudioTranscoder>();
        services.AddSingleton<IRecordingPlaybackSigner>(provider => new RecordingPlaybackSigner(
            provider.GetRequiredService<IOptions<RecordingOptions>>(),
            Encoding.UTF8.GetBytes(configuration["Authentication:SigningKey"] ?? "")));
        services.AddSingleton<ISpeechClipAudioSigner>(provider => new SpeechClipAudioSigner(
            provider.GetRequiredService<IOptions<RecordingOptions>>(),
            Encoding.UTF8.GetBytes(configuration["Authentication:SigningKey"] ?? "")));
        services.AddScoped<IRecordingRepository, RecordingRepository>();
        services.AddScoped<ISpeechClipRepository, SpeechClipRepository>();
        return services;
    }

    /// <summary>The options alone, which <c>--encrypt-existing</c> runs on without the rest of the module.</summary>
    internal static void AddRecordingOptions(this IServiceCollection services, IConfiguration configuration, string contentRoot)
        => services.AddOptions<RecordingOptions>().Bind(configuration.GetSection(RecordingOptions.SectionName))
            .PostConfigure(o => o.StorageRoot = Path.GetFullPath(o.StorageRoot, contentRoot));
}
