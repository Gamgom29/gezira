namespace Gezira.Core;

public enum Direction { Up, Down, Left, Right }

/// <summary>The weeks of one month, Saturday first. Null pads days that belong to other months.</summary>
public static class MonthGrid
{
    public static List<string?[]> Weeks(DateTime date)
    {
        var first = new DateTime(date.Year, date.Month, 1);
        var cells = new List<string?>(Enumerable.Repeat<string?>(null, ((int)first.DayOfWeek + 1) % 7));
        cells.AddRange(Enumerable.Range(0, DateTime.DaysInMonth(date.Year, date.Month)).Select(i => DayKey.Of(first.AddDays(i))));
        while (cells.Count % 7 != 0) cells.Add(null);
        return cells.Chunk(7).ToList();
    }
}

public enum Mark { X, O }

public sealed class TicTacToe
{
    private static readonly int[][] Lines = [[0, 1, 2], [3, 4, 5], [6, 7, 8], [0, 3, 6], [1, 4, 7], [2, 5, 8], [0, 4, 8], [2, 4, 6]];
    private readonly Mark?[] cells = new Mark?[9];

    public IReadOnlyList<Mark?> Cells => cells;
    public int[]? WinningLine => Lines.FirstOrDefault(l => cells[l[0]] is not null && cells[l[0]] == cells[l[1]] && cells[l[1]] == cells[l[2]]);
    public Mark? Winner => WinningLine is { } l ? cells[l[0]] : null;
    public List<int> Free => Enumerable.Range(0, 9).Where(i => cells[i] is null).ToList();
    public bool IsOver => Winner is not null || Free.Count == 0;

    public TicTacToe Copy() { var c = new TicTacToe(); cells.CopyTo(c.cells, 0); return c; }

    public bool Play(int i, Mark m)
    {
        if (IsOver || i is < 0 or > 8 || cells[i] is not null) return false;
        cells[i] = m;
        return true;
    }

    /// <summary>Perfect play: `m` never loses from an even position.</summary>
    public int? BestMove(Mark m) => IsOver ? null : Free.MaxBy(i => Score(i, m));

    private int Score(int i, Mark m)
    {
        cells[i] = m;
        try
        {
            var free = Free;
            if (Winner == m) return free.Count + 1;
            return free.Count == 0 ? 0 : -free.Max(f => Score(f, m == Mark.X ? Mark.O : Mark.X));
        }
        finally { cells[i] = null; }
    }
}

public sealed class Game2048
{
    private int[] cells;
    /// <summary>Row by row, 0 for empty.</summary>
    public IReadOnlyList<int> Cells => cells;
    public int Score { get; private set; }

    public Game2048(int[] cells) => this.cells = cells;
    public Game2048() { cells = new int[16]; AddTile(); AddTile(); }

    internal static (int[] Line, int Gained) Slide(int[] line)
    {
        var o = new List<int>();
        int gained = 0;
        var canMerge = false;
        foreach (var v in line.Where(v => v != 0))
        {
            if (canMerge && o[^1] == v) { o[^1] = v * 2; gained += v * 2; canMerge = false; }
            else { o.Add(v); canMerge = true; }
        }
        while (o.Count < line.Length) o.Add(0);
        return ([.. o], gained);
    }

    private static int Index(Direction d, int n, int i) => d switch
    {
        Direction.Left => n * 4 + i, Direction.Right => n * 4 + 3 - i, Direction.Up => i * 4 + n, _ => (3 - i) * 4 + n,
    };

    private (int[] Cells, int Gained) Moved(Direction d)
    {
        var next = (int[])cells.Clone();
        var gained = 0;
        for (var n = 0; n < 4; n++)
        {
            var r = Slide([.. Enumerable.Range(0, 4).Select(i => cells[Index(d, n, i)])]);
            for (var i = 0; i < 4; i++) next[Index(d, n, i)] = r.Line[i];
            gained += r.Gained;
        }
        return (next, gained);
    }

    public bool Move(Direction d)
    {
        var next = Moved(d);
        if (next.Cells.SequenceEqual(cells)) return false;
        cells = next.Cells;
        Score += next.Gained;
        AddTile();
        return true;
    }

    public bool IsOver => Enum.GetValues<Direction>().All(d => Moved(d).Cells.SequenceEqual(cells));

    private void AddTile()
    {
        var free = Enumerable.Range(0, 16).Where(i => cells[i] == 0).ToArray();
        if (free.Length > 0) cells[free[Random.Shared.Next(free.Length)]] = Random.Shared.Next(10) == 0 ? 4 : 2;
    }
}

public sealed class Snake
{
    public readonly record struct Point(int X, int Y);
    public int Width { get; }
    public int Height { get; }
    private readonly List<Point> body;
    /// <summary>Head first.</summary>
    public IReadOnlyList<Point> Body => body;
    public Point Food { get; internal set; }
    public bool IsOver { get; private set; }
    private Direction heading = Direction.Right;
    private readonly Queue<Direction> turns = new();
    public int Score => body.Count - 3;

    public Snake(int width, int height)
    {
        Width = width; Height = height;
        body = [.. Enumerable.Range(0, 3).Select(i => new Point(width / 3 - i, height / 2))];
        Food = new(width * 2 / 3, height / 2);
    }

    /// <summary>Remembers two quick turns, so a fast U-turn works and never bites the neck.</summary>
    public void Turn(Direction d)
    {
        var last = turns.Count > 0 ? turns.Last() : heading;
        // Opposites share an axis: up and down, left and right.
        if (turns.Count < 2 && (int)d / 2 != (int)last / 2) turns.Enqueue(d);
    }

    /// <summary>Edges wrap around; only the snake itself ends the game.</summary>
    public void Step()
    {
        if (IsOver) return;
        if (turns.Count > 0) heading = turns.Dequeue();
        var (dx, dy) = heading switch { Direction.Up => (0, -1), Direction.Down => (0, 1), Direction.Left => (-1, 0), _ => (1, 0) };
        var h = new Point((body[0].X + dx + Width) % Width, (body[0].Y + dy + Height) % Height);
        var eats = h == Food;
        if (!eats) body.RemoveAt(body.Count - 1);
        if (body.Contains(h)) { IsOver = true; return; }
        body.Insert(0, h);
        if (!eats) return;
        var taken = body.ToHashSet();
        var free = Enumerable.Range(0, Width * Height).Select(i => new Point(i % Width, i / Width)).Where(p => !taken.Contains(p)).ToArray();
        if (free.Length > 0) Food = free[Random.Shared.Next(free.Length)]; else IsOver = true;
    }
}

public sealed class MemoryGame
{
    private readonly int[] faces;
    private readonly bool[] matched;
    private readonly List<int> open = [];
    /// <summary>Indices face up and not matched yet.</summary>
    public IReadOnlyList<int> Open => open;
    public int Tries { get; private set; }
    public int Count => faces.Length;

    public MemoryGame(int pairs) : this(Shuffled(pairs)) { }
    internal MemoryGame(int[] faces) { this.faces = faces; matched = new bool[faces.Length]; }
    private static int[] Shuffled(int pairs) { int[] f = [.. Enumerable.Range(0, pairs), .. Enumerable.Range(0, pairs)]; Random.Shared.Shuffle(f); return f; }

    public int Face(int i) => faces[i];
    public bool IsMatched(int i) => matched[i];
    public bool IsOver => matched.All(m => m);
    public bool IsUp(int i) => matched[i] || open.Contains(i);

    /// <summary>Turning a third card first turns the wrong pair back down.</summary>
    public void Flip(int i)
    {
        if (matched[i]) return;
        HideWrongPair();
        if (open.Contains(i)) return;
        open.Add(i);
        if (open.Count < 2) return;
        Tries++;
        if (faces[open[0]] != faces[open[1]]) return;
        matched[open[0]] = matched[open[1]] = true;
        open.Clear();
    }
    public void HideWrongPair() { if (open.Count == 2) open.Clear(); }
}
