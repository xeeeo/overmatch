using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using Overmatch.Game;
using Overmatch.Sim;
using Overmatch.Sim.Data;

namespace Overmatch.NetLab;

internal sealed record Hello(int Version, string Map, string Content);
internal sealed record PlayerReport(int Slot, int Views, int FirstContact, int FirstAck, int Accepted, bool DamageSeen);

/// <summary>A bounded loopback experiment. No network listener is added to the game.</summary>
internal static class Program
{
    const int Duration=240, Slots=2;
    static readonly TimeSpan Timeout = TimeSpan.FromSeconds(22);

    static World Start(GameRules rules)
    {
        var w=new World(rules,rules.Map("broken_crossing"),["coalition","directorate"],2030);
        w.PlaceBuilding("coalition_command_post",0,12,46);
        w.PlaceBuilding("directorate_command_bunker",1,112,46);
        for (int i=0;i<3;i++)
        {
            w.Spawn("coalition_bulwark",0,new Vec2(49-4*i,47));
            w.Spawn("directorate_vanguard",1,new Vec2(79+4*i,49),MathF.PI);
        }
        w.Vision.Recompute(w.Entities);
        return w;
    }

    static async Task<PlayerReport> Pilot(NetworkStream stream, Hello build, int delay, List<View> tape, CancellationToken token)
    {
        await Wire.Send(stream,build,Wire.InputLimit,token);
        if (await Wire.Read<Hello>(stream,Wire.InputLimit,token)!=build) throw new InvalidDataException("Build mismatch");
        int views=0, first=-1, ack=-1;
        bool damage=false;
        var hp=new Dictionary<int,float>();
        while (true)
        {
            var v=await Wire.Read<View>(stream,Wire.ViewLimit,token);
            if (v.Tick!=views*2) throw new InvalidDataException("Unexpected timeline");
            views++;
            tape.Add(v);
            var enemy=v.Contacts.FirstOrDefault(e=>e.Owner>=0 && e.Owner!=v.Slot);
            if (v.Tick==0)
            {
                if (enemy!=null) throw new InvalidDataException("Leaked spawn");
                int[] ids=v.Contacts.Where(e=>e.Owner==v.Slot && (e.Type=="coalition_bulwark" || e.Type=="directorate_vanguard"))
                    .Select(e=>e.Id).ToArray();
                if (ids.Length!=3) throw new InvalidDataException("Missing army");
                if (delay>0) await Task.Delay(delay,token);
                await Wire.Send(stream,new Order(1,0,"advance",ids,v.Slot==0?79:49,48),Wire.InputLimit,token);
            }
            if (enemy!=null && first<0) first=v.Tick;
            if (ack<0 && v.Ack==1) ack=v.Tick;
            foreach (var e in v.Contacts)
            {
                if (hp.TryGetValue(e.Id,out var before) && e.Hp<before) damage=true;
                hp[e.Id]=e.Hp;
            }
            if (v.Tick==Duration) return new(v.Slot,views,first,ack,v.Accepted,damage);
        }
    }

    static async Task Receive(NetworkStream stream, ChannelWriter<Order> writer, CancellationToken token)
    {
        while (true)
        {
            var input=await Wire.Read<Order>(stream,Wire.InputLimit,token);
            if (!writer.TryWrite(input)) throw new InvalidDataException("Input backlog");
        }
    }

    static async Task<int> Publish(NetworkStream stream, ChannelReader<View> reader, CancellationToken token)
    {
        int bytes=0;
        await foreach (var frame in reader.ReadAllAsync(token))
            bytes+=await Wire.Send(stream,frame,Wire.ViewLimit,token);
        return bytes;
    }

    public static async Task Main(string[] args)
    {
        if (args.Length>1 || args.Length==1 && args[0]!="--delay") throw new ArgumentException("Optional --delay only");
        var data=Directory.GetFiles("game/data","*.json",SearchOption.AllDirectories)
            .Select(p=>new DataFile(Path.GetRelativePath("game/data",p).Replace('\\','/'),File.ReadAllText(p)))
            .OrderBy(d=>d.Path,StringComparer.Ordinal).ToArray();
        var rules=GameRules.Load(data);
        var world=Start(rules);
        var content=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(data))));
        var hello=new Hello(1,world.MapDef.Id,content);
        using var cts=new CancellationTokenSource(Timeout);
        var token=cts.Token;
        using var server=new TcpListener(IPAddress.Loopback,0);
        server.Start(Slots);
        var endpoint=(IPEndPoint)server.LocalEndpoint;
        var clients=new List<TcpClient>();
        var players=new List<Task<PlayerReport>>();
        var inputs=new List<Channel<Order>>();
        var outputs=new List<Channel<View>>();
        var readers=new List<Task>();
        var writers=new List<Task<int>>();
        var seats=new List<Authority>();
        var journal=new List<(int Tick,int Slot,Order Order,Command Command)>();
        List<View>[] tapes=[[],[]];
        try
        {
            for (int slot=0;slot<Slots;slot++)
            {
                var pilot=new TcpClient { NoDelay=true };
                clients.Add(pilot);
                await pilot.ConnectAsync(endpoint,token);
                var peer=await server.AcceptTcpClientAsync(token);
                clients.Add(peer);
                peer.NoDelay=true;
                var stream=peer.GetStream();
                players.Add(Pilot(pilot.GetStream(),hello,args.Length==1 && slot==1?180:0,tapes[slot],token));
                if (await Wire.Read<Hello>(stream,Wire.InputLimit,token)!=hello) throw new InvalidDataException("Incompatible player");
                await Wire.Send(stream,hello,Wire.InputLimit,token);
                inputs.Add(Channel.CreateBounded<Order>(16));
                outputs.Add(Channel.CreateBounded<View>(8));
                readers.Add(Receive(stream,inputs[slot].Writer,token));
                writers.Add(Publish(stream,outputs[slot].Reader,token));
                seats.Add(new Authority(world,slot));
            }
            server.Stop();
            void Broadcast()
            {
                for (int slot=0;slot<Slots;slot++)
                    if (!outputs[slot].Writer.TryWrite(seats[slot].Snapshot())) throw new IOException("Slow client");
            }
            Broadcast();
            var clock=Stopwatch.StartNew();
            while (world.Tick<Duration)
            {
                var due=TimeSpan.FromSeconds((world.Tick+1)/(double)World.TicksPerSecond)-clock.Elapsed;
                if (due>TimeSpan.Zero) await Task.Delay(due,token);
                for (int slot=0;slot<Slots;slot++)
                {
                    if (readers[slot].IsCompleted) await readers[slot];
                    if (writers[slot].IsCompleted) await writers[slot];
                    for (int n=0;n<16 && inputs[slot].Reader.TryRead(out var order);n++)
                        if (seats[slot].Admit(order) is { } command)
                        {
                            journal.Add((world.Tick+1,slot,order,command));
                            world.Submit(command);
                        }
                }
                world.Step();
                if (world.Tick%2==0) Broadcast();
            }
            clock.Stop();
            foreach (var channel in outputs) channel.Writer.Complete();
            var bytes=await Task.WhenAll(writers);
            var reports=await Task.WhenAll(players);
            if (reports.Any(p=>p.FirstContact<=0 || p.FirstAck<0 || !p.DamageSeen || p.Accepted!=1))
                throw new InvalidDataException(JsonSerializer.Serialize(reports));
            // Same-build audit only. Clients never need to simulate or receive the host's private ledger.
            var replay=Start(rules);
            while (replay.Tick<world.Tick)
            {
                foreach (var entry in journal.Where(e=>e.Tick==replay.Tick+1))
                    replay.Submit(entry.Command);
                replay.Step();
            }
            string digest=Ledger.Digest(world);
            if (digest!=Ledger.Digest(replay)) throw new InvalidDataException("Replay divergence");
            if (Environment.GetEnvironmentVariable("OVERMATCH_TAPE") is { Length: >0 } path)
            {
                using var output = new FileStream(path,FileMode.CreateNew);
                JsonSerializer.Serialize(output,tapes);
            }
            Console.WriteLine(JsonSerializer.Serialize(new {
                hello, world.Tick, seconds=clock.Elapsed.TotalSeconds, snapshotBytes=bytes,
                pilots=reports, orders=journal.Select(e=>new { e.Tick,e.Slot,e.Order }), replay=digest
            },new JsonSerializerOptions { WriteIndented=true }));
        }
        finally
        {
            cts.Cancel();
            foreach (var socket in clients) socket.Dispose();
            try { await Task.WhenAll(readers.Concat(writers).Concat(players)); }
            catch (Exception) when (cts.IsCancellationRequested) { /* Await cancellation during teardown. */ }
        }
    }
}
