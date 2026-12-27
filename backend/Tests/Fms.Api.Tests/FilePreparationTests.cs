using Fms.Files.Data;
using Fms.Files.Interfaces;
using Fms.Research.Data;
using Fms.Research.Models;
using Fms.Shared.Infrastructure;
using Fms.Shared.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting.Internal;
using Npgsql;

namespace Fms.Api.Tests;

public sealed class FilePreparationTests(DatabaseFixture database) : IDisposable
{
    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("fms-prepare-");
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public void Dispose() => folder.Delete(recursive: true);

    private FileStore Store(NpgsqlDataSource source)
    {
        var settings = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Files:Folder"] = folder.FullName
        }).Build();
        return new(source, settings, new HostingEnvironment { ContentRootPath = folder.FullName });
    }

    private sealed class ObservedPdf : MemoryStream
    {
        internal ObservedPdf() : base(ThesisScenario.Pdf()) { }
        internal bool Copied { get; private set; }

        public override async Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken)
        {
            await base.CopyToAsync(destination, bufferSize, cancellationToken);
            Copied = true;
        }
    }

    [Fact]
    public async Task The_copy_finishes_before_the_first_connection_attempt_and_a_failed_change_removes_it()
    {
        // A disposed source fails on the first attempt to start the change.
        var source = NpgsqlDataSource.Create("Host=localhost");
        await source.DisposeAsync();
        var conferences = new ConferenceChanges(new ProposalChanges(source, null!, null!, Store(source)));
        var scope = new ResearchScope(Guid.NewGuid(), "Secretary", Guid.NewGuid(), null, true, false);
        var request = new ProposalRequest(scope, new(scope.UserId, null), Cancel);
        using var pdf = new ObservedPdf();
        var upload = new UploadedFile("plan.pdf", pdf);
        var form = new FormCollection(new() { ["name"] = "Conference", ["heldOn"] = "2099-01-01", ["place"] = "Hall" });

        var invalid = await conferences.SaveAsync(request, null, new FormCollection(new()), upload);
        Assert.Equal(400, invalid.Refusal?.Status);
        Assert.False(pdf.Copied);
        await Assert.ThrowsAsync<ObjectDisposedException>(() => conferences.SaveAsync(request, null, form, upload));
        Assert.True(pdf.Copied);
        Assert.Empty(folder.GetFiles());
    }

    [Fact]
    public async Task A_conference_refused_after_the_insert_leaves_no_file()
    {
        Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the conference test.");
        var changes = new ProposalChanges(database.Source, database.Services.GetRequiredService<IAuditLog>(),
            database.Services.GetRequiredService<INotificationSender>(), Store(database.Source));
        var scope = new ResearchScope(database.UserFor("Secretary"), "Secretary", database.OwnFaculty, null, true, false);
        var request = new ProposalRequest(scope, new(scope.UserId, null), Cancel);
        var form = new FormCollection(new() { ["name"] = "Conference", ["heldOn"] = "2000-01-01", ["place"] = "Hall" });
        using var pdf = new ObservedPdf();
        var saved = await new ConferenceChanges(changes).SaveAsync(request, null, form, new("plan.pdf", pdf));
        Assert.Equal(400, saved.Refusal?.Status);
        Assert.True(pdf.Copied);
        Assert.Empty(folder.GetFiles());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Disposal_keeps_only_an_accepted_upload(bool accepted)
    {
        await using var source = NpgsqlDataSource.Create("Host=localhost");
        using var pdf = new MemoryStream(ThesisScenario.Pdf());
        await using (var file = await Store(source).PrepareAsync(new("plan.pdf", pdf), Cancel))
        {
            Assert.Equal(pdf.ToArray(), await File.ReadAllBytesAsync(Assert.Single(folder.GetFiles()).FullName, Cancel));
            if (accepted) file.Keep();
        }
        Assert.Equal(accepted, folder.GetFiles().Any());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Cleanup_after_an_insert_respects_the_transaction_even_without_a_commit_reply(bool commit)
    {
        Assert.SkipUnless(database.IsAvailable, "Set FMS_TEST_DB to run the transaction tests.");
        var store = database.Services.GetRequiredService<IFileStore>();
        using var pdf = new MemoryStream(ThesisScenario.Pdf());
        string path;
        await using (var file = await store.PrepareAsync(new("plan.pdf", pdf), Cancel))
        {
            await using var change = await Change.StartAsync(database.Source, new(database.UserFor("Secretary"), null),
                database.Services.GetRequiredService<IAuditLog>(), database.Services.GetRequiredService<INotificationSender>(), Cancel);
            await file.AddRowAsync(change);
            await using var command = change.CreateCommand("SELECT storage_key FROM files WHERE id=@id");
            command.Parameters.AddWithValue("id", file.Id);
            path = Path.Combine(database.FilesFolder.FullName, (string)(await command.ExecuteScalarAsync(Cancel))!);
            Assert.True(File.Exists(path));
            if (commit) await change.CommitAsync();
        }
        Assert.Equal(commit, File.Exists(path));
    }
}
