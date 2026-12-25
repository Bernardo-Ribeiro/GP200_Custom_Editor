using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;

namespace Gp200.Replica;

internal static class ModalChrome
{
    internal static readonly Brush ShellBorder = B("#3b6db3");
    internal static readonly Brush HeaderBg = B("#272b33");
    internal static readonly Brush BodyBg = B("#1a1d22");
    internal static readonly Brush FooterBg = B("#22262e");
    internal static readonly Brush Blue = B("#3d8bfd");
    internal static readonly Brush TextMain = B("#e6ebf2");
    internal static readonly Brush TextLabel = B("#c8d0dc");
    internal static readonly Brush TextMuted = B("#8d96a5");
    internal static readonly Brush InputBg = B("#14181f");
    internal static readonly Brush InputBorder = B("#3a4252");
    internal static readonly Brush ButtonBg = B("#3a404d");

    internal static Brush B(string hex) => (Brush)new BrushConverter().ConvertFromString(hex)!;

    internal static UIElement Apply(Window window, string title, UIElement bodyContent, TextBlock status, UIElement? footerRight = null)
    {
        window.WindowStyle = WindowStyle.None;
        window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        window.ResizeMode = ResizeMode.NoResize;
        window.Background = BodyBg;
        window.Foreground = TextMain;
        WindowChrome.SetWindowChrome(window, new WindowChrome
        {
            CaptionHeight = 0,
            ResizeBorderThickness = new Thickness(0),
            GlassFrameThickness = new Thickness(0),
            CornerRadius = new CornerRadius(0)
        });

        var outer = new Border { BorderBrush = ShellBorder, BorderThickness = new Thickness(1.2), Background = BodyBg };
        var root = new DockPanel { LastChildFill = true };

        // Header (~48px)
        var header = new Border
        {
            Height = 48,
            Background = HeaderBg,
            BorderBrush = B("#16191e"),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(18, 0, 12, 0)
        };
        var hg = new Grid();
        hg.ColumnDefinitions.Add(new());
        hg.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        hg.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 15.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = TextMain,
            VerticalAlignment = VerticalAlignment.Center
        });
        var close = new Button
        {
            Content = "✕",
            Width = 28,
            Height = 28,
            Padding = new Thickness(0),
            Margin = new Thickness(0),
            Background = ButtonBg,
            Foreground = TextMain,
            FontSize = 11.5,
            Cursor = Cursors.Hand,
            ToolTip = UiText.L("Close", "Cerrar", "Fechar")
        };
        var ct = new ControlTemplate(typeof(Button));
        var cb = new FrameworkElementFactory(typeof(Border));
        cb.SetValue(Border.CornerRadiusProperty, new CornerRadius(14));
        cb.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
        var cp = new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        cb.AppendChild(cp);
        ct.VisualTree = cb;
        close.Template = ct;
        close.MouseEnter += (_, _) => close.Background = B("#c42b1c");
        close.MouseLeave += (_, _) => close.Background = ButtonBg;
        close.Click += (_, _) => window.Close();
        Grid.SetColumn(close, 1);
        hg.Children.Add(close);
        header.Child = hg;
        header.MouseLeftButtonDown += (_, e) => { if (e.ClickCount == 1) window.DragMove(); };
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);

        // Compact Footer bar
        var footer = new Border
        {
            MinHeight = 36,
            Background = FooterBg,
            BorderBrush = B("#2b303a"),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(16, 6, 14, 6)
        };
        var fg = new Grid();
        fg.ColumnDefinitions.Add(new());
        fg.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        status.FontSize = 11;
        status.Foreground = TextMuted;
        status.TextWrapping = TextWrapping.Wrap;
        status.VerticalAlignment = VerticalAlignment.Center;
        status.Margin = new Thickness(0);
        fg.Children.Add(status);
        if (footerRight != null)
        {
            Grid.SetColumn(footerRight, 1);
            fg.Children.Add(footerRight);
        }
        footer.Child = fg;
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);

        // Body
        var body = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = bodyContent
        };
        root.Children.Add(body);
        outer.Child = root;
        return outer;
    }

    internal static void MakePrimary(Button button)
    {
        button.Background = Blue;
        button.Foreground = Brushes.White;
        button.BorderBrush = B("#62a3ff");
        button.FontWeight = FontWeights.SemiBold;
    }
}
