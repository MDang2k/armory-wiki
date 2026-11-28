using ArmoryWiki.Infrastructure.Media;
using ArmoryWiki.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ArmoryWiki.Api.Import;

/// <summary>
/// CLI subcommands (PLAN.md Phase 4): <c>dotnet run --project src/ArmoryWiki.Api -- import-wikidata [--dry-run]</c>.
/// </summary>
public static class ImportCommands
{
    public static bool IsImportCommand(string[] args) =>
        args is [WikidataImporter.Command or CommonsImporter.Command or WikipediaImporter.Command or ForgottenWeaponsImporter.Command or PublishReady.Command, ..];

    public static async Task<int> RunAsync(string[] args, IServiceProvider services, CancellationToken ct = default)
    {
        var command = args[0];
        var dryRun = args.Contains("--dry-run");
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ArmoryWikiDbContext>();
        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var youTubeKey = configuration["YouTube:ApiKey"];
        if (command == ForgottenWeaponsImporter.Command && string.IsNullOrWhiteSpace(youTubeKey))
        {
            await Console.Error.WriteLineAsync(
                "YouTube:ApiKey is not configured. Create a YouTube Data API v3 key in a Google Cloud project, then "
                + "`dotnet user-secrets set YouTube:ApiKey <key> --project src/ArmoryWiki.Api` (or YouTube__ApiKey in .env).");
            return 1;
        }

        using var http = WikimediaClient.CreateHttpClient(configuration["Import:Contact"] ?? WikimediaClient.DefaultContact);
        var client = new WikimediaClient(http);
        var store = scope.ServiceProvider.GetRequiredService<FileStore>();

        ImportReport? report = null;
        var failed = true;
        try
        {
            report = await RunAsync(db, command, dryRun, r => command switch
            {
                WikidataImporter.Command => new WikidataImporter(db, client, r).RunAsync(ct),
                CommonsImporter.Command => new CommonsImporter(db, client, store, r, dryRun).RunAsync(ct),
                WikipediaImporter.Command => new WikipediaImporter(db, client, r).RunAsync(ct),
                PublishReady.Command => new PublishReady(db, r).RunAsync(ct),
                _ => new ForgottenWeaponsImporter(db, new YouTubeClient(http, youTubeKey!), r).RunAsync(ct),
            }, ct);
            failed = false;
        }
        finally
        {
            // Imports touch too many pages to name: expire everything once at the end of the run, also when it
            // failed partway (what it saved so far is live). Not when another run held the lock: nothing was saved.
            if (!dryRun && (failed || report is not null))
            {
                await scope.ServiceProvider.GetRequiredService<Common.FrontendRevalidator>().SendAsync(["all"], CancellationToken.None);
            }
        }

        if (report is null)
        {
            await Console.Error.WriteLineAsync($"{command} is already running.");
            return 1;
        }

        Console.Write(report.Summary());
        Console.WriteLine($"  {"report",-16} {await report.WriteAsync(Path.Combine(Directory.GetCurrentDirectory(), "import-reports"), ct)}");
        return 0;
    }

    /// <summary>
    /// Runs one importer under its own advisory lock (null when another run holds it). A dry run does the real
    /// work inside one transaction and rolls it back, so its counts are exact.
    /// </summary>
    public static async Task<ImportReport?> RunAsync(
        ArmoryWikiDbContext db, string command, bool dryRun, Func<ImportReport, Task> import, CancellationToken ct)
    {
        await db.Database.OpenConnectionAsync(ct); // the session lock lives as long as this connection
        if (!await db.Database.SqlQuery<bool>($"SELECT pg_try_advisory_lock(hashtext({command})) AS \"Value\"").SingleAsync(ct))
        {
            await db.Database.CloseConnectionAsync();
            return null;
        }

        try
        {
            var report = new ImportReport(command, dryRun);
            await using (var transaction = dryRun ? await db.Database.BeginTransactionAsync(ct) : null)
            {
                await import(report);
                if (transaction is not null)
                {
                    await transaction.RollbackAsync(ct);
                }
            }

            return report;
        }
        finally
        {
            // A pooled connection keeps its session locks until it is reused, so a failed run lets go explicitly.
            await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_unlock(hashtext({command}))", CancellationToken.None);
            await db.Database.CloseConnectionAsync();
        }
    }
}
