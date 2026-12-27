using System.Net;
using System.Net.Http.Json;
using Escala.Accounts;
using Escala.Connector;
using Escala.Governance;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Escala.Tests;

/// <summary>
/// The Board's meetings: what anyone may know of one, and what only a member
/// does, and what the connector keeps of them. The meetings and the people are
/// made up. The dates are kept in the database, so most of these need a real
/// Postgres, which ESCALA_TEST_POSTGRES names, as the build does.
/// </summary>
public sealed class MeetingTests(MeetingTests.Factory factory) : IClassFixture<MeetingTests.Factory>
{
    private const string Kept = """
        {
          "usual": [{ "title": "Comments, first", "speak": true }, { "title": "Adjourn" }],
          "meetings": [
            { "date": "2031-05-20", "time": "17:00", "place": "The Attic" },
            { "date": "2031-05-06", "time": "17:00", "place": "The Attic, by the stairs", "earlier": "A made-up committee, 4:00 PM.",
              "agenda": [{ "title": "Painting the attic", "note": "Two colors." }], "parts": [{ "title": "The paint", "text": "Blue or green." }] },
            { "date": "2031-04-01", "time": "17:30", "place": "The Attic", "agenda": [{ "title": "Kites" }],
              "decided": [{ "title": "Kites are allowed", "outcome": "Approved by all" }], "raised": "Someone asked about string.",
              "package": "packages/kites.pdf", "parts": [{ "title": "The report", "items": [{ "title": "String", "note": "Forty yards." }] }] },
            { "date": "2031-06-03", "time": "17:00", "place": "The Attic" },
            { "date": "2031-05-13", "time": "17:00", "place": "The Attic" },
            { "date": "2031-06-10", "kind": "annual", "line": "Two seats are open.", "parts": [{ "title": "The vote", "text": "How the kites are counted." }] },
            { "date": "2031-05-27", "kind": "nominations", "time": "17:00", "line": "Anyone can run.", "place": "The Attic desk", "email": "ada@example.com", "form": "forms/kites.pdf" }
          ]
        }
        """;

    public sealed class Factory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("SignIn:ClientSecret", "not-a-secret");
            if (!string.IsNullOrEmpty(MessageTests.Factory.Postgres))
            {
                builder.UseSetting("Database:ConnectionString", MessageTests.Factory.Postgres);
            }
            var documents = new GovernanceTests.KeptDocuments();
            documents.Kept["site/forms/kites.pdf"] = "%PDF a made-up form";
            documents.Kept["site/packages/kites.pdf"] = "%PDF a made-up package";
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IAccountDirectory>(new SignInTests.RecordingDirectory());
                services.AddSingleton<IDocuments>(documents);
                services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, MessageTests.NamedSession>("test", null);
                services.PostConfigure<AuthenticationOptions>(o => o.DefaultAuthenticateScheme = "test");
            });
        }
    }

    private sealed record Listed(string Date, string Kind, string? Time, string? Line, bool Agenda, bool Zoom, bool Minutes);
    private sealed record Thing(string Title, string? Note, bool? Speak, string? Outcome);
    private sealed record Told(string Title, string? Text, Thing[]? Items = null);
    private sealed record Shown(string? Place, string? Email, bool Form, bool Package, string? Earlier, Told[] Parts, Thing[] Agenda, bool Usual, Thing[]? Decided, string? Raised, Zoom? Zoom, bool MayChange);
    private sealed record Made(string Code);

    private static readonly object Details = new { link = "https://example.zoom.us/j/1?pwd=made.up", number = "000 0000 0000", passcode = "made-up-word", phone = "(253) 555-0100" };

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static void NeedsPostgres() => Assert.SkipWhen(string.IsNullOrEmpty(MessageTests.Factory.Postgres), "ESCALA_TEST_POSTGRES is not set.");

    /// <summary>The made-up dates, kept as they would be. Keeping them again changes nothing.</summary>
    private async Task Dates()
    {
        NeedsPostgres();
        var store = factory.Services.GetRequiredService<MeetingStore>();
        var list = System.Text.Json.JsonSerializer.Deserialize<MeetingList>(Kept, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!;
        await store.KeepUsualAsync(list.Usual, Ct);
        foreach (var meeting in list.Meetings)
        {
            await store.KeepAsync(meeting, Ct);
        }
    }

    /// <summary>The connector's tools, as a caller who may use them has them.</summary>
    private ContentTools Tools() => ActivatorUtilities.CreateInstance<ContentTools>(factory.Services);

    /// <summary>The browser of someone made up for one test. An admin keeps the meetings.</summary>
    private HttpClient SignedIn(bool admin = false)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(MessageTests.NamedSession.Header, $"{Guid.NewGuid()}|Ada {Guid.NewGuid():N}|{(admin ? "admin" : "resident")}");
        return client;
    }

    private async Task<HttpClient> Member(bool admin = false)
    {
        await Dates();
        var made = await (await SignedIn(admin: true).PostAsJsonAsync("/api/membership/kept/invitations", new { max = 1, note = "" }, Ct)).Content.ReadFromJsonAsync<Made>(Ct);
        var client = SignedIn(admin);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/membership/invitation", new { code = made!.Code }, Ct)).StatusCode);
        return client;
    }

    private static async Task<HttpStatusCode> Status(HttpClient client, string path) => (await client.GetAsync($"/api/governance/meetings{path}", Ct)).StatusCode;
    private static async Task<HttpStatusCode> Keep(HttpClient client, string day, object zoom) =>
        (await client.PostAsJsonAsync($"/api/governance/meetings/{day}/zoom", zoom, Ct)).StatusCode;
    private static async Task<Shown> Read(HttpClient client, string day) => (await client.GetFromJsonAsync<Shown>($"/api/governance/meetings/{day}", Ct))!;
    private static Task<string> Calendar(HttpClient client, string day) => client.GetStringAsync($"/api/governance/meetings/{day}/calendar", Ct);

    [Fact]
    public async Task Anyone_knows_when_the_meetings_are_and_nothing_of_what_is_in_them()
    {
        await Dates();
        var said = await factory.CreateClient().GetStringAsync("/api/governance/meetings", Ct);
        var list = (await factory.CreateClient().GetFromJsonAsync<Listed[]>("/api/governance/meetings", Ct))!;

        Assert.Equal(["2031-04-01", "2031-05-06", "2031-05-13", "2031-05-20", "2031-05-27", "2031-06-03", "2031-06-10"], list.Select(m => m.Date));
        Assert.Equal(("17:30", true, true), (list[0].Time, list[0].Agenda, list[0].Minutes));
        Assert.Equal((true, false), (list[1].Agenda, list[1].Minutes));
        Assert.Equal(("board", null), (list[1].Kind, list[1].Line));
        Assert.Equal(("nominations", "Anyone can run."), (list[4].Kind, list[4].Line));
        Assert.Equal(("annual", null, false), (list[6].Kind, list[6].Time, list[6].Agenda));
        Assert.DoesNotContain("ada@", said);
        Assert.DoesNotContain("pdf", said);
        Assert.False(list[3].Agenda);
        Assert.DoesNotContain("Attic", said);
        Assert.DoesNotContain("Kites", said);
        Assert.DoesNotContain("aint", said);
    }

    [Fact]
    public async Task Someone_who_is_not_a_member_finds_no_meeting_and_changes_none()
    {
        Assert.Equal(HttpStatusCode.NotFound, await Status(factory.CreateClient(), "/2031-05-06"));
        Assert.Equal(HttpStatusCode.NotFound, await Status(SignedIn(), "/2031-05-06"));
        Assert.Equal(HttpStatusCode.NotFound, await Keep(factory.CreateClient(), "2031-05-06", Details));
        Assert.Equal(HttpStatusCode.NotFound, await Keep(SignedIn(), "2031-05-06", Details));
    }

    [Fact]
    public async Task A_member_reads_a_meeting_and_the_usual_agenda_until_its_own_is_out()
    {
        NeedsPostgres();
        var member = await Member();

        var next = await Read(member, "2031-05-06");
        Assert.Equal(("The Attic, by the stairs", false, false), (next.Place, next.Usual, next.MayChange));
        Assert.Equal(new Thing("Painting the attic", "Two colors.", null, null), Assert.Single(next.Agenda));
        Assert.Equal(new Told("The paint", "Blue or green."), Assert.Single(next.Parts));
        var later = await Read(member, "2031-05-20");
        Assert.True(later.Usual && later.Agenda[0].Speak == true);
        Assert.Equal("Approved by all", (await Read(member, "2031-04-01")).Decided![0].Outcome);
        Assert.Equal(HttpStatusCode.NotFound, await Status(member, "/2031-05-07"));
        Assert.Equal(HttpStatusCode.NotFound, await Keep(member, "2031-05-06", Details));
    }

    [Fact]
    public async Task The_zoom_details_an_admin_keeps_are_shown_to_members_and_nobody_else()
    {
        NeedsPostgres();
        var (admin, member) = (await Member(admin: true), await Member());
        Assert.True((await Read(admin, "2031-05-20")).MayChange);

        Assert.Equal(HttpStatusCode.NoContent, await Keep(admin, "2031-05-20", new { link = "https://example.zoom.us/j/1?pwd=made.up", number = "000 0000 0000", passcode = "made-up-word", phone = "(253) 555-0100", later = true }));

        var zoom = new Zoom("https://example.zoom.us/j/1?pwd=made.up", "000 0000 0000", "made-up-word", "(253) 555-0100");
        Assert.Equal(zoom, (await Read(member, "2031-05-20")).Zoom);
        Assert.Equal(zoom, (await Read(member, "2031-06-03")).Zoom);
        Assert.Null((await Read(member, "2031-04-01")).Zoom);

        // In the calendar: how to join for a member, and the page alone for anyone else.
        var theirs = (await Calendar(member, "2031-05-20")).Replace("\r\n ", "");
        Assert.Contains("made-up-word", theirs);
        Assert.Contains("LOCATION:The Attic\\, Escala", theirs);
        foreach (var other in new[] { factory.CreateClient(), SignedIn() })
        {
            var open = (await Calendar(other, "2031-05-20")).Replace("\r\n ", "");
            Assert.Contains("DTSTART;TZID=America/Los_Angeles:20310520T170000\r\n", open);
            Assert.Contains("/governance/meetings/2031-05-20", open);
            Assert.DoesNotContain("zoom", open);
            Assert.DoesNotContain("made-up-word", open);
            Assert.DoesNotContain("Attic", open);
        }
        var list = await factory.CreateClient().GetStringAsync("/api/governance/meetings", Ct);
        Assert.DoesNotContain("zoom.us", list);

        // Taken away again with no link, from this meeting alone.
        Assert.Equal(HttpStatusCode.NoContent, await Keep(admin, "2031-05-20", new { link = "" }));
        Assert.Null((await Read(member, "2031-05-20")).Zoom);
        Assert.NotNull((await Read(member, "2031-06-03")).Zoom);
        await Keep(admin, "2031-06-03", new { link = "" });
    }

    [Fact]
    public async Task The_annual_meeting_has_no_usual_agenda_and_the_same_details_for_later_meetings_pass_it_by()
    {
        NeedsPostgres();
        var (admin, member) = (await Member(admin: true), await Member());

        var annual = await Read(member, "2031-06-10");
        Assert.Equal((null, true), (annual.Place, annual.Usual));
        Assert.Empty(annual.Agenda);
        Assert.Equal("The vote", Assert.Single(annual.Parts).Title);

        await Keep(admin, "2031-06-03", new { link = "https://example.zoom.us/j/3", later = true });
        Assert.Null((await Read(member, "2031-06-10")).Zoom);
        await Keep(admin, "2031-06-03", new { link = "" });
        Assert.Equal(HttpStatusCode.NotFound, await Keep(admin, "2031-05-27", Details));
    }

    [Fact]
    public async Task The_form_opens_for_members_only()
    {
        NeedsPostgres();
        var member = await Member();

        var shown = await Read(member, "2031-05-27");
        Assert.Equal(("The Attic desk", "ada@example.com", true), (shown.Place, shown.Email, shown.Form));
        var form = await member.GetAsync("/api/governance/meetings/2031-05-27/form", Ct);
        Assert.Equal("application/pdf", form.Content.Headers.ContentType!.MediaType);
        Assert.StartsWith("%PDF", await form.Content.ReadAsStringAsync(Ct));
        Assert.Equal(HttpStatusCode.NotFound, await Status(member, "/2031-05-20/form"));
        Assert.Equal(HttpStatusCode.NotFound, await Status(SignedIn(), "/2031-05-27/form"));
        Assert.Equal(HttpStatusCode.NotFound, await Status(factory.CreateClient(), "/2031-05-27/form"));
    }

    [Fact]
    public async Task What_the_directors_were_sent_opens_for_members_only()
    {
        NeedsPostgres();
        var member = await Member();

        var shown = await Read(member, "2031-04-01");
        Assert.Equal((true, false), (shown.Package, shown.Form));
        Assert.Equal(new Thing("String", "Forty yards.", null, null), Assert.Single(Assert.Single(shown.Parts).Items!));
        Assert.Contains("made-up package", await member.GetStringAsync("/api/governance/meetings/2031-04-01/package", Ct));
        Assert.Equal(HttpStatusCode.NotFound, await Status(member, "/2031-05-06/package"));
        Assert.Equal(HttpStatusCode.NotFound, await Status(SignedIn(), "/2031-04-01/package"));
        Assert.Equal(HttpStatusCode.NotFound, await Status(factory.CreateClient(), "/2031-04-01/package"));
    }

    [Fact]
    public async Task A_date_with_no_time_and_a_closing_day_take_the_whole_day_in_a_calendar()
    {
        await Dates();
        var annual = await Calendar(factory.CreateClient(), "2031-06-10");
        Assert.Contains("DTSTART;VALUE=DATE:20310610\r\nDTEND;VALUE=DATE:20310611\r\n", annual);
        Assert.Contains("SUMMARY:Escala annual meeting\r\n", annual);
        var closing = await Calendar(factory.CreateClient(), "2031-05-27");
        Assert.Contains("DTSTART;VALUE=DATE:20310527\r\n", closing);
        Assert.Contains("SUMMARY:Escala Board nominations close at 5:00 PM\r\n", closing);
    }

    [Fact]
    public async Task How_to_join_is_kept_in_one_place_whoever_keeps_it()
    {
        var (admin, member) = (await Member(admin: true), await Member());

        await Tools().SetMeetingZoomAsync("2031-05-13", "https://example.zoom.us/j/9", passcode: "made-up-list", cancellationToken: Ct);
        Assert.Equal(new Zoom("https://example.zoom.us/j/9", "", "made-up-list"), (await Read(member, "2031-05-13")).Zoom);
        Assert.DoesNotContain("zoom.us", await factory.CreateClient().GetStringAsync("/api/governance/meetings", Ct));
        Assert.DoesNotContain("made-up-list", await Calendar(SignedIn(), "2031-05-13"));

        await Keep(admin, "2031-05-13", new { link = "https://example.zoom.us/j/10" });
        Assert.Equal("https://example.zoom.us/j/10", (await Read(member, "2031-05-13")).Zoom!.Link);
        Assert.Equal("https://example.zoom.us/j/10", (await Tools().MeetingsAsync(Ct)).Meetings.Single(m => m.Date == "2031-05-13").Zoom!.Link);
        await Tools().SetMeetingZoomAsync("2031-05-13", "", cancellationToken: Ct);
        Assert.Null((await Read(member, "2031-05-13")).Zoom);

        await Assert.ThrowsAsync<ModelContextProtocol.McpException>(() => Tools().SetMeetingZoomAsync("2031-05-13", "https://elsewhere.example/j/1", cancellationToken: Ct));
        await Assert.ThrowsAsync<ModelContextProtocol.McpException>(() => Tools().SetMeetingZoomAsync("2031-05-27", "https://example.zoom.us/j/1", cancellationToken: Ct));
    }

    [Fact]
    public async Task The_connector_keeps_a_date_changes_only_what_it_is_given_and_takes_it_away()
    {
        var member = await Member();
        var tools = Tools();

        var made = await tools.SetMeetingAsync("2032-02-03", time: "17:00", place: " The Attic ", agenda: [new("Kites", " String. ", true, null), new("Adjourn", "", false, "")], cancellationToken: Ct);
        Assert.Equal(("board", "17:00", "The Attic"), (made.Kind, made.Time, made.Place));
        Assert.Equal([new Item("Kites", "String.", true, null), new Item("Adjourn", null, null, null)], made.Agenda!);
        var shown = await Read(member, "2032-02-03");
        Assert.Equal(("The Attic", false), (shown.Place, shown.Usual));
        Assert.Equal(2, shown.Agenda.Length);

        // What is left out stays; what is given empty is cleared.
        var held = await tools.SetMeetingAsync("2032-02-03", time: "", agenda: [], line: "Moved to the roof.",
            decided: [new("Kites are allowed", null, null, "Approved by all")], parts: [new("The report", "Windy.", [])], cancellationToken: Ct);
        Assert.Equal((null, "The Attic", null, "Moved to the roof."), (held.Time, held.Place, held.Agenda, held.Line));
        Assert.Equal(new Part("The report", "Windy."), Assert.Single(held.Parts!));
        var listed = (await factory.CreateClient().GetFromJsonAsync<Listed[]>("/api/governance/meetings", Ct))!.Single(m => m.Date == "2032-02-03");
        Assert.Equal((null, "Moved to the roof.", false, true), (listed.Time, listed.Line, listed.Agenda, listed.Minutes));
        Assert.True((await Read(member, "2032-02-03")).Usual);
        Assert.Contains(await tools.MeetingsAsync(Ct) is var all ? all.Meetings : [], m => m.Date == "2032-02-03" && m.Decided![0].Outcome == "Approved by all");

        await tools.SetMeetingZoomAsync("2032-02-03", "https://example.zoom.us/j/2", cancellationToken: Ct);
        Assert.Equal("2032-02-03 is gone.", await tools.RemoveMeetingAsync("2032-02-03", Ct));
        Assert.Equal(HttpStatusCode.NotFound, await Status(member, "/2032-02-03"));
        await Assert.ThrowsAsync<ModelContextProtocol.McpException>(() => tools.RemoveMeetingAsync("2032-02-03", Ct));
        // Kept again, it has no way to join left over from before.
        await tools.SetMeetingAsync("2032-02-03", cancellationToken: Ct);
        Assert.Null((await Read(member, "2032-02-03")).Zoom);
        await tools.RemoveMeetingAsync("2032-02-03", Ct);
    }

    [Theory]
    [InlineData("the third of May", null, null, null)]
    [InlineData("2032-03-02", "social", null, null)]
    [InlineData("2032-03-02", null, "five", null)]
    [InlineData("2032-03-02", null, null, "../secrets.pdf")]
    [InlineData("2032-03-02", null, null, "packages/Kites.PDF")]
    public async Task The_connector_keeps_no_date_that_is_not_whole(string date, string? kind, string? time, string? package)
    {
        NeedsPostgres();
        await Assert.ThrowsAsync<ModelContextProtocol.McpException>(() => Tools().SetMeetingAsync(date, kind: kind, time: time, package: package, cancellationToken: Ct));
        await Assert.ThrowsAsync<ModelContextProtocol.McpException>(() => Tools().SetMeetingAsync("2032-03-02", agenda: [new("", null, null, null)], cancellationToken: Ct));
        Assert.DoesNotContain((await Tools().MeetingsAsync(Ct)).Meetings, m => m.Date == "2032-03-02");
    }

    [Fact]
    public async Task Only_a_zoom_link_is_kept_and_only_for_a_meeting_there_is()
    {
        NeedsPostgres();
        var admin = await Member(admin: true);

        Assert.Equal(HttpStatusCode.BadRequest, await Keep(admin, "2031-05-06", new { link = "https://elsewhere.example/j/1" }));
        Assert.Equal(HttpStatusCode.BadRequest, await Keep(admin, "2031-05-06", new { link = "https://example.zoom.us/j/1", passcode = new string('0', 41) }));
        Assert.Equal(HttpStatusCode.NotFound, await Keep(admin, "2031-05-07", Details));
    }

    [Theory]
    [InlineData("https://zoom.us/j/1", true)]
    [InlineData("https://us06web.zoom.us/j/1?pwd=a", true)]
    [InlineData("http://zoom.us/j/1", false)]
    [InlineData("https://notzoom.us/j/1", false)]
    [InlineData("https://zoom.us.elsewhere.example/j/1", false)]
    [InlineData("https://zoom.us@elsewhere.example/", false)]
    [InlineData("javascript:alert(1)//zoom.us", false)]
    [InlineData("zoom.us/j/1", false)]
    public void A_zoom_link_is_one_of_zooms_own(string link, bool expected) => Assert.Equal(expected, Zoom.IsZoomLink(link));

    [Fact]
    public void A_calendar_line_is_never_longer_than_it_may_be()
    {
        var meeting = new Meeting(new(2031, 5, 6), new(17, 0), "The Café; upstairs, at the back", null, null, null, null, null);
        var text = MeetingCalendar.Write(meeting, "https://escala.example/governance/meetings/2031-05-06", meeting.Place,
            new("https://example.zoom.us/j/1?pwd=" + new string('é', 90), "", "", ""), DateTimeOffset.UnixEpoch);

        Assert.All(text.Split("\r\n"), line => Assert.True(System.Text.Encoding.UTF8.GetByteCount(line) <= 75, line));
        Assert.Contains("LOCATION:The Café\\; upstairs\\, at the back\\, Escala", text.Replace("\r\n ", ""));
        Assert.EndsWith("END:VCALENDAR\r\n", text);
    }
}
