using Fms.Lecturers.Interfaces;
using Fms.Research.Models;
using static Fms.Api.Tests.ResearchScenario;

namespace Fms.Api.Tests;

public sealed class ResearchHoursTests(DatabaseFixture database)
{
    // Sample numbers. The school has not decided any.
    private static Coefficient[] Numbers(decimal hours, decimal share) =>
        [new(RuleCodes.ResearchHoursPrefix + "SCOPUS", null, null, hours), new(RuleCodes.LeadAuthorShare, null, null, share)];

    [Theory]
    [InlineData(100, 50, 4)]
    [InlineData(100, 33.33, 7)]
    [InlineData(0.05, 50, 4)]
    [InlineData(599.99, 40, 13)]
    [InlineData(100, 100, 3)]
    [InlineData(100, 0, 3)]
    [InlineData(250, 60, 1)]
    public void The_parts_of_all_authors_are_exactly_the_whole(decimal hours, decimal share, int authors)
    {
        string[] roles = [Lead, .. Enumerable.Repeat(CoAuthor, authors - 1)];
        var parts = ResearchHours.Read(Numbers(hours, share), "SCOPUS", authors).Split(roles);
        Assert.Equal(hours, parts.Sum());
        Assert.All(parts, part => Assert.True(part >= 0 && decimal.Round(part!.Value, 2) == part));
        if (authors > 1) Assert.True(parts.Skip(1).Max() - parts.Skip(1).Min() <= 0.01m);
    }

    [Fact]
    public void Authors_who_are_not_linked_keep_their_part()
    {
        var hours = ResearchHours.Read(Numbers(100, 40), "SCOPUS", 4);
        Assert.Equal([20m], hours.Split([CoAuthor]));
        Assert.Equal([20m, 40m], hours.Split([CoAuthor, Lead]));
    }

    [Fact]
    public void A_missing_number_is_named_and_gives_no_hours()
    {
        var withoutShare = ResearchHours.Read([Numbers(100, 40)[0]], "SCOPUS", 2);
        Assert.Equal([RuleCodes.LeadAuthorShare], withoutShare.Missing);
        Assert.Equal([null, null], withoutShare.Split([Lead, CoAuthor]));
        Assert.Equal([100m], ResearchHours.Read([Numbers(100, 40)[0]], "SCOPUS", 1).Split([Lead]));
        Assert.Equal(["RESEARCH_HOURS_BOOK"], ResearchHours.Read(Numbers(100, 40), "BOOK", 2).Missing);
    }

    [Fact]
    public async Task Hours_follow_the_approved_numbers_of_the_declaring_faculty()
    {
        var scenario = await CreateAsync(database);
        var output = await scenario.DeclareAsync();
        var (_, guest) = await scenario.AddPersonAsync("Lecturer", faculty: database.OtherFaculty);
        Assert.Equal(Done, await JoinAsync(guest, output));
        await scenario.ConfirmOnlyRequestAsync(output);
        await scenario.SetCoefficientAsync("RESEARCH_HOURS_SCOPUS", 100);
        await scenario.SetCoefficientAsync("LEAD_AUTHOR_SHARE", 50, approved: false);
        var hours = (await scenario.ReadAsync(output)).GetProperty("hours");
        Assert.Equal("LEAD_AUTHOR_SHARE", Assert.Single(hours.GetProperty("missing").EnumerateArray()).GetString());

        await using (var approve = database.Source.CreateCommand(
            "UPDATE faculty_rules SET approved_by=@by, approved_at=now() WHERE faculty_id=@faculty AND approved_at IS NULL"))
        {
            approve.Parameters.AddWithValue("by", scenario.AuthorId);
            approve.Parameters.AddWithValue("faculty", scenario.Faculty);
            await approve.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        }
        var authors = (await scenario.ReadAsync(output)).GetProperty("authors").EnumerateArray().Select(author => author.GetProperty("hours").GetDecimal());
        Assert.Equal([50m, 25m], authors);
        var own = await GetAsync(guest, $"{OutputsPath}?mine=true");
        Assert.Equal(25m, own.GetProperty("items")[0].GetProperty("ownHours").GetDecimal());
    }
}
