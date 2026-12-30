using System.Buffers.Binary;
using System.IO.Compression;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Threading.Channels;

namespace Overmatch.Game.Lan;

/// <summary>Single guest, explicit private IPv4 interface. No discovery, persistent keys or router configuration.</summary>
internal sealed class LanLink : IDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private readonly Channel<Packet> _out = Channel.CreateBounded<Packet>(48);
    private readonly Channel<Packet> _in = Channel.CreateBounded<Packet>(64);
    private readonly string _content;
    private readonly Task _worker;
    private volatile string? _error, _invite;
    private volatile bool _connected;
    private volatile string _phase="Connecting to host…";
    internal string Phase => _phase;
    internal string? Error => _error;
    internal string? Invite => _invite;
    internal bool Connected => _connected;
    internal bool Host { get; }
    internal bool Read(out Packet? packet) => _in.Reader.TryRead(out packet);
    internal void Send(Packet packet)
    {
        if (!_out.Writer.TryWrite(packet)) Fail("Connection too slow. Return to the lobby.");
    }

    internal static bool Local(IPAddress ip) => ip.AddressFamily==AddressFamily.InterNetwork &&
        ip.GetAddressBytes() is [10,_,_,_] or [172,>=16 and <=31,_,_] or [192,168,_,_] or [169,254,_,_] or [127,_,_,_];

    internal static string[] Addresses()
    {
        try
        {
            return NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up)
                .SelectMany(n=>n.GetIPProperties().UnicastAddresses).Select(a=>a.Address)
                .Where(a=>Local(a) && !IPAddress.IsLoopback(a)).Select(a=>a.ToString())
                .Distinct().Append("127.0.0.1").ToArray();
        }
        catch (NetworkInformationException) { return ["127.0.0.1"]; }
    }

    internal LanLink(bool host, string addressOrInvite, string content)
    {
        Host=host;
        if (host) _phase="Waiting for a guest…";
        _content=content;
        _worker=Task.Run(async () =>
        {
            try
            {
                if (host) await Listen(addressOrInvite,_stop.Token);
                else await Join(addressOrInvite,_stop.Token);
            }
            catch (Exception e)
            {
                if (!_stop.IsCancellationRequested)
                    Fail(e switch
                    {
                        OperationCanceledException when _connected => "Lost contact with the other player.",
                        OperationCanceledException when Host => "Invitation expired. Create a new lobby.",
                        OperationCanceledException => _phase+" Timed out.",
                        SocketException { SocketErrorCode: SocketError.ConnectionRefused } =>
                            "Lobby closed. Ask the host for a new invitation.",
                        SocketException { SocketErrorCode: SocketError.AccessDenied } =>
                            "Access denied. Allow Local Network for Overmatch.",
                        System.Security.Authentication.AuthenticationException => "Host verification failed. Check the invitation.",
                        SocketException se => "Cannot reach the other player ("+se.SocketErrorCode+").",
                        FormatException => "Paste the complete invitation from the host.",
                        InvalidDataException => "Incompatible or invalid match data.",
                        IOException => "The other player disconnected.",
                        _ => "Connection failed ("+e.GetType().Name+")."
                    });
            }
        });
    }

    private static string Fingerprint(X509Certificate cert) => cert.GetCertHashString(HashAlgorithmName.SHA256)[..16];

    private async Task Listen(string address, CancellationToken token)
    {
        var ip=IPAddress.Parse(address);
        if (!Local(ip)) throw new FormatException();
        using var key=RSA.Create(2048);
        var request=new CertificateRequest("CN=overmatch.lan",key,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
        using var cert=request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5),DateTimeOffset.UtcNow.AddDays(1));
        string code=Convert.ToHexString(RandomNumberGenerator.GetBytes(8));
        using var listener=new TcpListener(ip,0);
        listener.Start(2);
        _invite=$"{listener.LocalEndpoint}/{Fingerprint(cert)}/{code}";
        using var expiry=CancellationTokenSource.CreateLinkedTokenSource(token);
        expiry.CancelAfter(TimeSpan.FromMinutes(10));
        while (true)
        {
            using var peer=await listener.AcceptTcpClientAsync(expiry.Token);
            if (peer.Client.RemoteEndPoint is not IPEndPoint remote || !Local(remote.Address)) continue;
            _phase="Guest reached the host. Checking invitation…";
            peer.NoDelay=true;
            using var stream=new SslStream(peer.GetStream());
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(expiry.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(8));
            try
            {
                await stream.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate=cert },timeout.Token);
                var hello=await Receive(stream,4096,timeout.Token);
                if (hello.Kind!="join" || hello.Value!=code) continue;
                var build=await Receive(stream,4096,timeout.Token);
                if (build.Kind!="build" || build.Number!=LanProtocol.Version || build.Value!=_content)
                {
                    await Write(stream,new("mismatch"),timeout.Token);
                    continue;
                }
                await Write(stream,new("accepted"),timeout.Token);
            }
            catch (Exception) when (!expiry.IsCancellationRequested)
            {
                _phase="Guest handshake failed. Waiting for a retry…";
                continue;
            }
            listener.Stop();
            _invite=null;
            await Pump(stream,token);
            return;
        }
    }

    private async Task Join(string invite, CancellationToken token)
    {
        var parts=invite.Trim().ToUpperInvariant().Split('/');
        if (parts.Length!=3 || !IPEndPoint.TryParse(parts[0],out var endpoint) ||
            !Local(endpoint.Address) || endpoint.Port<1024 || parts[1].Length!=16 || parts[2].Length!=16 ||
            !parts[1].All(Uri.IsHexDigit) || !parts[2].All(Uri.IsHexDigit)) throw new FormatException();
        using var peer=new TcpClient(AddressFamily.InterNetwork) { NoDelay=true };
        _phase="Contacting "+endpoint.Address+"…";
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        await peer.ConnectAsync(endpoint,timeout.Token);
        _phase="Verifying host certificate…";
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        using var stream=new SslStream(peer.GetStream(),false,
            (_,cert,_,_)=>cert!=null && Fingerprint(cert)==parts[1]);
        await stream.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost="overmatch.lan" },timeout.Token);
        _phase="Checking game version and data…";
        await Write(stream,new("join",parts[2]),timeout.Token);
        await Write(stream,new("build",_content,LanProtocol.Version),timeout.Token);
        var response=await Receive(stream,4096,timeout.Token);
        if (response.Kind!="accepted") { Fail("Version or game data differs. Use matching builds."); return; }
        await Pump(stream,token);
    }

    private async Task Pump(SslStream stream, CancellationToken token)
    {
        _phase="Connected";
        _connected=true;
        using var linked=CancellationTokenSource.CreateLinkedTokenSource(token);
        async Task ReadLoop()
        {
            while (true)
            {
                using var deadline=CancellationTokenSource.CreateLinkedTokenSource(linked.Token);
                deadline.CancelAfter(TimeSpan.FromSeconds(25));
                var data=await Receive(stream,Host ? 16384 : 2_097_152,deadline.Token);
                if (data.Kind=="ping") continue;
                if (!_in.Writer.TryWrite(data))
                {
                    Fail("Incoming commands exceeded the lobby or match queue.");
                    return;
                }
            }
        }
        async Task WriteLoop()
        {
            while (true)
            {
                using var idle=CancellationTokenSource.CreateLinkedTokenSource(linked.Token);
                idle.CancelAfter(TimeSpan.FromSeconds(3));
                Packet next;
                try { next=await _out.Reader.ReadAsync(idle.Token); }
                catch (OperationCanceledException) when (!linked.IsCancellationRequested) { next=new("ping"); }
                await Write(stream,next,linked.Token);
            }
        }
        var read=ReadLoop();
        var write=WriteLoop();
        try { await await Task.WhenAny(read,write); }
        finally
        {
            linked.Cancel();
            try { await Task.WhenAll(read,write); } catch { /* First termination is reported by the worker. */ }
        }
    }

    private static async Task Write(Stream stream, Packet packet, CancellationToken token)
    {
        var raw=LanProtocol.Encode(packet);
        if (raw.Length>2_097_152) throw new InvalidDataException();
        using var buffer=new MemoryStream();
        buffer.Position=8;
        using (var zip=new DeflateStream(buffer,CompressionLevel.Fastest,true)) zip.Write(raw);
        int size=(int)buffer.Length;
        BinaryPrimitives.WriteInt32BigEndian(buffer.GetBuffer(),size-8);
        BinaryPrimitives.WriteInt32BigEndian(buffer.GetBuffer().AsSpan(4),raw.Length);
        await stream.WriteAsync(buffer.GetBuffer().AsMemory(0,size),token);
    }

    private static async Task<Packet> Receive(Stream stream, int limit, CancellationToken token)
    {
        var header=new byte[8];
        await stream.ReadExactlyAsync(header,token);
        int n=BinaryPrimitives.ReadInt32BigEndian(header);
        int size=BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(4));
        if (n<1 || n>limit || size<1 || size>limit) throw new InvalidDataException();
        var compressed=new byte[n];
        await stream.ReadExactlyAsync(compressed,token);
        using var zip=new DeflateStream(new MemoryStream(compressed),CompressionMode.Decompress);
        var raw=new byte[size];
        zip.ReadExactly(raw);
        if (zip.ReadByte()!=-1) throw new InvalidDataException();
        return LanProtocol.Decode(raw);
    }

    internal void Fail(string message)
    {
        _error=message;
        _stop.Cancel();
    }

    public void Dispose()
    {
        _stop.Cancel();
        _ = _worker.ContinueWith(_=>_stop.Dispose(),TaskScheduler.Default);
    }
}
