using ArmoryWiki.Api.Features.Admin.Firearms;
using ArmoryWiki.Domain;
using ArmoryWiki.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ArmoryWiki.Api.Import;

/// <summary>
/// <c>publish-ready</c> (ADR-0008): publishes every draft that meets the publish requirements (GLOSSARY.md). People,
/// organizations and cartridges need only a name, so all of theirs go first; then the firearms that meet
/// <see cref="FirearmEditing.ReadyToPublish"/>, the rule the admin's Publish button applies. Imports never publish;
/// this is the explicit act for their drafts. Nothing else changes, and nothing is ever unpublished.
/// </summary>
public sealed class PublishReady(ArmoryWikiDbContext db, ImportReport report)
{
    public const string Command = "publish-ready";

    public async Task RunAsync(CancellationToken ct)
    {
        var now = DateTime.UtcNow;

        // One statement per kind: thousands of rows, and the site cache is expired once at the end of the run.
        report.Count("person", "published", await db.People.IgnoreQueryFilters()
            .Where(p => p.Status == PublishStatus.Draft)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, PublishStatus.Published).SetProperty(p => p.UpdatedAt, now), ct));
        report.Count("organization", "published", await db.Organizations.IgnoreQueryFilters()
            .Where(o => o.Status == PublishStatus.Draft)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, PublishStatus.Published).SetProperty(o => o.UpdatedAt, now), ct));
        report.Count("cartridge", "published", await db.Cartridges.IgnoreQueryFilters()
            .Where(c => c.Status == PublishStatus.Draft)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Status, PublishStatus.Published).SetProperty(c => c.UpdatedAt, now), ct));

        // After the cartridges: a primary cartridge that was a draft a moment ago now counts as published.
        var firearms = db.Firearms.IgnoreQueryFilters().Where(f => f.Status == PublishStatus.Draft);
        report.Count("firearm", "published", await firearms.Where(FirearmEditing.ReadyToPublish)
            .ExecuteUpdateAsync(s => s.SetProperty(f => f.Status, PublishStatus.Published).SetProperty(f => f.UpdatedAt, now), ct));
        report.Count("firearm", "not ready", await firearms.CountAsync(ct));
        report.Sample.AddRange(await db.Firearms.IgnoreQueryFilters()
            .Where(f => f.Status == PublishStatus.Published && f.UpdatedAt == now)
            .OrderBy(f => f.Name).Select(f => f.Name).Take(10).ToListAsync(ct));
    }
}
