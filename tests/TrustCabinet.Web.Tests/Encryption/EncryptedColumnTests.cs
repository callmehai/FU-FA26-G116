using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;
using TrustCabinet.Application.Documents;
using TrustCabinet.Application.Recordings;
using TrustCabinet.Domain.Entities;
using TrustCabinet.Domain.Enums;
using TrustCabinet.Infrastructure;
using TrustCabinet.Infrastructure.Documents;
using TrustCabinet.Infrastructure.Encryption;
using TrustCabinet.Infrastructure.Persistence;
using TrustCabinet.Web.Tests.Participants;

namespace TrustCabinet.Web.Tests.Encryption;

/// <summary>
/// SCRUM-292, ADR-0105 — the meeting content and vote results PostgreSQL holds are encrypted, read back as they were
/// written, and what was stored before encryption is still read and is encrypted once by <c>--encrypt-existing</c>.
/// </summary>
public sealed class EncryptedColumnTests(ParticipantFixture f) : IClassFixture<ParticipantFixture>
{
    private const string Secret = "Nội dung mật 42";

    private sealed record Seeded(Guid Summary, Guid Minutes, Guid Vote, Guid Option, Guid Choice, Guid Voter, Guid Other)
    {
        internal (string Table, string Column, Guid Id)[] Cells =>
        [
            ("meeting_summaries", "content", Summary), ("meeting_minutes", "content", Minutes),
            ("meeting_minutes", "rejection_reason", Minutes), ("voting_sessions", "conclusion", Vote),
            ("voting_sessions", "conclusion_note", Vote), ("voting_options", "ballot_count", Option),
            ("vote_choices", "voting_option", Choice),
        ];
    }

    private async Task<Seeded> SeedAsync()
    {
        var s = await f.Seed(MeetingStatus.Ended);
        await using var db = f.Db();
        var summary = new MeetingSummary { MeetingId = s.MeetingId, RequestedById = s.Secretary, Content = Secret };
        var minutes = new MeetingMinutes
        {
            MeetingId = s.MeetingId, CreatedById = s.Secretary, Content = $"<p>{Secret}</p>", RejectionReason = Secret,
        };
        var vote = new VotingSession
        {
            MeetingId = s.MeetingId, Title = "Biểu quyết", CreatedById = s.Chair, Status = VotingStatus.Closed,
            Conclusion = VoteConclusion.Passed, ConclusionNote = Secret,
        };
        var option = new VotingOption { VotingSessionId = vote.Id, Label = "Đồng ý", Position = 1, BallotCount = 42 };
        var choice = new VoteChoice { VotingSessionId = vote.Id, VotingOptionId = option.Id, VoterId = s.Member };
        db.AddRange(summary, minutes, vote, option, choice);
        await db.SaveChangesAsync();
        return new(summary.Id, minutes.Id, vote.Id, option.Id, choice.Id, s.Member, s.Chair);
    }

    // Table and column names come from the list above, never from input.
#pragma warning disable EF1002
    private static Task<string> Raw(TrustCabinetDbContext db, string table, string column, Guid id)
        => db.Database.SqlQueryRaw<string>($"SELECT {column}::text AS \"Value\" FROM {table} WHERE id = {{0}}", id).SingleAsync();
#pragma warning restore EF1002

    private static async Task AssertReadsAsWritten(TrustCabinetDbContext db, Seeded x)
    {
        Assert.Equal(Secret, (await db.MeetingSummaries.AsNoTracking().SingleAsync(m => m.Id == x.Summary)).Content);
        var minutes = await db.MeetingMinutes.AsNoTracking().SingleAsync(m => m.Id == x.Minutes);
        Assert.Equal(($"<p>{Secret}</p>", Secret), (minutes.Content, minutes.RejectionReason));
        var vote = await db.VotingSessions.AsNoTracking().SingleAsync(v => v.Id == x.Vote);
        Assert.Equal((VoteConclusion.Passed, Secret), (vote.Conclusion!.Value, vote.ConclusionNote));
        Assert.Equal(42, (await db.VotingOptions.AsNoTracking().SingleAsync(o => o.Id == x.Option)).BallotCount);
        Assert.Equal(x.Option, (await db.VoteChoices.AsNoTracking().SingleAsync(c => c.Id == x.Choice)).VotingOptionId);
    }

    [Fact]
    public async Task Every_listed_column_is_stored_encrypted_and_read_back_as_written()
    {
        var x = await SeedAsync();
        await using var db = f.Db();
        foreach (var (table, column, id) in x.Cells)
            Assert.StartsWith(ColumnEncryption.Prefix, await Raw(db, table, column, id));
        await AssertReadsAsWritten(db, x);

        // A bulk update goes through the same conversion.
        await db.MeetingMinutes.Where(m => m.Id == x.Minutes).ExecuteUpdateAsync(u => u.SetProperty(m => m.Content, "<p>Sửa</p>"));
        Assert.StartsWith(ColumnEncryption.Prefix, await Raw(db, "meeting_minutes", "content", x.Minutes));
        Assert.Equal("<p>Sửa</p>", (await db.MeetingMinutes.AsNoTracking().SingleAsync(m => m.Id == x.Minutes)).Content);
    }

    [Fact]
    public async Task A_value_moved_to_another_column_or_voter_does_not_decrypt()
    {
        var x = await SeedAsync();
        await using var db = f.Db();
        // The content's ciphertext put where the reason goes: bound to its column, it is refused there.
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE meeting_minutes SET rejection_reason = content WHERE id = {x.Minutes}");
        await Assert.ThrowsAnyAsync<CryptographicException>(() => db.MeetingMinutes.AsNoTracking().SingleAsync(m => m.Id == x.Minutes));
        // A public choice handed to another voter: bound to its voter, it is refused too.
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE vote_choices SET voter_id = {x.Other} WHERE id = {x.Choice}");
        await Assert.ThrowsAnyAsync<CryptographicException>(() => db.VoteChoices.AsNoTracking().SingleAsync(c => c.Id == x.Choice));
        // Leave the fixture readable for the other tests.
        await db.MeetingMinutes.Where(m => m.Id == x.Minutes).ExecuteDeleteAsync();
        await db.VoteChoices.Where(c => c.Id == x.Choice).ExecuteDeleteAsync();
    }

    [Fact]
    public async Task Encrypt_existing_rewrites_what_was_stored_before_once_and_leaves_it_readable()
    {
        var x = await SeedAsync();
        var root = Path.Combine(Path.GetTempPath(), $"tc-encrypt-existing-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            await using (var db = f.Db())
            {
                // As the columns held them before this release.
                await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE meeting_summaries SET content = {Secret} WHERE id = {x.Summary}");
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE meeting_minutes SET content = {$"<p>{Secret}</p>"}, rejection_reason = {Secret} WHERE id = {x.Minutes}");
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE voting_sessions SET conclusion = 'Passed', conclusion_note = {Secret} WHERE id = {x.Vote}");
                await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE voting_options SET ballot_count = '42' WHERE id = {x.Option}");
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE vote_choices SET voting_option = {x.Option.ToString()} WHERE id = {x.Choice}");
            }
            await using (var db = f.Db())
                await AssertReadsAsWritten(db, x);

            var sound = new byte[200_000];
            Random.Shared.NextBytes(sound);
            var old = Path.Combine(root, "m", "old.wav");
            var fresh = Path.Combine(root, "m", "fresh.wav");
            Directory.CreateDirectory(Path.GetDirectoryName(old)!);
            await File.WriteAllBytesAsync(old, sound);
            await File.WriteAllBytesAsync(fresh, sound);
            var written = DateTime.UtcNow.AddHours(-2);
            File.SetLastWriteTimeUtc(old, written);
            // What a run killed halfway leaves: nothing else deletes it, so the next run does, once it is surely not in use.
            var stale = old + ".0" + AtRestEncryptionMigrator.TemporarySuffix;
            await File.WriteAllBytesAsync(stale, sound);
            File.SetLastWriteTimeUtc(stale, written);

            // The app keeps serving meanwhile: a read begun before still sees the old rows, so a rewrite of the table done
            // before it ends would keep them.
            await using var reader = f.Db();
            await using var reading = await reader.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead);
            _ = await reader.Users.CountAsync();
            var running = RunAsync(root);
            await Task.Delay(TimeSpan.FromSeconds(2));
            await reading.RollbackAsync();
            var first = await running;
            Assert.Equal(new AtRestEncryptionReport(7, 0, 1, 1), first);
            await using (var db = f.Db())
            {
                foreach (var (table, column, id) in x.Cells)
                    Assert.StartsWith(ColumnEncryption.Prefix, await Raw(db, table, column, id));
                await AssertReadsAsWritten(db, x);
                // Padded as the app pads them: the length of an old vote's counter or conclusion gives nothing away.
                Assert.Equal(ColumnEncryption.ProtectInt(0, AtRestKeyRing.Votes, "x").Length,
                    (await Raw(db, "voting_options", "ballot_count", x.Option)).Length);
                Assert.Equal(ColumnEncryption.ProtectConclusion(VoteConclusion.NotPassed, AtRestKeyRing.Votes, "x").Length,
                    (await Raw(db, "voting_sessions", "conclusion", x.Vote)).Length);
            }
            // Nor is the old row left in the table's file, which is what a copied volume or snapshot holds.
            await using (var db = f.Db())
            {
                await db.Database.ExecuteSqlRawAsync("CHECKPOINT");
                Assert.False(await HeapHoldsAsync(db, "meeting_minutes", Secret));
                Assert.False(await HeapHoldsAsync(db, "vote_choices", x.Option.ToString()));
            }
            Assert.True(CtrFileStream.IsEncrypted(old));
            Assert.Equal(sound, TestEncryption.ReadRecording(old));
            Assert.Equal(written, File.GetLastWriteTimeUtc(old));
            // A file still being written to is left for a later run.
            Assert.False(CtrFileStream.IsEncrypted(fresh));
            Assert.Empty(Directory.EnumerateFiles(root, "*" + AtRestEncryptionMigrator.TemporarySuffix, SearchOption.AllDirectories));

            // Run again: nothing left to do but the file still fresh.
            Assert.Equal(new AtRestEncryptionReport(0, 0, 0, 1), await RunAsync(root));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task The_migration_refuses_to_go_back_once_something_is_encrypted()
    {
        var x = await SeedAsync();
        await using var db = f.Db();
        var before = db.Database.GetMigrations().TakeWhile(m => !m.EndsWith("_EncryptMeetingDataAtRest", StringComparison.Ordinal)).Last();

        var migrator = db.Database.GetService<IMigrator>();
        try
        {
            var refused = await Assert.ThrowsAsync<PostgresException>(() => migrator.MigrateAsync(before));
            Assert.Contains("restore the pg_dump", refused.MessageText);
        }
        finally
        {
            // Each migration commits on its own, so the ones after the encryption were rolled back before it refused:
            // bring the shared database back to the latest model for the tests that run after this one.
            await migrator.MigrateAsync();
        }

        await AssertReadsAsWritten(db, x);
    }

    private static Task<bool> HeapHoldsAsync(TrustCabinetDbContext db, string table, string text)
        => db.Database.SqlQuery<bool>(
            $"SELECT position(convert_to({text}, 'UTF8') IN pg_read_binary_file(pg_relation_filepath({table}::regclass))) > 0 AS \"Value\"")
            .SingleAsync();

    [Fact]
    public void Every_count_and_every_conclusion_encrypts_to_the_same_length()
    {
        _ = f;
        int[] counts = [0, 9, 10, 100, int.MaxValue];
        Assert.Single(counts.Select(n => ColumnEncryption.ProtectInt(n, AtRestKeyRing.Votes, "x").Length).Distinct());
        Assert.All(counts, n => Assert.Equal(n, ColumnEncryption.UnprotectInt(
            ColumnEncryption.ProtectInt(n, AtRestKeyRing.Votes, "x"), AtRestKeyRing.Votes, "x")));
        var conclusions = Enum.GetValues<VoteConclusion>();
        Assert.Single(conclusions.Select(c => ColumnEncryption.ProtectConclusion(c, AtRestKeyRing.Votes, "x").Length).Distinct());
        Assert.All(conclusions, c => Assert.Equal(c, ColumnEncryption.UnprotectConclusion(
            ColumnEncryption.ProtectConclusion(c, AtRestKeyRing.Votes, "x"), AtRestKeyRing.Votes, "x")));
    }

    [Fact]
    public async Task Encrypt_existing_registers_all_it_needs_and_nothing_that_needs_more()
    {
        // As WebApplication builds it in Development: every registration is validated, so one that wants a use case fails.
        var builder = Host.CreateEmptyApplicationBuilder(new() { EnvironmentName = "Staging" });
        builder.Configuration["Encryption:Key"] = TestEncryption.Key;
        builder.Configuration["ConnectionStrings:TrustCabinet"] = "Host=none;Database=none";
        builder.Services.AddLogging();
        builder.Services.AddAtRestEncryptionMigration(builder.Configuration, builder.Environment);
        await using var provider = builder.Services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        await using var scope = provider.CreateAsyncScope();
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<AtRestEncryptionMigrator>());
        Assert.DoesNotContain(builder.Services, s => s.ServiceType == typeof(IHostedService));
    }

    private async Task<AtRestEncryptionReport> RunAsync(string root)
    {
        await using var db = f.Db();
        using var files = new S3FileStorage(Options.Create(new FileStorageOptions()), TestEncryption.Keys);
        var migrator = new AtRestEncryptionMigrator(db, files, TestEncryption.Keys,
            Options.Create(new RecordingOptions { StorageRoot = root }), TimeProvider.System,
            NullLogger<AtRestEncryptionMigrator>.Instance);
        return await migrator.RunAsync(CancellationToken.None);
    }
}
