using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Npgsql;

namespace Escala.Surveys;

/// <summary>
/// Gives the address a request came from a name the app can count by without
/// keeping the address: a keyed hash of it. The same address always gets the
/// same name, and the name can't be turned back into the address without the
/// key, which the app makes for itself and stores sealed.
/// </summary>
public sealed class SourceNamer(NpgsqlDataSource database, IDataProtectionProvider protection)
{
    private readonly IDataProtector protector = protection.CreateProtector("escala.sources");
    private readonly SemaphoreSlim gate = new(1, 1);
    private byte[]? key;

    public async Task<string> NameAsync(IPAddress? address, CancellationToken cancellationToken)
    {
        var secret = key ?? await LoadKeyAsync(cancellationToken);
        return Convert.ToHexStringLower(HMACSHA256.HashData(secret, Network(address)).AsSpan(0, 10));
    }

    /// <summary>
    /// What is hashed: an IPv4 address whole, and the first half of an IPv6
    /// address, since one household is usually given all of the second half.
    /// </summary>
    public static byte[] Network(IPAddress? address)
    {
        if (address is null)
        {
            return [];
        }
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }
        var bytes = address.GetAddressBytes();
        return address.AddressFamily == AddressFamily.InterNetworkV6 ? bytes[..8] : bytes;
    }

    private async Task<byte[]> LoadKeyAsync(CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            if (key is not null)
            {
                return key;
            }
            await using var connection = await database.OpenConnectionAsync(cancellationToken);
            // The first start makes the key; every copy of the app then reads the one that was kept.
            await using (var make = new NpgsqlCommand("insert into sealed_keys (name, value) values ('sources', $1) on conflict (name) do nothing", connection))
            {
                make.Parameters.AddWithValue(protector.Protect(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))));
                await make.ExecuteNonQueryAsync(cancellationToken);
            }
            await using var read = new NpgsqlCommand("select value from sealed_keys where name = 'sources'", connection);
            var kept = (string)(await read.ExecuteScalarAsync(cancellationToken))!;
            return key = Convert.FromBase64String(protector.Unprotect(kept));
        }
        finally
        {
            gate.Release();
        }
    }
}
