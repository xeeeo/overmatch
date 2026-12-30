namespace Overmatch.Sim;

/// <summary>Direction-to-target for every cell, from one Dijkstra pass out of the target cell. Shared by every unit heading to that cell.</summary>
public sealed class FlowField
{
    public int TargetX { get; }
    public int TargetY { get; }
    public Locomotor Locomotor { get; }
    public int GridVersion { get; }
    private readonly float[] _dist;
    public float[] Dist { get { Settle(-1); return _dist; } }
    private Vec2[]? _directions;
    public Vec2[] Dir => _directions ??= Enumerable.Range(0, Dist.Length).Select(Direction).ToArray();
    private readonly Graph? _graph;

    private readonly int _w;
    private readonly int _h;
    private readonly MapGrid _grid;

    private FlowField(MapGrid grid, int tx, int ty, Locomotor loco, Graph? graph = null)
    {
        _grid = grid;
        _w = grid.Width;
        _h = grid.Height;
        TargetX = tx;
        TargetY = ty;
        Locomotor = loco;
        GridVersion = grid.Version;
        _dist = new float[_w * _h];
        _graph = graph;
        if (graph == null) _directions = new Vec2[Dist.Length];
    }

    private static readonly (int dx, int dy, float cost)[] Neighbours =
    {
        (1, 0, 1f), (-1, 0, 1f), (0, 1, 1f), (0, -1, 1f),
        (1, 1, 1.41421f), (-1, 1, 1.41421f), (1, -1, 1.41421f), (-1, -1, 1.41421f),
    };

    public static FlowField Build(MapGrid grid, int tx, int ty, Locomotor loco)
    {
        var f = new FlowField(grid, tx, ty, loco);
        Array.Fill(f._dist, float.PositiveInfinity);
        if (!grid.IsPassable(tx, ty, loco)) return f;

        var pq = new PriorityQueue<int, float>();
        var start = ty * f._w + tx;
        f._dist[start] = 0f;
        pq.Enqueue(start, 0f);

        while (pq.TryDequeue(out var idx, out var d))
        {
            if (d > f._dist[idx]) continue;
            var x = idx % f._w;
            var y = idx / f._w;
            foreach (var (dx, dy, cost) in Neighbours)
            {
                var nx = x + dx;
                var ny = y + dy;
                if (!grid.IsPassable(nx, ny, loco)) continue;
                // No corner cutting: a diagonal step needs both orthogonal neighbours free.
                if (dx != 0 && dy != 0 && (!grid.IsPassable(x + dx, y, loco) || !grid.IsPassable(x, y + dy, loco))) continue;
                var nIdx = ny * f._w + nx;
                var nd = d + cost * grid.Cost(nx, ny, loco);
                if (nd < f._dist[nIdx])
                {
                    f._dist[nIdx] = nd;
                    pq.Enqueue(nIdx, nd);
                }
            }
        }

        // Direction = toward the reachable neighbour with the lowest distance.
        for (var y = 0; y < f._h; y++)
            for (var x = 0; x < f._w; x++)
            {
                var idx = y * f._w + x;
                if (float.IsInfinity(f._dist[idx]) || (x == tx && y == ty)) continue;
                var best = f._dist[idx];
                var bestDir = Vec2.Zero;
                foreach (var (dx, dy, _) in Neighbours)
                {
                    var nx = x + dx;
                    var ny = y + dy;
                    if (!grid.InBounds(nx, ny)) continue;
                    if (dx != 0 && dy != 0 && (!grid.IsPassable(x + dx, y, loco) || !grid.IsPassable(x, y + dy, loco))) continue;
                    var nd = f._dist[ny * f._w + nx];
                    if (nd < best) { best = nd; bestDir = new Vec2(dx, dy); }
                }
                f._directions![idx] = bestDir.Normalized;
            }
        return f;
    }

    // A formation shares the topology and edge weights of a single immutable grid
    // version. Preserve the neighbour order for ties, even after the live grid changes.
    internal sealed class Graph
    {
        // Snapshots may outlive many construction edits. Five bytes per cell
        // keep even old fields inexpensive without duplicating edge records.
        internal readonly byte[] Mask;
        internal readonly float[] Cost;
        internal readonly int[] Offset;
        internal static readonly Vec2[] Heading =
            Neighbours.Select(n => new Vec2(n.dx, n.dy).Normalized).ToArray();
        internal readonly int Version;
        internal Graph(MapGrid grid, Locomotor loco)
        {
            Version = grid.Version;
            int cells = grid.Width * grid.Height;
            Mask = new byte[cells];
            Cost = new float[cells];
            Offset = Neighbours.Select(n => n.dy * grid.Width + n.dx).ToArray();
            for (int i = 0; i < cells; i++)
            {
                int x = i % grid.Width, y = i / grid.Width;
                if (!grid.IsPassable(x, y, loco)) continue;
                Cost[i] = grid.Cost(x, y, loco);
                for (int k = 0; k < Neighbours.Length; k++)
                {
                    var (dx, dy, _) = Neighbours[k];
                    int nx = x + dx, ny = y + dy;
                    if (!grid.IsPassable(nx, ny, loco)) continue;
                    if (dx != 0 && dy != 0 && (!grid.IsPassable(nx, y, loco) || !grid.IsPassable(x, ny, loco))) continue;
                    Mask[i] |= (byte)(1 << k);
                }
            }
        }
    }

    private Vec2 Direction(int cell)
    {
        if (_directions != null) return _directions[cell];
        var graph = _graph!;
        var best = _dist[cell];
        var direction = Vec2.Zero;
        for (uint mask = graph.Mask[cell]; mask != 0; mask &= mask - 1)
        {
            int i = System.Numerics.BitOperations.TrailingZeroCount(mask);
            float distance = _dist[cell + graph.Offset[i]];
            if (distance >= best) continue;
            best = distance;
            direction = Graph.Heading[i];
        }
        return direction;
    }

    private sealed class Frontier
    {
        internal readonly List<int>[] Buckets = new List<int>[9];
        internal int Pending = 1, Slot;
        internal Frontier(int start)
        {
            for (int i = 0; i < Buckets.Length; i++) Buckets[i] = new(64);
            Buckets[0].Add(start);
        }
    }
    private Frontier? _frontier;

    // Half-unit buckets schedule work only. Distances are never quantised.
    // Each step costs 0.8 to 2.5*sqrt(2), so all predecessors of a bucket have
    // settled before it starts and no live entry can be nine buckets ahead.
    internal static FlowField StartSearch(MapGrid grid, int x, int y, Locomotor loco, Graph graph)
    {
        var field = new FlowField(grid, x, y, loco, graph);
        Array.Fill(field._dist, float.PositiveInfinity);
        if (!grid.IsPassable(x, y, loco)) return field;
        int start = y * grid.Width + x;
        field._dist[start] = 0;
        field._frontier = new Frontier(start);
        return field;
    }

    // Advance only as far as the requested cell. Its direction can only depend
    // on cheaper neighbours, which are now final too. -1 requests the full array.
    private void Settle(int target)
    {
        if (_frontier is not { } queue) return;
        var graph = _graph!;
        var dist = _dist;
        if (target >= 0 && graph.Mask[target] == 0) return;
        var buckets = queue.Buckets;
        while (queue.Pending > 0)
        {
            if (target >= 0 && dist[target] * 2 < queue.Slot) return;
            int slot = queue.Slot++;
            var current = buckets[slot % buckets.Length];
            queue.Pending -= current.Count;
            foreach (int cell in current)
            {
                float d = dist[cell];
                if ((int)(d * 2) != slot) continue;
                for (uint mask = graph.Mask[cell]; mask != 0; mask &= mask - 1)
                {
                    int i = System.Numerics.BitOperations.TrailingZeroCount(mask);
                    int to = cell + graph.Offset[i];
                    float step = Neighbours[i].cost * graph.Cost[to];
                    float candidate = d + step;
                    ref float old = ref dist[to];
                    if (candidate >= old) continue;
                    int next = (int)(candidate * 2);
                    if (float.IsInfinity(old) || (int)(old * 2) != next)
                    {
                        buckets[next % buckets.Length].Add(to);
                        queue.Pending++;
                    }
                    old = candidate;
                }
            }
            current.Clear();
        }
        _frontier = null;
    }

    public bool Reachable(int x, int y)
    {
        if (!_grid.InBounds(x, y)) return false;
        int cell = y * _w + x;
        Settle(cell);
        return !float.IsInfinity(_dist[cell]);
    }

    /// <summary>Bilinear blend of the four surrounding cell directions, ignoring unreachable cells. Smooths out grid zig-zag.</summary>
    public Vec2 Sample(Vec2 p)
    {
        var fx = p.X - 0.5f;
        var fy = p.Y - 0.5f;
        var x0 = (int)MathF.Floor(fx);
        var y0 = (int)MathF.Floor(fy);
        var tx = fx - x0;
        var ty = fy - y0;
        var sum = Vec2.Zero;
        Accumulate(x0, y0, (1 - tx) * (1 - ty), ref sum);
        Accumulate(x0 + 1, y0, tx * (1 - ty), ref sum);
        Accumulate(x0, y0 + 1, (1 - tx) * ty, ref sum);
        Accumulate(x0 + 1, y0 + 1, tx * ty, ref sum);
        if (sum.LengthSq > 1e-6f) return sum.Normalized;
        var (cx, cy) = MapGrid.CellOf(p);
        return Reachable(cx, cy) ? Direction(cy * _w + cx) : Vec2.Zero;
    }

    private void Accumulate(int x, int y, float w, ref Vec2 sum)
    {
        if (w <= 0f || !Reachable(x, y)) return;
        sum += Direction(y * _w + x) * w;
    }
}

/// <summary>Keeps recently used flow fields; rebuilt when the grid changes.</summary>
public sealed class FlowFieldCache
{
    private readonly MapGrid _grid;
    private readonly int _capacity;
    private readonly Dictionary<(int, int, Locomotor), LinkedListNode<FlowField>> _map = new();
    private readonly LinkedList<FlowField> _lru = new();

    public int Builds { get; private set; }

    public FlowFieldCache(MapGrid grid, int capacity = 128)
    {
        _grid = grid;
        _capacity = capacity;
    }

    /// <summary>Searches are whole-map; this many cells' worth may be searched per tick before callers are asked to wait.</summary>
    public int CellBudgetPerTick { get; set; } = 60_000;
    private int _spent;

    // Workers only read the grid between combat and movement. The authoritative
    // loop still requests and commits fields in entity order, including LRU eviction.
    private readonly Dictionary<(int, int, Locomotor), FlowField> _prepared = new();
    private readonly Dictionary<(int, int, Locomotor), Vec2> _requests = new();
    public int BuildWorkers { get; set; } = Math.Min(Environment.ProcessorCount, 8);

    public void BeginTick()
    {
        _spent = 0;
        _prepared.Clear();
        _requests.Clear();
    }

    internal void Request(int x, int y, Locomotor loco, Vec2 origin)
    {
        if (_requests.Count >= 96) return;
        var key = (x, y, loco);
        if (!_map.TryGetValue(key, out var node) || node.Value.GridVersion != _grid.Version)
            _requests.TryAdd(key, origin);
    }

    private readonly Dictionary<Locomotor, FlowField.Graph> _graphs = new();

    private FlowField.Graph GraphFor(Locomotor loco)
    {
        if (!_graphs.TryGetValue(loco, out var graph) || graph.Version != _grid.Version)
            _graphs[loco] = graph = new FlowField.Graph(_grid, loco);
        return graph;
    }

    internal void Prepare()
    {
        if (_requests.Count < 8 || BuildWorkers < 2) return;
        var targets = _requests.Keys.ToArray();
        foreach (var (_, _, loco) in targets) GraphFor(loco);
        var result = new FlowField[targets.Length];
        Parallel.For(0, targets.Length, new ParallelOptions { MaxDegreeOfParallelism = BuildWorkers }, i =>
        {
            var (x, y, loco) = targets[i];
            result[i] = FlowField.StartSearch(_grid, x, y, loco, _graphs[loco]);
            result[i].Sample(_requests[targets[i]]);
        });
        for (int i = 0; i < targets.Length; i++) _prepared.Add(targets[i], result[i]);
    }

    /// <summary>The field if it is cached or there is budget left this tick; otherwise null, and the caller tries again next tick.</summary>
    public FlowField? TryGet(int tx, int ty, Locomotor loco)
    {
        if (_map.TryGetValue((tx, ty, loco), out var node) && node.Value.GridVersion == _grid.Version) return Get(tx, ty, loco);
        if (_spent > 0 && _spent + _grid.Width * _grid.Height > CellBudgetPerTick) return null;
        _spent += _grid.Width * _grid.Height;
        return Get(tx, ty, loco);
    }

    public FlowField Get(int tx, int ty, Locomotor loco)
    {
        var key = (tx, ty, loco);
        if (_map.TryGetValue(key, out var node))
        {
            if (node.Value.GridVersion == _grid.Version)
            {
                _lru.Remove(node);
                _lru.AddFirst(node);
                return node.Value;
            }
            _lru.Remove(node);
            _map.Remove(key);
        }
        // Small groups do not warrant parallel dispatch, but a burst of just
        // four whole-map searches can still miss a frame. Expand on demand.
        FlowField field;
        if (_prepared.Remove(key, out var ready) && ready.GridVersion == _grid.Version)
            field = ready;
        else if (BuildWorkers > 1 && _grid.Width * _grid.Height <= Movement.LargeMapCells)
            field = FlowField.StartSearch(_grid, tx, ty, loco, GraphFor(loco));
        else
            field = FlowField.Build(_grid, tx, ty, loco);
        Builds++;
        var n = _lru.AddFirst(field);
        _map[key] = n;
        if (_lru.Count > _capacity)
        {
            var last = _lru.Last!;
            _map.Remove((last.Value.TargetX, last.Value.TargetY, last.Value.Locomotor));
            _lru.RemoveLast();
        }
        return field;
    }
}
