using System.Buffers.Binary;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Overmatch.NetLab;

internal static class Wire
{
    public const int InputLimit = 2048, ViewLimit = 262144;
    static readonly JsonSerializerOptions Options = new() {
        UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow, MaxDepth=8
    };

    public static async Task<int> Send<T>(Stream stream, T value, int limit, CancellationToken token)
    {
        byte[] payload = JsonSerializer.SerializeToUtf8Bytes(value,Options);
        if (payload.Length > limit) throw new InvalidDataException("Frame too large");
        var packet = new byte[4+payload.Length];
        BinaryPrimitives.WriteInt32BigEndian(packet,payload.Length);
        payload.CopyTo(packet,4);
        await stream.WriteAsync(packet,token);
        return packet.Length;
    }

    public static async Task<T> Read<T>(Stream stream, int limit, CancellationToken token) where T:class
    {
        var header = new byte[4];
        await stream.ReadExactlyAsync(header,token);
        int length = BinaryPrimitives.ReadInt32BigEndian(header);
        if (length <= 0 || length > limit) throw new InvalidDataException("Bad frame length");
        var payload = new byte[length];
        await stream.ReadExactlyAsync(payload,token);
        return JsonSerializer.Deserialize<T>(payload,Options) ?? throw new InvalidDataException("Empty message");
    }
}
