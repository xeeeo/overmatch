using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Overmatch.Sim;
using System.Security.Cryptography;

namespace Overmatch.Game;

internal sealed record Shot(string Id, int Second, int[] Focus, string Camera, bool? Hud)
{
    public int Tick => Second * World.TicksPerSecond;
}

internal sealed record Manifest(int Schema, string Scenario, string Mode, int? Seed, string[] Factions,
    string Weather, string Lighting, string Quality, int[] Resolution, int DurationSimSeconds, Shot[] Shots,
    string? Load = null)
{
    [JsonIgnore] public bool Benchmark => Mode == "benchmark";
    public static Manifest Read(string path)
    {
        if (!Path.IsPathFullyQualified(path) || new FileInfo(path).Length > 65536) throw new IOException("Require absolute manifest up to 64 KiB");
        var m = JsonSerializer.Deserialize<Manifest>(File.ReadAllBytes(path), new JsonSerializerOptions {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
        }) ?? throw new InvalidDataException("Empty manifest");
        var (w,h) = m.Scenario switch {
            "twin_rivers" => (96,80), "twilight_frost" => (192,192), "broken_crossing" => (128,96),
            "plain" => (96,96), "crossroads" => (112,112), "highlands" => (88,88),
            "oil_rush" => (104,104), "open_steppe" => (120,72),
            _ => throw new InvalidDataException("Unsupported map")
        };
        if (m.Schema != 1 || m.Seed is null or < 0 || m.Mode is not ("benchmark" or "showcase")
            || m.Weather != "after_rain" || m.Lighting != "dusk" || m.Quality is not ("low" or "high")
            || m.Resolution is not [1920,1080] || m.Factions is not ["coalition","directorate"]
            || m.DurationSimSeconds is < 1 or > 900 || m.Shots is not {Length: >0 and <=64}
            || (m.Load != null && (m.Scenario != "broken_crossing" || m.Load != (m.Benchmark ? "army" : "column"))))
            throw new InvalidDataException("Invalid schema, seed, preset, load or duration");
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int prev = 0;
        foreach (var s in m.Shots)
        {
            if (s is null || !Regex.IsMatch(s.Id, @"\A[a-z][a-z0-9_-]{0,39}\z") || !ids.Add(s.Id)
                || s.Second <= prev || s.Second > m.DurationSimSeconds || s.Hud == null
                || s.Camera is not ("rts" or "inspection") || s.Focus is not [>=0,>=0] || s.Focus[0]>=w || s.Focus[1]>=h)
                throw new InvalidDataException("Invalid shot or duplicate ID");
            prev = s.Second;
        }
        return m;
    }
}

internal sealed class Coordinates : JsonConverter<Vec2>
{
    public override Vec2 Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o) => throw new NotSupportedException();
    public override void Write(Utf8JsonWriter w, Vec2 p, JsonSerializerOptions o)
    {
        w.WriteStartArray(); w.WriteNumberValue(p.X); w.WriteNumberValue(p.Y); w.WriteEndArray();
    }
}

internal static class Ledger
{
    static readonly JsonSerializerOptions Options = new() { IncludeFields = true, Converters = { new Coordinates() } };
    public static string Json(object value) => JsonSerializer.Serialize(value, Options);
    public static string Digest(World w)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(JsonSerializer.SerializeToUtf8Bytes(new {
            w.Tick, w.Winner, w.Seed, w.Piles, w.Hazards, w.Crates, w.Reveals,
            entities = w.Entities.OrderBy(e=>e.Id),
            projectiles = w.Projectiles.OrderBy(p=>p.Id),
            players = w.Players.Select(p=>new { p.Id,p.Cash,p.Xp,p.Points,p.Rank,p.PowerSupply,p.PowerDemand,
                p.Eliminated,p.TotalEarned,p.TunnelPool, upgrades=p.Upgrades.Order(StringComparer.Ordinal),
                powers=p.PowersOwned.Order(StringComparer.Ordinal).Select(id=>new {id,ready=p.PowerReadyAt(id)}) })
        }, Options));
        foreach (var p in w.Players) hash.AppendData(w.Vision.Raw(p.Id));
        return Convert.ToHexString(hash.GetHashAndReset());
    }
}
