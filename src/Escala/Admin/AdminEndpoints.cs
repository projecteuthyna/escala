using System.Diagnostics;
using Escala.Accounts;
using Escala.Governance;
using Escala.Membership;
using Escala.Messages;
using Escala.Surveys;

namespace Escala.Admin;

/// <summary>
/// One person as the admin pages show them: the account they sign in with,
/// which the directory keeps, and their membership, which the app keeps.
/// Either can be there without the other.
/// </summary>
public sealed record Person(Guid Id, DirectoryAccount? Account, KeptMembership? Membership);

/// <summary>Everyone there is. Directory says whether the accounts could be read: "ok", "refused" or "down".</summary>
public sealed record People(string Directory, Person[] Everyone);

/// <summary>Something the site rests on: "ok", "refused" where the service isn't allowed it, or "down".</summary>
public sealed record Check(string Name, string State, long Ms);

/// <summary>How many people there are. What comes from the directory is null when it can't be read.</summary>
public sealed record Numbers(int? Accounts, int? NewAccounts, int Members, int NewMembers, int? Active);

public sealed record SiteStanding(string Version, DateTimeOffset RunningSince, Check[] Checks, JobStanding[] Jobs, Pending? Pending, BusyLink[] BusyLinks, Numbers? Numbers, MailboxStanding[] Mailboxes);

/// <summary>The traffic, and whether the logs could be read: "ok", "refused" or "down".</summary>
public sealed record TrafficRead(string State, Traffic? Traffic);

public static class AdminEndpoints
{
    /// <summary>How far back "new" and "active" look.</summary>
    public const int RecentDays = 30;

    public static void MapAdmin(this WebApplication app, string version)
    {
        var runningSince = DateTimeOffset.UtcNow;

        // For admins. To anyone else there is nothing here.
        var admin = app.MapGroup("/api/admin").AddEndpointFilter(async (context, next) =>
            !Access.MayAdminister(context.HttpContext.User) ? Results.NotFound()
            : context.HttpContext.RequestServices.GetService<AdminStore>() is null ? Results.StatusCode(StatusCodes.Status503ServiceUnavailable)
            : await next(context));
        static AdminStore Store(HttpContext context) => context.RequestServices.GetRequiredService<AdminStore>();

        admin.MapGet("/people", async (HttpContext context, IAccountDirectory directory, CancellationToken cancellationToken) =>
        {
            var reading = ReadAsync(context, () => directory.ListAsync(cancellationToken));
            var kept = (await Store(context).MembershipsAsync(null, cancellationToken)).ToDictionary(m => m.Id);
            var (state, accounts, _) = await reading;
            var everyone = (accounts ?? []).Select(a => new Person(a.Id, a, kept.GetValueOrDefault(a.Id))).ToList();
            var there = everyone.Select(p => p.Id).ToHashSet();
            everyone.AddRange(kept.Values.Where(m => !there.Contains(m.Id)).Select(m => new Person(m.Id, null, m)));
            return new People(state, [.. everyone]);
        });

        admin.MapGet("/people/{id:guid}", async (Guid id, HttpContext context, IAccountDirectory directory, CancellationToken cancellationToken) =>
        {
            var reading = ReadAsync(context, () => directory.FindAsync(id, cancellationToken));
            var kept = (await Store(context).MembershipsAsync(id, cancellationToken)).FirstOrDefault();
            var (state, account, _) = await reading;
            return account is null && kept is null && state == "ok" ? Results.NotFound() : Results.Ok(new People(state, [new Person(id, account, kept)]));
        });

        // Makes a member of an account. The name and the email it starts with are the directory's, so the account has to be there.
        admin.MapPost("/people/{id:guid}/add", async (Guid id, HttpContext context, IAccountDirectory directory, CancellationToken cancellationToken) =>
        {
            var (state, account, _) = await ReadAsync(context, () => directory.FindAsync(id, cancellationToken));
            if (state != "ok")
            {
                return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
            }
            if (account is null)
            {
                return Results.NotFound();
            }
            var name = account.Name.Trim() is { Length: > 0 } given ? given : account.Email;
            return await context.RequestServices.GetRequiredService<MembershipStore>().AddAsync(id, name, account.Email, SurveyEndpoints.AccountOf(context.User), cancellationToken) ? Results.NoContent() : Results.Conflict();
        });

        // The messages people have asked us to look at: leaving one as it is, or deleting it for everyone.
        admin.MapGet("/reports", (HttpContext context, CancellationToken cancellationToken) => Store(context).ReportsAsync(cancellationToken));
        admin.MapPost("/reports/{message:long}/keep", async (long message, HttpContext context, CancellationToken cancellationToken) =>
            await Store(context).KeepReportedAsync(message, cancellationToken) ? Results.NoContent() : Results.NotFound());
        admin.MapPost("/reports/{message:long}/delete", async (long message, HttpContext context, CancellationToken cancellationToken) =>
            await context.RequestServices.GetRequiredService<MessageStore>().RemoveReportedAsync(message, cancellationToken) == Outcome.Done ? Results.NoContent() : Results.NotFound());

        admin.MapGet("/site", async (HttpContext context, IAccountDirectory directory, CancellationToken cancellationToken) =>
        {
            var store = Store(context);
            var since = DateTimeOffset.UtcNow.AddDays(-RecentDays);
            var accounts = ReadAsync(context, () => directory.ListAsync(cancellationToken));
            var documents = context.RequestServices.GetService<IDocuments>() is { } kept
                ? ReadAsync(context, () => kept.ReadAsync("site/policies/index.json", cancellationToken))
                : null;
            var mail = context.RequestServices.GetService<IMailboxes>();
            var mailboxes = Task.WhenAll((mail?.Addresses ?? []).Select(async address =>
            {
                var (state, unread, _) = await ReadAsync(context, async () => (int?)await mail!.UnreadAsync(address, cancellationToken));
                return new MailboxStanding(address, state, unread);
            }));
            var database = await ReadAsync(context, async () => (
                Pending: await store.PendingAsync(cancellationToken),
                BusyLinks: await store.BusyLinksAsync(cancellationToken),
                Memberships: await store.MembershipsAsync(null, cancellationToken),
                Wrote: await store.WroteSinceAsync(since, cancellationToken),
                Jobs: await context.RequestServices.GetRequiredService<JobLog>().StandingsAsync(cancellationToken)));
            var directoryRead = await accounts;

            var checks = new List<Check> { new("database", database.State, database.Ms), new("directory", directoryRead.State, directoryRead.Ms) };
            if (documents is not null)
            {
                // The list of rules is always there, so finding nothing is a container that isn't as it should be.
                var read = await documents;
                checks.Add(new("documents", read is { State: "ok", Value: null } ? "down" : read.State, read.Ms));
            }

            Numbers? numbers = null;
            if (database.State == "ok")
            {
                var members = database.Value.Memberships.Where(m => m.State == "member").ToArray();
                var active = directoryRead.Value?.Where(a => a.LastSignInAt > since).Select(a => a.Id).Union(database.Value.Wrote).Count();
                numbers = new(directoryRead.Value?.Length, directoryRead.Value?.Count(a => a.CreatedAt > since), members.Length, members.Count(m => m.MemberAt > since), active);
            }
            return new SiteStanding(version, runningSince, [.. checks], database.State == "ok" ? database.Value.Jobs : [], database.State == "ok" ? database.Value.Pending : null, database.State == "ok" ? database.Value.BusyLinks : [], numbers, await mailboxes);
        });

        admin.MapGet("/traffic", async (HttpContext context, CancellationToken cancellationToken) =>
        {
            if (context.RequestServices.GetService<ISiteLogs>() is not { } logs)
            {
                return new TrafficRead("down", null);
            }
            var (state, traffic, _) = await ReadAsync(context, () => logs.TrafficAsync(cancellationToken));
            return new TrafficRead(state, traffic);
        });
    }

    /// <summary>Reads something the site rests on, and says how that went rather than failing: a page about what is wrong has to come up when something is.</summary>
    private static async Task<(string State, T? Value, long Ms)> ReadAsync<T>(HttpContext context, Func<Task<T>> read)
    {
        var watch = Stopwatch.StartNew();
        try
        {
            var value = await read();
            return ("ok", value, watch.ElapsedMilliseconds);
        }
        catch (Exception error) when (!context.RequestAborted.IsCancellationRequested)
        {
            context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(AdminEndpoints)).LogWarning(error, "Something the admin pages show couldn't be read.");
            return (error is DirectoryRefusedException or LogsRefusedException or MailRefusedException or Azure.RequestFailedException { Status: 403 } ? "refused" : "down", default, watch.ElapsedMilliseconds);
        }
    }
}
