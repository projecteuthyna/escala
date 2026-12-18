using System.Xml.Linq;
using Escala.Storage;
using Npgsql;
using Xunit;

namespace Escala.Tests;

/// <summary>Runs against a real Postgres when ESCALA_TEST_POSTGRES names one, as the build does.</summary>
public sealed class SessionKeyRingTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_stored_key_is_read_back_by_the_next_start()
    {
        var connection = Environment.GetEnvironmentVariable("ESCALA_TEST_POSTGRES");
        Assert.SkipWhen(string.IsNullOrEmpty(connection), "ESCALA_TEST_POSTGRES is not set.");
        await using var database = NpgsqlDataSource.Create(connection!);
        await Database.PrepareAsync(database, Ct);
        await Database.PrepareAsync(database, Ct); // a second start changes nothing
        var name = $"key-{Guid.NewGuid()}";

        new SessionKeyRing(database).StoreElement(new XElement("key", new XAttribute("id", name)), name);

        Assert.Contains(new SessionKeyRing(database).GetAllElements(), k => k.Attribute("id")?.Value == name);

        // It isn't a real key, so it isn't left for an app started against this database to read.
        await using var remove = database.CreateCommand("delete from session_keys where name = $1");
        remove.Parameters.AddWithValue(name);
        await remove.ExecuteNonQueryAsync(Ct);
    }
}
