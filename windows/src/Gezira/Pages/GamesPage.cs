using System.Numerics;
using System.Windows.Automation;
using System.Windows.Input;

namespace Gezira;

/// <summary>Takes the arrow keys while a game is on screen and the user has clicked it.</summary>
public sealed class Board : Grid, IKeyBoard
{
    private readonly GameCenter game;
    private Point? from;
    public Board(GameCenter g)
    {
        game = g;
        Focusable = true;
        FocusVisualStyle = null;
        Background = Palette.Clear;
        FlowDirection = FlowDirection.LeftToRight;
    }
    protected override void OnPreviewMouseDown(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseDown(e);
        // Once the window is active.
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, () => Keyboard.Focus(this));
        from = e.GetPosition(this);
    }
    protected override void OnPreviewMouseUp(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseUp(e);
        if (from is not { } a || game.Kind != GameKind.Tiles) return;
        from = null;
        var d = e.GetPosition(this) - a;
        if (d.Length < 18) return;
        game.Press(Math.Abs(d.X) > Math.Abs(d.Y) ? d.X > 0 ? Direction.Right : Direction.Left : d.Y > 0 ? Direction.Down : Direction.Up);
    }
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        Direction? d = e.Key switch { Key.Up or Key.W => Direction.Up, Key.Down or Key.S => Direction.Down, Key.Left or Key.A => Direction.Left, Key.Right or Key.D => Direction.Right, _ => null };
        if (d is { } x) e.Handled = game.Press(x);
        else if (e.Key == Key.Space) { game.Space(); e.Handled = true; }
        base.OnPreviewKeyDown(e);
    }
}

public sealed class SnakeBoard : FrameworkElement
{
    private readonly GameCenter game;
    private readonly Palette c;
    public Brush Color = Brushes.White;
    public SnakeBoard(GameCenter g, Palette p) { game = g; c = p; }
    protected override void OnRender(DrawingContext d)
    {
        var s = game.Snake;
        double w = ActualWidth / s.Width, h = ActualHeight / s.Height;
        d.DrawRoundedRectangle(c.Card, null, new(0, 0, ActualWidth, ActualHeight), 14, 14);
        for (var i = s.Body.Count - 1; i >= 0; i--)
        {
            var p = s.Body[i];
            var r = i == 0 ? 6 : 4;
            d.DrawRoundedRectangle(i == 0 ? c.Ink : Palette.Fade(Color, Math.Round(1 - 0.5 * i / s.Body.Count, 2)), null, new(p.X * w + 0.7, p.Y * h + 0.7, w - 1.4, h - 1.4), r, r);
        }
        d.DrawEllipse(c.Bad, null, new((s.Food.X + 0.5) * w, (s.Food.Y + 0.5) * h), w / 2 - 2.5, h / 2 - 2.5);
    }
}

public static partial class Pages
{
    private static string Title(this GameKind k) => k switch { GameKind.Snake => "الثعبان", GameKind.Tiles => "2048", GameKind.Memory => "الذاكرة", _ => "إكس أو" };
    private static string Symbol(this GameKind k) => k switch { GameKind.Snake => "snake", GameKind.Tiles => "square.grid.3x3.fill", GameKind.Memory => "rectangle.on.rectangle.angled", _ => "xo" };

    public static UIElement Games(Ui u)
    {
        var m = u.M;
        var g = m.Games;
        UIElement Kind(GameKind k) => u.Slot(() => (g.Kind == k, u.Sky), v =>
        {
            var on = g.Kind == k;
            var b = v.Tap(Ui.H(8, v.Icon(k.Symbol(), 14, on ? v.Sky : v.C.Ink), v.Text(k.Title(), 13, 600, on ? v.Sky : v.C.Ink)), () => g.Kind = k).Size(136, 48);
            b.HorizontalContentAlignment = HorizontalAlignment.Left;
            b.Padding = new(12, 0, 12, 0); b.Radius = new(14);
            b.SetFill(on ? v.C.Raised : Palette.Clear);
            if (!on) b.HoverFill = v.C.Card;
            AutomationProperties.SetItemStatus(b, on ? "متحدد" : "");
            return b;
        });
        var board = new Board(g);
        board.Children.Add(u.Slot(() => g.Kind, v => g.Kind switch { GameKind.Snake => SnakeView(v), GameKind.Tiles => TilesView(v), GameKind.Memory => MemoryView(v), _ => XoView(v) }));
        AutomationProperties.SetName(board, "لوحة اللعب");
        return Ui.H(12, Ui.V(6, [.. Enum.GetValues<GameKind>().Select(Kind)]).Top(), board.Tall().Grow(), u.Slot(() => g.Kind, Score).Size(136).Tall());
    }

    private static UIElement Score(Ui u)
    {
        var m = u.M;
        var g = m.Games;
        string Best() => m.Records.GameBest.TryGetValue(g.Kind.ToString().ToLowerInvariant(), out var b) ? b.ToString() : "–";
        UIElement Stat(string name, Func<string> v) => Ui.V(-3, u.Text(name, 11, 400, u.C.Ink2).Start(), u.Text(v, 21, 700).Start());
        UIElement[] stats = g.Kind switch
        {
            GameKind.Snake => [Stat("النقط", () => g.Snake.Score.ToString()), Stat("أحسن نتيجة", Best)], GameKind.Tiles => [Stat("النقط", () => g.Tiles.Score.ToString()), Stat("أحسن نتيجة", Best)],
            GameKind.Memory => [Stat("المحاولات", () => g.Memory.Tries.ToString()), Stat("أقل محاولات", Best)], _ => [Stat("كسبت", () => g.XoWins.ToString()), Stat("خسرت", () => g.XoLosses.ToString())],
        };
        return Ui.V(8, [.. stats, new Border().Grow(),
            u.Text(() => g.Kind switch
            {
                GameKind.Snake => "اتحرك بالأسهم، والمسافة للإيقاف.",
                GameKind.Tiles => g.Tiles.IsOver ? "مفيش حركات تانية. ابدأ من الأول." : "حرّك بالأسهم أو اسحب بالماوس.",
                GameKind.Memory => g.Memory.IsOver ? "برافو، خلصتها!" : "اقلب كارتين زي بعض.",
                _ => g.Xo.Winner == Mark.X ? "كسبت!" : g.Xo.Winner == Mark.O ? "الجهاز كسب. جرّب تاني." : g.Xo.IsOver ? "تعادل." : "انت X، ابدأ من أي خانة.",
            }, 11.5, 400, () => u.C.Ink2).Wrap(),
            g.Kind == GameKind.Xo ? u.Segments([false, true], () => g.IsHard, h => g.IsHard = h, h => h ? "صعب" : "سهل") : null,
            u.Slot(() => u.Sky, v => v.Pill("من الأول", g.Restart, null, v.Sky, v.C.OnAccent, 12.5, 700))]);
    }

    private static UIElement SnakeView(Ui u)
    {
        var g = u.M.Games;
        var b = new SnakeBoard(g, u.C) { Width = 480, Height = 210 };
        u.Live(() => (g.Turn, u.Sky), v => { b.Color = v.Sky; b.InvalidateVisual(); });
        return Ui.Z(b, u.Slot(() => (g.IsPlaying, g.Snake.IsOver, u.Sky), v => g.IsPlaying ? null : Ui.V(8, g.Snake.IsOver ? v.Text("خبطت في نفسك", 14, 600).CenterX() : null,
            v.Pill(g.Snake.IsOver ? "العب تاني" : g.Snake.Score > 0 || g.Snake.Body[0].X != g.Snake.Width / 3 ? "كمّل" : "ابدأ", g.Play, null, v.Sky, v.C.OnAccent, 14, 700, 34, 22).CenterX()).Center())).Center();
    }

    /// <summary>From sand through orange to violet as tiles double.</summary>
    private static readonly uint[] TileColors = [0xE9DFC9, 0xF3D9A0, 0xF7BE6B, 0xF79B57, 0xF47A5A, 0xE85A6E, 0xD250A0, 0xA85AE0, 0x7B6CFF, 0x4F8DFF, 0x33C2B0];

    private static UIElement TilesView(Ui u)
    {
        var g = u.M.Games;
        var all = Ui.Cells(4, Enumerable.Range(0, 16).Select(i =>
        {
            var t = u.Text("", 21, 700, Brushes.Black).Center();
            var b = new Border { CornerRadius = new(9), Margin = new(3), Child = t };
            u.Live(() => g.Tiles.Cells[i], v =>
            {
                b.Background = v == 0 ? u.C.Card : Palette.Hex(TileColors[Math.Min(TileColors.Length - 1, BitOperations.TrailingZeroCount(v) - 1)]);
                t.Text = v == 0 ? "" : v.ToString();
                t.FontSize = v > 999 ? 15 : 20;
            });
            return (UIElement)b;
        })).Size(214, 214).Center();
        u.Live(() => g.Tiles.IsOver, over => all.Opacity = over ? 0.45 : 1);
        return all;
    }

    private static readonly string[] Faces = ["moon.stars.fill", "heart.fill", "leaf.fill", "bolt.fill", "fish.fill", "car.fill", "crown.fill", "football.fill", "umbrella.fill"];
    private static readonly uint[] Tints = [0x7B6CFF, 0xFF5C7A, 0x5FD08A, 0xFFD466, 0x3E8BFF, 0xFF6B4A, 0xF2A33A, 0x4FC3D9, 0xB56CFF];

    private static UIElement MemoryView(Ui u)
    {
        var g = u.M.Games;
        return Ui.Cells(6, Enumerable.Range(0, GameCenter.MemoryPairs * 2).Select(i => (UIElement)u.Slot(() => (g.Memory, g.Memory.IsUp(i), g.Memory.IsMatched(i)), v =>
        {
            var (face, up, done) = (g.Memory.Face(i), g.Memory.IsUp(i), g.Memory.IsMatched(i));
            var tint = Palette.Hex(Tints[face]);
            var b = v.Tap(up ? v.Icon(Faces[face], 24, done ? tint : Brushes.Black) : new System.Windows.Shapes.Ellipse { Width = 9, Height = 9, Fill = Palette.Fade(v.Sky, 0.5) }, () => g.Flip(i), up ? $"مكشوف، شكل {face + 1}" : $"كارت {i + 1}").Margin(3, 3, 3, 3);
            b.ToolTip = null;
            b.Radius = new(13);
            b.SetFill(up ? Palette.Fade(tint, done ? 0.25 : 0.9) : v.C.Raised);
            return b.Tall().Wide();
        }))).Size(480, 212).Center();
    }

    private static UIElement XoView(Ui u)
    {
        var g = u.M.Games;
        return Ui.Cells(3, Enumerable.Range(0, 9).Select(i => (UIElement)u.Slot(() => (g.Xo, g.Xo.Cells[i], g.Xo.WinningLine?.Contains(i) == true, u.Sky), v =>
        {
            var k = g.Xo.Cells[i];
            var b = v.Tap(k is null ? new Border() : v.Icon(k == Mark.X ? "xmark" : "circle", 28, k == Mark.X ? v.Sky : v.C.Task), () => g.PlayXo(i)).Margin(3, 3, 3, 3);
            AutomationProperties.SetName(b, $"خانة {i + 1}");
            AutomationProperties.SetItemStatus(b, k?.ToString() ?? "فاضية");
            b.Radius = new(13);
            b.SetFill(g.Xo.WinningLine?.Contains(i) == true ? Palette.Fade(v.C.Good, 0.35) : v.C.Card);
            return b.Tall().Wide();
        }))).Size(214, 214).Center();
    }
}
