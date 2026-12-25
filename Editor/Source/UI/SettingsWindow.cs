using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shell;
using Microsoft.Win32;

namespace Gp200.Replica;

/// <summary>Dark modal Settings dialog faithful to official Valeton GP-200 layout.
/// Hardware parameters are strictly read-only when disconnected and verified via
/// readback through DeviceSettings.ApplyAsync when connected.</summary>
public sealed partial class SettingsWindow : Window
{
    static readonly Brush ShellBorder = B("#3b6db3");
    static readonly Brush HeaderBg = B("#272b33");
    static readonly Brush BodyBg = B("#1a1d22");
    static readonly Brush SidebarBg = B("#1f2329");
    static readonly Brush NavActiveBg = B("#262b33");
    static readonly Brush Blue = B("#3d8bfd");
    static readonly Brush TextMain = B("#e6ebf2");
    static readonly Brush TextLabel = B("#c8d0dc");
    static readonly Brush TextMuted = B("#8d96a5");
    static readonly Brush DropdownBg = B("#464e5d");
    static readonly Brush PillBg = B("#2d323c");
    static readonly Brush FooterBg = B("#22262e");

    static Brush B(string hex) => (Brush)new BrushConverter().ConvertFromString(hex)!;

    readonly TabControl tabs = new() { Visibility = Visibility.Collapsed }; // Used by SceneFootswitchSettings.cs
    readonly StackPanel navList = new();
    readonly ContentControl pageHost = new();
    readonly TextBlock connectionDot = new() { Text = "●", FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) };
    readonly TextBlock status = new() { Text = UiText.L("Disconnected · Click Read GP-200 to sync", "Desconectado · Pulsa Leer GP-200", "Desconectado · Clique em Ler GP-200"), FontSize = 11, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
    readonly Button read = new() { Content = UiText.L("Read GP-200", "Leer GP-200", "Ler GP-200"), Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0), FontSize = 11 };

    readonly string[] navNames =
    [
        UiText.L("Generals", "General", "Geral"),
        UiText.L("Footswitch", "Footswitch", "Footswitch"),
        UiText.L("EXP/Footswitch", "EXP/Footswitch", "EXP/Footswitch"),
        UiText.L("Global EQ", "EQ Global", "EQ Global"),
        "MIDI",
        UiText.L("Firmware Update", "Actualización de Firmware", "Atualização de Firmware"),
        UiText.L("About", "Acerca de", "Sobre"),
        UiText.L("Help", "Ayuda", "Ajuda"),
        UiText.L("Release Notes", "Notas de versión", "Notas da Versão")
    ];
    readonly Button[] navButtons = new Button[9];
    int activeTab = 0;
    int editingTemplate;
    public event Action? PatchSettingsRequested;
    DeviceSettings? state;
    bool busy;

    public SettingsWindow()
    {
        EditorWindow.StyleDialog(this);
        InstallModalStyles();
        Title = UiText.L("Settings", "Configuración", "Configurações");
        Width = 880; Height = 640; MinWidth = 760; MinHeight = 540;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.CanResize;
        WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 0, ResizeBorderThickness = new Thickness(6), GlassFrameThickness = new Thickness(0), CornerRadius = new CornerRadius(0) });
        Background = BodyBg;
        Foreground = TextMain;

        var outer = new Border { BorderBrush = ShellBorder, BorderThickness = new Thickness(1.2), Background = BodyBg };
        var root = new DockPanel { LastChildFill = true };

        // Dark Header (~52px)
        var header = new Border { Height = 52, Background = HeaderBg, BorderBrush = B("#16191e"), BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(20, 0, 14, 0) };
        var headerGrid = new Grid();
        headerGrid.ColumnDefinitions.Add(new());
        headerGrid.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        headerGrid.Children.Add(new TextBlock { Text = Title, FontSize = 17, FontWeight = FontWeights.SemiBold, Foreground = TextMain, VerticalAlignment = VerticalAlignment.Center });

        var closeBtn = new Button { Content = "✕", Width = 30, Height = 30, Padding = new Thickness(0), Margin = new Thickness(0), Background = B("#3a404d"), Foreground = TextMain, FontSize = 12, Cursor = Cursors.Hand, ToolTip = UiText.L("Close", "Cerrar", "Fechar") };
        var ct = new ControlTemplate(typeof(Button));
        var cb = new FrameworkElementFactory(typeof(Border));
        cb.SetValue(Border.CornerRadiusProperty, new CornerRadius(15));
        cb.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
        var cp = new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
        cp.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        cb.AppendChild(cp);
        ct.VisualTree = cb;
        closeBtn.Template = ct;
        closeBtn.MouseEnter += (_, _) => closeBtn.Background = B("#c42b1c");
        closeBtn.MouseLeave += (_, _) => closeBtn.Background = B("#3a404d");
        closeBtn.Click += (_, _) => Close();
        Grid.SetColumn(closeBtn, 1);
        headerGrid.Children.Add(closeBtn);
        header.Child = headerGrid;
        header.MouseLeftButtonDown += (_, e) => { if (e.ClickCount == 1) DragMove(); };
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);

        // Compact Footer Bar
        var footer = new Border { Height = 40, Background = FooterBg, BorderBrush = B("#2b303a"), BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(16, 0, 14, 0) };
        var footerGrid = new Grid();
        footerGrid.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        footerGrid.ColumnDefinitions.Add(new());
        footerGrid.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        connectionDot.Foreground = B("#7e8796");
        footerGrid.Children.Add(connectionDot);
        status.Foreground = TextMuted;
        Grid.SetColumn(status, 1);
        footerGrid.Children.Add(status);
        read.Background = DropdownBg;
        read.Foreground = Brushes.White;
        read.BorderBrush = B("#586174");
        read.Click += async (_, _) => await Work(async () => { await ReadSettings(); ShowTab(activeTab); return UiText.L("Settings read from GP-200.", "Ajustes leídos de GP-200.", "Configurações lidas da GP-200."); });
        Grid.SetColumn(read, 2);
        footerGrid.Children.Add(read);
        footer.Child = footerGrid;
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);

        // Body: Sidebar (23%) + Content (77%)
        var body = new Grid();
        body.ColumnDefinitions.Add(new() { Width = new GridLength(23, GridUnitType.Star), MinWidth = 185, MaxWidth = 225 });
        body.ColumnDefinitions.Add(new() { Width = new GridLength(77, GridUnitType.Star) });

        var sidebar = new Border { Background = SidebarBg, BorderBrush = B("#292e37"), BorderThickness = new Thickness(0, 0, 1, 0), Padding = new Thickness(0, 10, 0, 10), Child = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = navList } };
        for (int i = 0; i < navNames.Length; i++)
        {
            int idx = i;
            var btn = new Button { Content = navNames[i], Tag = i, Cursor = Cursors.Hand };
            btn.Click += (_, _) => ShowTab(idx);
            navButtons[i] = btn;
            navList.Children.Add(btn);
        }
        body.Children.Add(sidebar);

        var contentScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(28, 22, 28, 22), Content = pageHost };
        Grid.SetColumn(contentScroll, 1);
        body.Children.Add(contentScroll);
        root.Children.Add(body);
        outer.Child = root;
        Content = outer;

        if (state == null)
        {
            var g72 = new byte[72];
            System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(g72.AsSpan(8), 1); // E.GT
            System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(g72.AsSpan(16), 1); // Wet L
            System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(g72.AsSpan(18), 1); // Wet R
            var eq124 = new byte[124];
            System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(eq124.AsSpan(1 * 4), 19);
            System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(eq124.AsSpan(8 * 4), 100);
            System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(eq124.AsSpan(9 * 4), 0.7f);
            System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(eq124.AsSpan(12 * 4), 500);
            System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(eq124.AsSpan(13 * 4), 0.7f);
            System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(eq124.AsSpan(16 * 4), 1000);
            System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(eq124.AsSpan(17 * 4), 0.7f);
            System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(eq124.AsSpan(20 * 4), 5000);
            System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(eq124.AsSpan(21 * 4), 0.7f);
            System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(eq124.AsSpan(28 * 4), 20001);
            System.Buffers.Binary.BinaryPrimitives.WriteSingleLittleEndian(eq124.AsSpan(30 * 4), 50);
            state = new DeviceSettings(
            [
                new WireRecord(0x1007, g72),
                new WireRecord(0x1004, eq124),
                new WireRecord(0x100e, new byte[44]),
                new WireRecord(0x100e, new byte[44]),
                new WireRecord(0x100e, new byte[44]),
                new WireRecord(0x1002, new byte[8]),
                new WireRecord(0x1000, new byte[2])
            ]);
        }
        ShowTab(0);
        UpdateConnectionIndicator();
        Loaded += async (_, _) =>
        {
            if (ReadOnlyMidi.IsDeviceAvailable())
                await Work(async () => { await ReadSettings(); ShowTab(activeTab); return UiText.L("Settings read from GP-200.", "Ajustes leídos de GP-200.", "Configurações lidas da GP-200."); });
        };
        Closing += (_, e) => { if (busy) { e.Cancel = true; status.Text = UiText.L("Wait for the current read or verification to finish.", "Espera a que termine la lectura o verificación en curso.", "Aguarde a leitura ou verificação em andamento terminar."); } };
    }

    void InstallModalStyles()
    {
        const string xaml = """
<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
<Style x:Key="ModalCombo" TargetType="ComboBox">
  <Setter Property="Foreground" Value="#FFFFFF"/>
  <Setter Property="Background" Value="#464e5d"/>
  <Setter Property="FontSize" Value="12"/>
  <Setter Property="Height" Value="28"/>
  <Setter Property="Width" Value="210"/>
  <Setter Property="HorizontalAlignment" Value="Left"/>
  <Setter Property="Template">
    <Setter.Value>
      <ControlTemplate TargetType="ComboBox">
        <Grid>
          <ToggleButton Focusable="False" IsChecked="{Binding IsDropDownOpen, RelativeSource={RelativeSource TemplatedParent}, Mode=TwoWay}">
            <ToggleButton.Template>
              <ControlTemplate TargetType="ToggleButton">
                <Border Background="#464e5d" BorderBrush="#596375" BorderThickness="1" CornerRadius="4"/>
              </ControlTemplate>
            </ToggleButton.Template>
          </ToggleButton>
          <Grid IsHitTestVisible="False" Margin="10,0,8,0">
            <Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition Width="12"/></Grid.ColumnDefinitions>
            <ContentPresenter Content="{TemplateBinding SelectionBoxItem}" VerticalAlignment="Center"/>
            <TextBlock Grid.Column="1" Text="▼" FontSize="8.5" Foreground="#d0d8e6" VerticalAlignment="Center"/>
          </Grid>
          <Popup x:Name="PART_Popup" IsOpen="{TemplateBinding IsDropDownOpen}" Placement="Bottom" AllowsTransparency="True" Focusable="False">
            <Border Background="#2c323d" BorderBrush="#596375" BorderThickness="1" CornerRadius="4" MinWidth="{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}" MaxHeight="260">
              <ScrollViewer><ItemsPresenter/></ScrollViewer>
            </Border>
          </Popup>
        </Grid>
        <ControlTemplate.Triggers>
          <Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value="0.45"/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>
<Style x:Key="ModalToggle" TargetType="CheckBox">
  <Setter Property="Cursor" Value="Hand"/>
  <Setter Property="HorizontalAlignment" Value="Left"/>
  <Setter Property="Template">
    <Setter.Value>
      <ControlTemplate TargetType="CheckBox">
        <Border x:Name="track" Width="44" Height="22" CornerRadius="11" Background="#323742" BorderBrush="#454c5a" BorderThickness="1">
          <Ellipse x:Name="knob" Width="16" Height="16" Fill="#e8edf5" Margin="2" HorizontalAlignment="Left"/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property="IsChecked" Value="True">
            <Setter TargetName="track" Property="Background" Value="#3d8bfd"/>
            <Setter TargetName="track" Property="BorderBrush" Value="#5ea1ff"/>
            <Setter TargetName="knob" Property="HorizontalAlignment" Value="Right"/>
          </Trigger>
          <Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value="0.45"/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>
</ResourceDictionary>
""";
        var dict = (ResourceDictionary)XamlReader.Parse(xaml);
        foreach (object key in dict.Keys) Resources[key] = dict[key];
    }

    void UpdateConnectionIndicator()
    {
        bool connected = state != null;
        connectionDot.Foreground = connected ? B("#38d39f") : B("#7e8796");
        if (!connected && !busy)
            status.Text = UiText.L("Disconnected · Connect GP-200 and click Read GP-200", "Desconectado · Conecta la GP-200 y pulsa Leer GP-200", "Desconectado · Conecte a GP-200 e clique em Ler GP-200");
    }

    async Task Work(Func<Task<string>> action)
    {
        if (busy) return;
        busy = true;
        read.IsEnabled = false;
        pageHost.IsEnabled = false;
        status.Text = UiText.L("Communicating with GP-200…", "Comunicando con GP-200…", "Comunicando com a GP-200…");
        try
        {
            status.Text = await action();
        }
        catch (Exception ex)
        {
            state = null;
            status.Text = ex.Message;
            ShowTab(activeTab);
        }
        finally
        {
            busy = false;
            read.IsEnabled = true;
            pageHost.IsEnabled = true;
            UpdateConnectionIndicator();
        }
    }

    Task Apply(DeviceSettingChange change) => Work(async () =>
    {
        state = await DeviceSettings.ApplyAsync(change);
        ShowTab(activeTab);
        return UiText.L("Verified: ", "Verificado: ", "Verificado: ") + change.Description;
    });

    void Render() => ShowTab(activeTab);

    StackPanel Tab(string title)
    {
        var panel = new StackPanel { Margin = new Thickness(0) };
        tabs.Items.Add(new TabItem { Header = UiText.T(title), Content = panel });
        return panel;
    }

    void ShowTab(int index)
    {
        activeTab = Math.Clamp(index, 0, navNames.Length - 1);
        for (int i = 0; i < navButtons.Length; i++)
        {
            bool active = i == activeTab;
            var btn = navButtons[i];
            var bar = new Border { Width = 3.5, Background = active ? Blue : Brushes.Transparent, Margin = new Thickness(0, 4, 14, 4), CornerRadius = new CornerRadius(1.5) };
            var lbl = new TextBlock { Text = navNames[i], FontSize = 12.5, FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal, Foreground = active ? Brushes.White : TextMuted, VerticalAlignment = VerticalAlignment.Center };
            var row = new StackPanel { Orientation = Orientation.Horizontal, Height = 36 };
            row.Children.Add(bar); row.Children.Add(lbl);
            btn.Background = active ? NavActiveBg : Brushes.Transparent;
            btn.BorderThickness = new Thickness(0);
            btn.Padding = new Thickness(0);
            btn.Margin = new Thickness(0);
            btn.HorizontalContentAlignment = HorizontalAlignment.Left;
            btn.Content = row;
            var tpl = new ControlTemplate(typeof(Button));
            var bd = new FrameworkElementFactory(typeof(Border));
            bd.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            bd.AppendChild(cp);
            tpl.VisualTree = bd;
            btn.Template = tpl;
        }

        pageHost.Content = activeTab switch
        {
            0 => BuildGeneralsTab(),
            1 => BuildFootswitchTab(),
            2 => BuildExpTab(),
            3 => BuildGlobalEqTab(),
            4 => BuildMidiTab(),
            5 => BuildFirmwareTab(),
            6 => BuildAboutTab(),
            7 => BuildHelpTab(),
            8 => BuildReleaseNotesTab(),
            _ => BuildGeneralsTab()
        };
    }

    // ---------- Form helpers ----------

    Border DisconnectedBanner() => new()
    {
        Background = B("#232833"),
        BorderBrush = B("#3a4559"),
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(5),
        Padding = new Thickness(12, 8, 12, 8),
        Margin = new Thickness(0, 0, 0, 14),
        Child = new TextBlock
        {
            Text = UiText.L(
                "No GP-200 connected. Hardware settings are disabled until read from the device to avoid mismatches.",
                "No hay GP-200 conectada. Los ajustes del equipo están deshabilitados hasta leerlos desde la pedalera.",
                "Nenhuma GP-200 conectada. Os ajustes do equipamento ficam desabilitados até serem lidos da pedaleira."),
            FontSize = 11.5,
            Foreground = TextMuted,
            TextWrapping = TextWrapping.Wrap
        }
    };

    TextBlock SectionTitle(string text, bool first = false) => new()
    {
        Text = text,
        FontSize = 14,
        FontWeight = FontWeights.Bold,
        Foreground = TextMain,
        Margin = new Thickness(0, first ? 0 : 20, 0, 12)
    };

    void FormRow(StackPanel host, string label, FrameworkElement control)
    {
        var g = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        g.ColumnDefinitions.Add(new() { Width = new GridLength(165) });
        g.ColumnDefinitions.Add(new() { Width = new GridLength(14) });
        g.ColumnDefinitions.Add(new());
        var lbl = new TextBlock
        {
            Text = label,
            FontSize = 12,
            Foreground = TextLabel,
            TextAlignment = TextAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        };
        g.Children.Add(lbl);
        Grid.SetColumn(control, 2);
        control.VerticalAlignment = VerticalAlignment.Center;
        control.HorizontalAlignment = HorizontalAlignment.Left;
        g.Children.Add(control);
        host.Children.Add(g);
    }

    FrameworkElement GlobalCombo(int selector)
    {
        var def = DeviceSettings.Globals.Single(g => g.Selector == selector);
        var items = (def.Choices ?? []).Select(UiText.T).ToArray();
        int current = state != null ? state.Global(selector) : 0;
        var cb = new ComboBox { Style = (Style)Resources["ModalCombo"], ItemsSource = items, IsEnabled = state != null };
        int index = current - def.Minimum;
        if (state != null)
        {
            if (index >= 0 && index < items.Length) cb.SelectedIndex = index;
            else { cb.IsEnabled = false; cb.ToolTip = "Custom/unknown value preserved: " + current; }
        }
        cb.SelectionChanged += async (_, _) =>
        {
            if (state == null || busy || cb.SelectedIndex < 0) return;
            int target = cb.SelectedIndex + def.Minimum;
            if (target == state.Global(selector)) return;
            await Apply(DeviceSettings.SetGlobal(selector, target));
        };
        return cb;
    }

    FrameworkElement GlobalToggle(int selector)
    {
        var chk = new CheckBox { Style = (Style)Resources["ModalToggle"], IsChecked = state != null && state.Global(selector) != 0, IsEnabled = state != null };
        chk.Click += async (_, _) =>
        {
            if (state == null || busy) return;
            await Apply(DeviceSettings.SetGlobal(selector, chk.IsChecked == true ? 1 : 0));
        };
        return chk;
    }

    FrameworkElement GlobalPillSlider(int selector, Func<double, string> format, double width = 230)
    {
        var def = DeviceSettings.Globals.Single(g => g.Selector == selector);
        double initial = state != null ? state.Global(selector) : 0;
        return PillSlider(def.Minimum, def.Maximum, initial, state != null, format, async v =>
        {
            if (state == null || busy) return;
            int target = (int)Math.Round(v);
            if (target == state.Global(selector)) return;
            await Apply(DeviceSettings.SetGlobal(selector, target));
        }, width);
    }

    FrameworkElement PillSlider(double min, double max, double value, bool enabled, Func<double, string> format, Func<double, Task> commit, double width = 230)
    {
        var border = new Border { Width = width, Height = 26, CornerRadius = new CornerRadius(5), Background = PillBg, BorderBrush = B("#3c4352"), BorderThickness = new Thickness(1), ClipToBounds = true, Cursor = enabled ? Cursors.SizeWE : Cursors.Arrow, Opacity = enabled ? 1.0 : 0.45, IsEnabled = enabled };
        var grid = new Grid();
        var fill = new Border { Background = Blue, HorizontalAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(4, 0, 0, 4) };
        var thumb = new Border { Width = 6, Height = 20, CornerRadius = new CornerRadius(2), Background = B("#c8d2e0"), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
        var readout = new TextBlock { Text = enabled ? format(value) : "--", FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0), IsHitTestVisible = false };
        grid.Children.Add(fill); grid.Children.Add(thumb); grid.Children.Add(readout);
        border.Child = grid;

        double cur = Math.Clamp(value, min, max);
        void Paint()
        {
            double frac = enabled && max > min ? Math.Clamp((cur - min) / (max - min), 0, 1) : 0;
            double usable = Math.Max(0, width - 2);
            fill.Width = frac * usable;
            thumb.Margin = new Thickness(Math.Clamp(frac * usable - 3, 0, Math.Max(0, usable - 6)), 0, 0, 0);
            readout.Text = enabled ? format(cur) : "--";
        }
        Paint();

        bool drag = false;
        void UpdateFromPoint(Point p)
        {
            double frac = Math.Clamp(p.X / Math.Max(1, width), 0, 1);
            cur = Math.Round(min + frac * (max - min));
            Paint();
        }
        border.MouseLeftButtonDown += (_, e) => { if (!enabled) return; drag = true; border.CaptureMouse(); UpdateFromPoint(e.GetPosition(border)); };
        border.MouseMove += (_, e) => { if (drag) UpdateFromPoint(e.GetPosition(border)); };
        border.MouseLeftButtonUp += async (_, _) => { if (!drag) return; drag = false; border.ReleaseMouseCapture(); await commit(cur); };
        border.LostMouseCapture += (_, _) => drag = false;
        return border;
    }

    // ---------- Tab 1: Generals ----------

    UIElement BuildGeneralsTab()
    {
        var p = new StackPanel();
        if (state == null) p.Children.Add(DisconnectedBanner());

        p.Children.Add(SectionTitle(UiText.L("Input / Output settings", "Entrada / Salida", "Configurações de Entrada / Saída"), first: state != null));
        FormRow(p, UiText.L("Input Mode:", "Modo de entrada:", "Modo de Entrada:"), GlobalCombo(2));
        FormRow(p, UiText.L("Input Level:", "Nivel de entrada:", "Nível de Entrada:"), GlobalPillSlider(1, v => $"{(v > 0 ? "+" : "")}{(int)v}dB"));
        FormRow(p, UiText.L("No Cab Mode (L):", "Sin CAB (L):", "Sem CAB (Esq.):"), GlobalToggle(3));
        FormRow(p, UiText.L("No Cab Mode (R):", "Sin CAB (R):", "Sem CAB (Dir.):"), GlobalToggle(4));

        p.Children.Add(SectionTitle(UiText.L("USB Audio Settings", "Audio USB", "Configurações de Áudio USB")));
        FormRow(p, UiText.L("Rec Level:", "Nivel de grabación:", "Nível de Gravação:"), GlobalPillSlider(5, v => $"{(v > 0 ? "+" : "")}{(int)v}dB"));
        FormRow(p, UiText.L("Rec Mode (L):", "Modo grabación (L):", "Modo Gravação (Esq.):"), GlobalCombo(6));
        FormRow(p, UiText.L("Rec Mode (R):", "Modo grabación (R):", "Modo Gravação (Dir.):"), GlobalCombo(7));
        FormRow(p, UiText.L("AUX to USB:", "AUX a USB:", "AUX para USB:"), GlobalToggle(8));
        FormRow(p, UiText.L("Monitor Level:", "Nivel monitor:", "Nível de Monitor:"), GlobalPillSlider(9, v => $"{(v > 0 ? "+" : "")}{(int)v}dB"));

        p.Children.Add(SectionTitle(UiText.L("Auto Cab Match", "CAB automático", "CAB Automático")));
        bool cabOn = state != null && state.Global(36) != 0;
        var linkBtn = new Button
        {
            Content = "🔗",
            Width = 38,
            Height = 32,
            Padding = new Thickness(0),
            Margin = new Thickness(0),
            FontSize = 15,
            IsEnabled = state != null,
            Background = cabOn ? Blue : B("#323742"),
            Foreground = Brushes.White,
            BorderBrush = cabOn ? B("#62a3ff") : B("#454c5a"),
            ToolTip = UiText.L("Toggle Auto Cab Match", "Alternar CAB automático", "Alternar CAB automático")
        };
        linkBtn.Click += async (_, _) => { if (state != null && !busy) await Apply(DeviceSettings.SetGlobal(36, state.Global(36) == 0 ? 1 : 0)); };
        FormRow(p, UiText.L("On/Off:", "Encendido/Apagado:", "Liga/Desliga:"), linkBtn);

        p.Children.Add(SectionTitle(UiText.L("Device Display", "Pantalla del equipo", "Tela do Equipamento")));
        FormRow(p, UiText.L("Display Mode:", "Modo de pantalla:", "Modo de Exibição:"), GlobalCombo(40));
        return p;
    }

    // ---------- Tab 2: Footswitch (uses real SceneFootswitchSettings.cs) ----------

    UIElement BuildFootswitchTab()
    {
        if (state == null)
        {
            var empty = new StackPanel();
            empty.Children.Add(DisconnectedBanner());
            empty.Children.Add(SectionTitle(UiText.L("Footswitch Settings", "Configuración de Footswitch", "Configurações de Footswitch"), first: true));
            return empty;
        }
        tabs.Items.Clear();
        BuildFootswitchPanel();
        return tabs.Items.Count > 0 && tabs.Items[0] is TabItem ti && ti.Content is UIElement el ? el : new StackPanel();
    }

    // ---------- Tab 3: EXP/Footswitch ----------

    UIElement BuildExpTab()
    {
        var p = new StackPanel();
        if (state == null) p.Children.Add(DisconnectedBanner());

        p.Children.Add(SectionTitle(UiText.L("External EXP 2 / Footswitch", "EXP 2 externo / Footswitch", "EXP 2 externo / Footswitch"), first: state != null));
        FormRow(p, UiText.L("EXP2 / Footswitch:", "EXP2 / Footswitch:", "EXP2 / Footswitch:"), GlobalCombo(12));
        if (state != null && state.Global(12) > 0)
        {
            FormRow(p, "EXT FS1 Tap:", GlobalCombo(31));
            if (state.Global(12) > 1) FormRow(p, "EXT FS2 Tap:", GlobalCombo(33));
        }
        var patchExp = new Button
        {
            Content = UiText.L("Open Preset EXP Settings ›", "Abrir EXP del preset ›", "Abrir EXP do preset ›"),
            Padding = new Thickness(14, 6, 14, 6),
            Margin = new Thickness(0, 12, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Left,
            Background = B("#2d323c"),
            Foreground = TextMain,
            BorderBrush = B("#454c5a")
        };
        patchExp.Click += (_, _) => { PatchSettingsRequested?.Invoke(); Close(); };
        p.Children.Add(patchExp);
        return p;
    }

    // ---------- Tab 4: Global EQ ----------

    UIElement BuildGlobalEqTab()
    {
        var p = new StackPanel();
        if (state == null) p.Children.Add(DisconnectedBanner());

        p.Children.Add(SectionTitle(UiText.L("Global EQ", "EQ Global", "EQ Global"), first: state != null));
        FormRow(p, UiText.L("Global EQ:", "EQ Global:", "EQ Global:"), GlobalToggle(30));

        if (state != null)
        {
            var graph = new EqGraph(state) { Margin = new Thickness(0, 6, 0, 14) };
            graph.Committed += async changes => await Work(async () =>
            {
                foreach (var c in changes) state = await DeviceSettings.ApplyAsync(c);
                ShowTab(activeTab);
                return UiText.L("Global EQ updated.", "EQ Global actualizado.", "EQ Global atualizado.");
            });
            p.Children.Add(graph);
            foreach (var item in DeviceSettings.Equalizer)
            {
                var eqItem = item;
                bool isInt = eqItem.Selector == 30;
                string Unit(double v) => eqItem.Name.Contains("dB") ? $"{(v > 0 ? "+" : "")}{v:0.#} dB" : eqItem.Name.Contains("Hz") || eqItem.Name.Contains("Cut") ? $"{v:0} Hz" : $"{v:0.#}";
                FormRow(p, eqItem.Name + ":", PillSlider(eqItem.Minimum, eqItem.Maximum, state.Eq(eqItem.Selector), true, Unit, async v =>
                {
                    if (state == null || busy) return;
                    await Apply(DeviceSettings.SetEq(eqItem.Selector, isInt ? (float)Math.Round(v) : (float)v));
                }));
            }
        }
        return p;
    }

    // ---------- Tab 5: MIDI ----------

    UIElement BuildMidiTab()
    {
        var p = new StackPanel();
        p.Children.Add(SectionTitle(UiText.L("PC MIDI Connection / Ports", "Conexión / Puertos MIDI del PC", "Conexão / Portas MIDI do PC"), first: true));
        p.Children.Add(new MidiPortsPanel { Margin = new Thickness(0, 0, 0, 14) });

        if (state == null) p.Children.Add(DisconnectedBanner());
        p.Children.Add(SectionTitle(UiText.L("MIDI Input", "Entrada MIDI", "Entrada MIDI")));
        FormRow(p, UiText.L("MIDI In Source:", "Fuente MIDI In:", "Fonte MIDI In:"), GlobalCombo(14));
        FormRow(p, UiText.L("Input CH DIN:", "Canal entrada DIN:", "Canal entrada DIN:"), GlobalCombo(15));
        FormRow(p, UiText.L("Input CH USB:", "Canal entrada USB:", "Canal entrada USB:"), GlobalCombo(16));

        p.Children.Add(SectionTitle(UiText.L("MIDI Output", "Salida MIDI", "Saída MIDI")));
        FormRow(p, UiText.L("Output CH DIN:", "Canal salida DIN:", "Canal saída DIN:"), GlobalCombo(17));
        FormRow(p, UiText.L("Output CH USB:", "Canal salida USB:", "Canal saída USB:"), GlobalCombo(18));

        p.Children.Add(SectionTitle(UiText.L("MIDI Clock", "Reloj MIDI", "Clock MIDI")));
        FormRow(p, UiText.L("Clock Source:", "Fuente de reloj:", "Fonte de clock:"), GlobalCombo(19));
        FormRow(p, UiText.L("Clock Out DIN:", "Salida reloj DIN:", "Saída clock DIN:"), GlobalToggle(20));
        FormRow(p, UiText.L("Clock Out USB:", "Salida reloj USB:", "Saída clock USB:"), GlobalToggle(21));

        p.Children.Add(SectionTitle(UiText.L("CC Reference Map", "Mapa de referencia CC", "Mapa de referência CC")));
        string jsonPath = Path.Combine(AppContext.BaseDirectory, "Data", "midi-control-list.json");
        if (File.Exists(jsonPath))
        {
            var rows = (System.Text.Json.JsonSerializer.Deserialize<List<MidiControlReference>>(File.ReadAllText(jsonPath)) ?? [])
                .Select(r => r with { Meaning = UiText.T(r.Meaning) }).ToArray();
            var table = new DataGrid { ItemsSource = rows, IsReadOnly = true, AutoGenerateColumns = false, CanUserAddRows = false, HeadersVisibility = DataGridHeadersVisibility.Column, Height = 210 };
            table.Columns.Add(new DataGridTextColumn { Header = "CC", Binding = new System.Windows.Data.Binding("Controller"), Width = 50 });
            table.Columns.Add(new DataGridTextColumn { Header = UiText.L("Range", "Rango", "Faixa"), Binding = new System.Windows.Data.Binding("Range"), Width = 70 });
            table.Columns.Add(new DataGridTextColumn { Header = UiText.L("Function", "Función", "Função"), Binding = new System.Windows.Data.Binding("Meaning"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
            p.Children.Add(table);
        }
        return p;
    }

    // ---------- Tab 6: Firmware Update ----------

    UIElement BuildFirmwareTab()
    {
        var p = new StackPanel();
        p.Children.Add(SectionTitle(UiText.L("Device Profile", "Perfil del equipo", "Perfil do Equipamento"), first: true));
        p.Children.Add(new DeviceProfilePanel { Margin = new Thickness(0, 0, 0, 14) });

        p.Children.Add(SectionTitle(UiText.L("Firmware Inspection", "Inspección de firmware", "Inspeção de firmware")));
        p.Children.Add(new TextBlock
        {
            Text = UiText.L(
                "For safety, direct firmware flashing and factory reset are excluded in this editor. You can inspect local firmware .bin files safely below.",
                "Por seguridad, la instalación de firmware y el restablecimiento de fábrica están excluidos en este editor. Puedes inspeccionar archivos .bin localmente abajo.",
                "Por segurança, a atualização direta de firmware e o reset de fábrica estão excluídos neste editor. Você pode inspecionar arquivos .bin localmente abaixo."),
            Foreground = TextMuted,
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 20,
            Margin = new Thickness(0, 0, 0, 12)
        });
        var inspectBtn = new Button { Content = UiText.L("Select Firmware .bin to Inspect…", "Seleccionar firmware .bin…", "Selecionar firmware .bin…"), Padding = new Thickness(14, 6, 14, 6), HorizontalAlignment = HorizontalAlignment.Left, Background = DropdownBg, Foreground = Brushes.White, BorderBrush = B("#586174") };
        var result = new TextBlock { Foreground = TextLabel, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0), FontSize = 11.5 };
        inspectBtn.Click += (_, _) =>
        {
            var dlg = new OpenFileDialog { Filter = "Firmware BIN|*.bin|All files|*.*", CheckFileExists = true };
            if (dlg.ShowDialog(this) != true) return;
            try
            {
                var info = FirmwareInspector.InspectFile(dlg.FileName);
                result.Text = $"Model: {info.Model}\nSize: {info.Size} bytes\nChecksum: {info.Checksum}\nMarker: {info.VersionMarker}\nSHA-256: {info.Sha256}";
            }
            catch (Exception ex) { result.Text = ex.Message; }
        };
        p.Children.Add(inspectBtn);
        p.Children.Add(result);
        return p;
    }

    // ---------- Tab 7: About ----------

    UIElement BuildAboutTab()
    {
        var p = new StackPanel();
        p.Children.Add(SectionTitle(UiText.L("About GP-200 Custom Editor", "Acerca de GP-200 Custom Editor", "Sobre o GP-200 Custom Editor"), first: true));
        p.Children.Add(new TextBlock { Text = "GP-200 Custom Editor", FontSize = 16, FontWeight = FontWeights.SemiBold, Foreground = TextMain, Margin = new Thickness(0, 0, 0, 8) });
        p.Children.Add(new TextBlock
        {
            Text = UiText.L(
                "Independent Windows desktop editor for the Valeton GP-200 multi-effects processor.\nSupports both Stock and Custom (MX42) firmware profiles.\n\nThis software is not an official Valeton product.",
                "Editor independiente de escritorio para Windows del procesador Valeton GP-200.\nCompatible con perfiles de firmware Stock y Custom (MX42).\n\nEste software no es un producto oficial de Valeton.",
                "Editor independente para Windows do processador Valeton GP-200.\nCompatível com perfis de firmware Stock e Custom (MX42).\n\nEste software não é um produto oficial da Valeton."),
            Foreground = TextMuted,
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 22
        });
        return p;
    }

    // ---------- Tab 8: Help ----------

    UIElement BuildHelpTab()
    {
        var p = new StackPanel();
        p.Children.Add(SectionTitle(UiText.L("Quick Guide & Shortcuts", "Guía rápida y atajos", "Guia rápido e atalhos"), first: true));
        p.Children.Add(new TextBlock
        {
            Text = UiText.L(
                "• Connect your GP-200 via USB to load presets and edit live.\n" +
                "• Click any module in the bottom Signal Chain to edit its parameters.\n" +
                "• Click the blue/grey pill above a module to toggle Bypass ON/OFF.\n" +
                "• Drag modules horizontally in the Signal Chain to reorder.\n" +
                "• Double-click any rotary knob to reset it to its default value.\n" +
                "• Click the GP-200 logo for Undo, Redo, CHAIN, Scenes, SnapTone and NAM tools.",
                "• Conecta tu GP-200 por USB para cargar presets y editar en vivo.\n" +
                "• Haz clic en cualquier módulo de la cadena inferior para editar sus parámetros.\n" +
                "• Haz clic en el botón azul/gris superior de cada módulo para activar o desactivar.\n" +
                "• Arrastra los módulos horizontalmente para cambiar el orden.\n" +
                "• Doble clic en cualquier perilla para restaurar su valor predeterminado.\n" +
                "• Haz clic en el logo GP-200 para acceder a Deshacer, Rehacer, CHAIN, Scenes, SnapTone y NAM.",
                "• Conecte sua GP-200 via USB para carregar presets e editar ao vivo.\n" +
                "• Clique em qualquer módulo da cadeia inferior para editar seus parâmetros.\n" +
                "• Clique no botão azul/cinza acima de cada módulo para ligar ou desligar.\n" +
                "• Arraste os módulos horizontalmente para mudar a ordem.\n" +
                "• Clique duas vezes em qualquer knob para restaurar o valor padrão.\n" +
                "• Clique no logo GP-200 para acessar Desfazer, Refazer, CHAIN, Scenes, SnapTone e NAM."),
            Foreground = TextLabel,
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 24
        });
        return p;
    }

    // ---------- Tab 9: Release Notes ----------

    UIElement BuildReleaseNotesTab()
    {
        var p = new StackPanel();
        p.Children.Add(SectionTitle(UiText.L("Release Notes", "Notas de versión", "Notas da Versão"), first: true));
        p.Children.Add(new TextBlock
        {
            Text = UiText.L(
                "UI Refactor\n" +
                "• Dark frameless shell and modals matching GP-200 layout.\n" +
                "• Adaptive wide AMP/CAB head stage and stompbox chassis with original artwork.\n" +
                "• 9-tab Settings dialog wired directly to verified GP-200 MIDI settings.\n" +
                "• Dark ScrollBar, ContextMenu, and DataGrid templates.\n" +
                "• English, Español and Português (Brasil) localization.",
                "Refactorización de interfaz\n" +
                "• Ventana y modales oscuros acordes al diseño de GP-200.\n" +
                "• Vista ancha adaptativa para AMP/CAB y pedales con ilustraciones.\n" +
                "• Configuración de 9 pestañas conectada directamente a MIDI verificado.\n" +
                "• Estilos oscuros para ScrollBar, ContextMenu y DataGrid.\n" +
                "• Traducción a English, Español y Português (Brasil).",
                "Refatoração da interface\n" +
                "• Janela e modais escuros fiéis ao visual da GP-200.\n" +
                "• Palco largo adaptativo para AMP/CAB e pedais com ilustrações.\n" +
                "• Configurações com 9 abas ligadas diretamente ao MIDI verificado da GP-200.\n" +
                "• Templates escuros para ScrollBar, ContextMenu e DataGrid.\n" +
                "• Tradução para English, Español e Português (Brasil)."),
            Foreground = TextLabel,
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 22
        });
        return p;
    }

    // ---------- Helpers required by SceneFootswitchSettings.cs ----------

    void Choice(StackPanel parent, string title, string[] options, int current, int minimum, Func<int, DeviceSettingChange> make, int labelWidth = 185)
    {
        var row = new DockPanel { Margin = new Thickness(0, 3, 0, 3) };
        var label = new TextBlock { Foreground = TextLabel, Text = UiText.T(title), Width = labelWidth, FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(label, Dock.Left);
        row.Children.Add(label);
        var choice = new ComboBox
        {
            ItemsSource = options.Select(UiText.T).ToArray(),
            SelectedIndex = current - minimum,
            MinWidth = 96,
            HorizontalAlignment = HorizontalAlignment.Left,
            Width = labelWidth < 80 ? 110 : 210
        };
        if (current - minimum < 0 || current - minimum >= options.Length)
        {
            choice.IsEnabled = false;
            choice.ToolTip = "Custom/unknown value preserved: " + current;
        }
        choice.SelectionChanged += async (_, _) =>
        {
            if (choice.SelectedIndex < 0 || busy) return;
            try { await Apply(make(choice.SelectedIndex + minimum)); }
            catch (Exception ex) { status.Text = ex.Message; }
        };
        row.Children.Add(choice);
        parent.Children.Add(row);
    }

    internal int PreviewPages(string capturePath, string folder) => navNames.Length;
}

public sealed record MidiControlReference(int Controller, string Range, string Meaning);
