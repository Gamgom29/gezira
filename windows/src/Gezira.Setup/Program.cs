using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Gezira.Setup;

public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        var quiet = args.Contains("/quiet");
        if (!Installation.HasPayload && !args.Contains("/copied"))
        {
            // It cannot delete the folder it runs from.
            var self = Assembly.GetExecutingAssembly().Location;
            var copy = Path.Combine(Path.GetTempPath(), "Gezira-Uninstall-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".exe");
            File.Copy(self, copy);
            // Nor may it wait for the copy, because it would hold its own file.
            Process.Start(new ProcessStartInfo(copy, string.Join(" ", args.Append("/copied"))) { UseShellExecute = false, WorkingDirectory = Path.GetTempPath() })?.Dispose();
            return 0;
        }
        if (quiet)
            try { if (Installation.HasPayload) { Installation.Install(_ => { }); if (!args.Contains("/noopen")) Installation.Open(); } else Installation.Remove(args.Contains("/data")); return 0; }
            catch (SetupFailure e) { Console.Error.WriteLine(e.Message); return 1; }
        return new Application().Run(new SetupWindow());
    }
}

public sealed class SetupWindow : Window
{
    private readonly TextBlock title = Words(22, FontWeights.Bold), note = Words(13.5, FontWeights.Normal);
    private readonly Border bar = new() { Height = 6, CornerRadius = new(3), Background = Color(0xFFD466), HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
    private readonly Border track;
    private readonly StackPanel buttons = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new(0, 18, 0, 0) };
    private readonly CheckBox data = new() { Content = "امسح تاسكاتي وإعداداتي كمان", Foreground = Brushes.White, FontSize = 13, HorizontalAlignment = HorizontalAlignment.Center, Margin = new(0, 14, 0, 0), Visibility = Visibility.Collapsed };
    private bool isBusy;

    private static SolidColorBrush Color(uint c, double a = 1) => new(System.Windows.Media.Color.FromArgb((byte)(a * 255), (byte)(c >> 16), (byte)(c >> 8), (byte)c));
    private static TextBlock Words(double size, FontWeight weight) => new() { FontSize = size, FontWeight = weight, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center };

    public SetupWindow()
    {
        Title = Installation.HasPayload ? "تسطيب جزيرة" : "إزالة جزيرة";
        (Width, Height) = (460, 340);
        ResizeMode = ResizeMode.CanMinimize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FlowDirection = FlowDirection.RightToLeft;
        FontFamily = new("Segoe UI");
        UseLayoutRounding = true;
        // The sky the island shows after sunset.
        Background = new LinearGradientBrush(new GradientStopCollection([new(Color(0x0B1030).Color, 0), new(Color(0x3B2A66).Color, 0.6), new(Color(0x9A4A5E).Color, 1)]), 90);
        var icon = BitmapDecoder.Create(Assembly.GetExecutingAssembly().GetManifestResourceStream("icon"), BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames.OrderBy(f => f.PixelWidth).Last();
        Icon = icon;
        track = new() { Height = 6, Width = 300, CornerRadius = new(3), Background = Color(0xFFFFFF, 0.18), Child = bar, Margin = new(0, 20, 0, 0) };
        note.Margin = new(0, 6, 0, 0);
        note.Opacity = 0.85;
        var picture = new Image { Source = icon, Width = 76, Height = 76, Margin = new(0, 0, 0, 12), FlowDirection = FlowDirection.LeftToRight };
        RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.HighQuality);
        Content = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new(34, 10, 34, 14), Children = { picture, title, note, track, data, buttons } };
        Closing += (_, e) => e.Cancel = isBusy;
        if (Installation.HasPayload) Loaded += (_, _) => Install(); else AskToRemove();
    }

    private static readonly ControlTemplate Capsule = (ControlTemplate)System.Windows.Markup.XamlReader.Parse("""
        <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="Button">
          <Border x:Name="b" Background="{TemplateBinding Background}" CornerRadius="17" Padding="{TemplateBinding Padding}"><ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center"/></Border>
          <ControlTemplate.Triggers><Trigger Property="IsMouseOver" Value="True"><Setter TargetName="b" Property="Opacity" Value="0.85"/></Trigger></ControlTemplate.Triggers>
        </ControlTemplate>
        """);

    private void Say(string head, string text, bool works, params (string, Action)[] choices)
    {
        (title.Text, note.Text) = (head, text);
        track.Visibility = works ? Visibility.Visible : Visibility.Collapsed;
        data.Visibility = Visibility.Collapsed;
        buttons.Children.Clear();
        foreach (var (name, act) in choices)
        {
            var first = buttons.Children.Count == 0;
            var b = new Button { Content = name, Template = Capsule, Background = first ? Color(0xFFD466) : Color(0xFFFFFF, 0.16), Foreground = first ? Brushes.Black : Brushes.White, Cursor = System.Windows.Input.Cursors.Hand, MinWidth = 110, Padding = new(16, 7, 16, 8), Margin = new(5, 0, 5, 0), FontSize = 13.5, FontWeight = FontWeights.SemiBold, IsDefault = buttons.Children.Count == 0, IsCancel = buttons.Children.Count == 1 };
            b.Click += (_, _) => act();
            buttons.Children.Add(b);
        }
    }

    private async Task<bool> Work(Action act, Action again)
    {
        isBusy = true;
        try { await Task.Run(act); return true; }
        catch (SetupFailure e) { Say("ما كملتش", e.Message, false, ("جرّب تاني", again), ("اقفل", () => { isBusy = false; Close(); })); return false; }
        catch (Exception e) { Say("حصلت مشكلة", e.Message, false, ("جرّب تاني", again), ("اقفل", () => { isBusy = false; Close(); })); return false; }
        finally { isBusy = false; }
    }

    private async void Install()
    {
        bar.Width = 0;
        Say("بسطّب جزيرة…", "ثواني وتبقى فوق في نص الشاشة.", true);
        if (!await Work(() => { Installation.Install(p => Dispatcher.BeginInvoke(new Action(() => bar.Width = 300 * p))); Installation.Open(); }, Install)) return;
        Say("جزيرة اتسطبت", "بصّ فوق في نص الشاشة، واقف عليها بالماوس.\nهتلاقيها كمان في قايمة ابدأ باسم «جزيرة».", false, ("تمام", Close));
    }

    private void AskToRemove()
    {
        Say("تشيل جزيرة؟", "هتتشال من الجهاز. تاسكاتك وإعداداتك هتفضل محفوظة لو سطّبتها تاني.", false, ("شيلها", Remove), ("سيبها", Close));
        data.Visibility = Visibility.Visible;
    }

    private async void Remove()
    {
        var all = data.IsChecked == true;
        Say("بشيل جزيرة…", "", false);
        if (await Work(() => Installation.Remove(all), Remove)) Say("جزيرة اتشالت", all ? "ومعاها تاسكاتك وإعداداتك." : "تاسكاتك وإعداداتك لسه محفوظة.", false, ("تمام", Close));
    }
}
