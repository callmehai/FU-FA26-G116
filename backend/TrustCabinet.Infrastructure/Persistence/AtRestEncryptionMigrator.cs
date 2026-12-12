using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TrustCabinet.Application.Recordings;
using TrustCabinet.Infrastructure.Documents;
using TrustCabinet.Infrastructure.Encryption;

namespace TrustCabinet.Infrastructure.Persistence;

/// <summary>What one <c>--encrypt-existing</c> run rewrote, and what it left for the next run.</summary>
public sealed record AtRestEncryptionReport(int Values, int Documents, int Recordings, int Deferred);

/// <summary>
/// ADR-0105 — <c>--encrypt-existing</c>: encrypts what was stored before encryption, once, after the deploy that brings
/// it. Every step is safe to stop and to run again: what is already encrypted is skipped, a value is replaced only if it
/// is still the one read, an object by a single put, and a recording file by writing an encrypted copy beside it and
/// moving it over the original. A recording written to in the last hour (a take still open) is left for a later run.
/// </summary>
public sealed class AtRestEncryptionMigrator(TrustCabinetDbContext db, S3FileStorage files, AtRestKeyRing keys,
    IOptions<RecordingOptions> recordings, TimeProvider clock, ILogger<AtRestEncryptionMigrator> logger)
{
    /// <summary>A recording written more recently than this may still be written to: left for the next run.</summary>
    internal static readonly TimeSpan Quiet = TimeSpan.FromHours(1);

    internal const string TemporarySuffix = ".encrypting";
    private const int Batch = 500;

    public async Task<AtRestEncryptionReport> RunAsync(CancellationToken ct)
    {
        var values = await EncryptColumnsAsync(ct) + await EncryptChoicesAsync(ct);
        var documents = await EncryptDocumentsAsync(ct);
        var (written, deferred) = EncryptRecordings(ct);
        return new(values, documents, written, deferred);
    }

    private sealed class Row
    {
        public Guid Id { get; set; }
        public string Value { get; set; } = "";
    }

    /// <summary>Every column the model marks encrypted (<see cref="ColumnEncryption.Annotation"/>) and converts.</summary>
    private async Task<int> EncryptColumnsAsync(CancellationToken ct)
    {
        var done = 0;
        foreach (var entity in db.Model.GetEntityTypes())
        foreach (var property in entity.GetProperties())
        {
            if (property.FindAnnotation(ColumnEncryption.Annotation)?.Value is not string annotation
                || property.GetValueConverter() is null) continue;
            var (purpose, label) = ColumnEncryption.ParseAnnotation(annotation);
            var table = entity.GetTableName()!;
            var column = property.GetColumnName();
            // Names from the model, never from input.
            var select = $"SELECT id, {column} AS value FROM {table} "
                + $"WHERE id > {{0}} AND {column} IS NOT NULL AND {column} NOT LIKE 'enc:v1:%' ORDER BY id LIMIT {Batch}";
            // Only if it is still the value read: one saved meanwhile is already encrypted.
            var update = $"UPDATE {table} SET {column} = {{0}} WHERE id = {{1}} AND {column} = {{2}}";
            var last = Guid.Empty;
            while (true)
            {
                var rows = await db.Database.SqlQueryRaw<Row>(select, last).ToListAsync(ct);
                foreach (var row in rows)
                    done += await db.Database.ExecuteSqlRawAsync(update,
                        new object[] { ColumnEncryption.Protect(row.Value, purpose, label), row.Id, row.Value }, ct);
                if (rows.Count < Batch) break;
                last = rows[^1].Id;
            }
            logger.LogInformation("Encrypted {Table}.{Column}", table, column);
        }
        return done;
    }

    private sealed class ChoiceRow
    {
        public Guid Id { get; set; }
        public Guid VoteId { get; set; }
        public Guid Voter { get; set; }
        public string Value { get; set; } = "";
    }

    // Rows are mapped by the snake_case convention: each alias is its property's column name.
    private const string ChoicesSql = "SELECT id, voting_session_id AS vote_id, "
        + "coalesce(voter_id, guest_invitation_id) AS voter, voting_option AS value FROM vote_choices "
        + "WHERE id > {0} AND voting_option NOT LIKE 'enc:v1:%' ORDER BY id LIMIT 500";

    /// <summary>A public vote's choices, bound to their vote and voter.</summary>
    private async Task<int> EncryptChoicesAsync(CancellationToken ct)
    {
        var done = 0;
        var last = Guid.Empty;
        while (true)
        {
            var rows = await db.Database.SqlQueryRaw<ChoiceRow>(ChoicesSql, last).ToListAsync(ct);
            foreach (var row in rows)
                done += await db.Database.ExecuteSqlRawAsync(
                    "UPDATE vote_choices SET voting_option = {0} WHERE id = {1} AND voting_option = {2}",
                    new object[] { ColumnEncryption.ProtectChoice(Guid.Parse(row.Value), row.VoteId, row.Voter), row.Id, row.Value }, ct);
            if (rows.Count < Batch) break;
            last = rows[^1].Id;
        }
        return done;
    }

    private sealed class FileRow
    {
        public Guid Id { get; set; }
        public string StorageKey { get; set; } = "";
        public string ContentType { get; set; } = "";
    }

    private async Task<int> EncryptDocumentsAsync(CancellationToken ct)
    {
        if (!files.IsConfigured)
        {
            logger.LogWarning("FileStorage is not configured: documents were not encrypted");
            return 0;
        }
        var rows = await db.Database.SqlQueryRaw<FileRow>(
            "SELECT id, storage_key, content_type FROM stored_files "
            + "WHERE purged_at IS NULL ORDER BY id").ToListAsync(ct);
        var done = 0;
        foreach (var row in rows)
        {
            try
            {
                if (!await files.EncryptInPlaceAsync(row.StorageKey, row.ContentType, ct)) continue;
            }
            catch (FileNotFoundException)
            {
                logger.LogWarning("Stored object {StorageKey} is missing", row.StorageKey);
                continue;
            }
            done++;
            // Purged while it was rewritten: the put brought the object back, so it goes again.
            var purged = await db.Database.SqlQueryRaw<bool>(
                "SELECT purged_at IS NOT NULL AS \"Value\" FROM stored_files WHERE id = {0}", row.Id).SingleAsync(ct);
            if (purged) await files.DeleteAsync(row.StorageKey, ct);
        }
        return done;
    }

    private (int Written, int Deferred) EncryptRecordings(CancellationToken ct)
    {
        var root = Path.GetFullPath(recordings.Value.StorageRoot);
        if (!Directory.Exists(root)) return (0, 0);
        var key = keys.For(AtRestKeyRing.Recordings);
        var quietSince = clock.GetUtcNow().UtcDateTime - Quiet;
        var walk = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
        int written = 0, deferred = 0;
        foreach (var path in Directory.EnumerateFiles(root, "*", walk).ToList())
        {
            ct.ThrowIfCancellationRequested();
            // Work files: a copy being made (.partial) and one of ours left by a run that was stopped.
            if (path.EndsWith(".partial", StringComparison.Ordinal) || path.EndsWith(TemporarySuffix, StringComparison.Ordinal)) continue;
            var before = new FileInfo(path);
            if (!before.Exists || CtrFileStream.IsEncrypted(path)) continue;
            if (before.LastWriteTimeUtc >= quietSince)
            {
                deferred++;
                continue;
            }
            var temporary = $"{path}.{Guid.NewGuid():N}{TemporarySuffix}";
            try
            {
                using (var source = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var target = CtrFileStream.Create(new FileStream(temporary, FileMode.CreateNew, FileAccess.ReadWrite), key))
                    source.CopyTo(target);
                var after = new FileInfo(path);
                if (!after.Exists || after.Length != before.Length || after.LastWriteTimeUtc != before.LastWriteTimeUtc)
                {
                    // Written to, or erased, while it was copied: the copy is stale.
                    File.Delete(temporary);
                    deferred++;
                    continue;
                }
                File.Move(temporary, path, overwrite: true);
                // Its time is kept: a light copy is fresh by being newer than its file, and the orphan sweep goes by it.
                File.SetLastWriteTimeUtc(path, before.LastWriteTimeUtc);
                written++;
            }
            catch (IOException ex)
            {
                logger.LogWarning(ex, "Could not encrypt recording file {Path}", path);
                File.Delete(temporary);
                deferred++;
            }
        }
        return (written, deferred);
    }
}
