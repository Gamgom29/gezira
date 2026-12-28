using System.Windows.Threading;

namespace Gezira;

public enum GameKind { Snake, Tiles, Memory, Xo }

public sealed class GameCenter
{
    public const int MemoryPairs = 9;
    private GameKind kind;
    public GameKind Kind { get => kind; set { Pause(); kind = value; } }
    public Snake Snake { get; private set; } = NewSnake();
    public bool IsPlaying { get; private set; }
    public Game2048 Tiles { get; private set; } = new();
    public MemoryGame Memory { get; private set; } = new(MemoryPairs);
    public TicTacToe Xo { get; private set; } = new();
    public int XoWins { get; private set; }
    public int XoLosses { get; private set; }
    private bool isHard;
    public bool IsHard { get => isHard; set { isHard = value; reply.Stop(); Xo = new(); } }
    /// <summary>Goes up with every move, so that the board is drawn again.</summary>
    public int Turn { get; private set; }

    /// <summary>Reports a finished or improved score.</summary>
    public Action<GameKind, int> OnScore = (_, _) => { };
    public Action Changed = () => { };
    private readonly DispatcherTimer steps = new(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(110) }, hide = new() { Interval = TimeSpan.FromMilliseconds(900) }, reply = new() { Interval = TimeSpan.FromMilliseconds(350) };

    private static Snake NewSnake() => new(32, 14);

    public GameCenter()
    {
        steps.Tick += (_, _) => { Snake.Step(); if (Snake.IsOver) { Pause(); OnScore(GameKind.Snake, Snake.Score); } Moved(); };
        hide.Tick += (_, _) => { hide.Stop(); Memory.HideWrongPair(); Moved(); };
        reply.Tick += (_, _) => Reply();
    }

    private void Moved() { Turn++; Changed(); }

    public void Restart()
    {
        switch (kind)
        {
            case GameKind.Snake: Snake = NewSnake(); Play(); break;
            case GameKind.Tiles: Tiles = new(); break;
            case GameKind.Memory: hide.Stop(); Memory = new(MemoryPairs); break;
            default: reply.Stop(); Xo = new(); break;
        }
        Moved();
    }

    public void Play()
    {
        if (kind != GameKind.Snake) return;
        if (Snake.IsOver) Snake = NewSnake();
        IsPlaying = true;
        steps.Start();
        Moved();
    }
    public void Pause() { steps.Stop(); if (IsPlaying) { IsPlaying = false; Moved(); } }

    /// <summary>True when the key belongs to the game.</summary>
    public bool Press(Direction d)
    {
        if (kind == GameKind.Snake) { if (!IsPlaying) Play(); Snake.Turn(d); return true; }
        if (kind != GameKind.Tiles) return false;
        if (Tiles.Move(d)) { OnScore(GameKind.Tiles, Tiles.Score); Moved(); }
        return true;
    }
    public void Space() { if (kind == GameKind.Snake) { if (IsPlaying) Pause(); else Play(); } }

    public void Flip(int i)
    {
        hide.Stop();
        Memory.Flip(i);
        if (Memory.IsOver) OnScore(GameKind.Memory, Memory.Tries);
        if (Memory.Open.Count == 2) hide.Start();
        Moved();
    }

    public void PlayXo(int i)
    {
        if (reply.IsEnabled || !Xo.Play(i, Mark.X)) return;
        if (Xo.IsOver) FinishXo(); else reply.Start();
        Moved();
    }

    private void Reply()
    {
        reply.Stop();
        // The easy level plays at random half of the time.
        var free = Xo.Free;
        var m = !isHard && Random.Shared.Next(2) == 0 && free.Count > 0 ? free[Random.Shared.Next(free.Count)] : Xo.BestMove(Mark.O);
        if (m is { } move) Xo.Play(move, Mark.O);
        if (Xo.IsOver) FinishXo();
        Moved();
    }
    private void FinishXo() { if (Xo.Winner == Mark.X) XoWins++; else if (Xo.Winner == Mark.O) XoLosses++; }

    public void SetPreview(int steps, Game2048 tiles) { for (var i = 0; i < steps; i++) Snake.Step(); Tiles = tiles; }
}
