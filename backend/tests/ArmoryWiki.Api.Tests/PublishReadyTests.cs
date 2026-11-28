using ArmoryWiki.Api.Import;
using ArmoryWiki.Domain;
using ArmoryWiki.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ArmoryWiki.Api.Tests;

/// <summary><c>publish-ready</c> (ADR-0008), each test on its own freshly seeded database.</summary>
[Collection(nameof(DatabaseCollection))]
public sealed class PublishReadyTests(DatabaseFixture fixture)
{
    /// <summary>
    /// Drafts as an import leaves them: a cartridge with only a name, a person, and two firearms, one with a country,
    /// a design date and that cartridge as primary but no mechanism, the other without a design date.
    /// </summary>
    private static async Task SeedDraftsAsync(DbContextOptions<ArmoryWikiDbContext> options)
    {
        await using var db = new ArmoryWikiDbContext(options);
        var country = await db.Countries.FirstAsync(c => c.Slug == "soviet-union");
        var cartridge = new Cartridge { Slug = "draft-round", Name = "Draft Round", Status = PublishStatus.Draft };
        db.People.Add(new Person { Slug = "draft-designer", FullName = "Draft Designer", Status = PublishStatus.Draft });
        Firearm Firearm(string slug, FuzzyDate? designed)
        {
            var f = new Firearm { Slug = slug, Name = slug, Status = PublishStatus.Draft, CountryOfOriginId = country.Id, DesignDate = designed };
            var v = new Variant { Slug = slug, Name = slug, IsBaseVariant = true };
            v.Chamberings.Add(new VariantCartridge { Cartridge = cartridge, IsPrimary = true });
            f.Variants.Add(v);
            return f;
        }

        db.Firearms.AddRange(Firearm("draft-ready", FuzzyDate.InYear(1950)), Firearm("draft-undated", null));
        await db.SaveChangesAsync();
    }

    private static async Task<ImportReport> RunAsync(DbContextOptions<ArmoryWikiDbContext> options, bool dryRun)
    {
        await using var db = new ArmoryWikiDbContext(options);
        return (await ImportCommands.RunAsync(db, PublishReady.Command, dryRun, r => new PublishReady(db, r).RunAsync(CancellationToken.None), CancellationToken.None))!;
    }

    private static async Task<PublishStatus> StatusAsync(DbContextOptions<ArmoryWikiDbContext> options, string slug)
    {
        await using var db = new ArmoryWikiDbContext(options);
        return await db.Firearms.IgnoreQueryFilters().Where(f => f.Slug == slug).Select(f => f.Status).SingleAsync();
    }

    [Fact]
    public async Task Publishes_the_drafts_that_meet_the_requirements_and_leaves_the_rest()
    {
        var options = await fixture.CreateSeededDatabaseAsync();
        await SeedDraftsAsync(options);

        var report = await RunAsync(options, dryRun: false);

        // The cartridge went first, so the firearm whose primary cartridge it is counts as ready; no mechanism needed.
        Assert.Equal(PublishStatus.Published, await StatusAsync(options, "draft-ready"));
        Assert.Equal(PublishStatus.Draft, await StatusAsync(options, "draft-undated"));
        Assert.Equal((1, 1, 1, 1), (
            report.CountOf("firearm", "published"),
            report.CountOf("firearm", "not ready"),
            report.CountOf("cartridge", "published"),
            report.CountOf("person", "published")));
        Assert.Equal(["draft-ready"], report.Sample);
    }

    [Fact]
    public async Task A_dry_run_reports_the_same_and_publishes_nothing()
    {
        var options = await fixture.CreateSeededDatabaseAsync();
        await SeedDraftsAsync(options);

        var report = await RunAsync(options, dryRun: true);

        Assert.Equal(1, report.CountOf("firearm", "published"));
        Assert.Equal(PublishStatus.Draft, await StatusAsync(options, "draft-ready"));
        await using var db = new ArmoryWikiDbContext(options);
        Assert.Equal(PublishStatus.Draft, await db.Cartridges.IgnoreQueryFilters().Where(c => c.Slug == "draft-round").Select(c => c.Status).SingleAsync());
    }
}
