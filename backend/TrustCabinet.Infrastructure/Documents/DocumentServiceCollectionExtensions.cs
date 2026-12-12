using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TrustCabinet.Application.Documents;

namespace TrustCabinet.Infrastructure.Documents;

public static class DocumentServiceCollectionExtensions
{
    /// <summary>
    /// Registers the meeting documents' repositories and their file store (ADR-0024). A missing FileStorage section is
    /// not an error: the app still starts, uploads answer 503/MSG166 and the purge stays idle, so
    /// nobody working on something else has to run a store. The watermarker is the web project's: it runs
    /// <see cref="DocumentWatermarker"/> in a child process (ADR-0044, ADR-0103).
    /// </summary>
    public static IServiceCollection AddTrustCabinetDocuments(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDocumentFileStore(configuration);
        services.AddSingleton<IFileStorage>(provider => provider.GetRequiredService<S3FileStorage>());
        services.AddScoped<IMeetingDocumentRepository, MeetingDocumentRepository>();
        services.AddScoped<IPersonalLibraryRepository, PersonalLibraryRepository>();
        services.AddScoped<IStoredFileRepository, StoredFileRepository>();
        services.AddScoped<IDocumentCommentRepository, DocumentCommentRepository>();
        services.AddScoped<IOrphanFilePurger, OrphanFilePurger>();
        services.AddHostedService<OrphanFilePurgeWorker>();
        return services;
    }

    /// <summary>The file store alone, which <c>--encrypt-existing</c> runs on without the rest of the module.</summary>
    internal static IServiceCollection AddDocumentFileStore(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<FileStorageOptions>(configuration.GetSection(FileStorageOptions.SectionName));
        return services.AddSingleton<S3FileStorage>();
    }
}
