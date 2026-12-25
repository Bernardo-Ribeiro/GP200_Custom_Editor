using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
namespace Gp200.Replica;
public sealed partial class EditorWindow
{
    readonly TextBlock connectionBadge=new(){FontSize=10,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(10,0,0,0)};
    readonly StackPanel patchOverview=new();
    readonly ContentControl effectInfoHost=new();
    Border? effectInfoBorder;
    Border? chainSignalLine;
    Border? drumControlWell;
    Action<double>? applyInterfaceScale;
    bool drumPlaying;
    int drumBpm=120;
    bool drumSyncing;
    static Border Card(UIElement child,int padding=12)=>new(){Child=child,Padding=new Thickness(padding),Background=PanelBrush,BorderBrush=Brush("#364052"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(7)};
    static UIElement BuildMiniDeviceLogo()
    {
        var box=new Border{Width=34,Height=20,CornerRadius=new CornerRadius(2),Background=Brush("#232b38"),BorderBrush=Brush("#7e8ca2"),BorderThickness=new Thickness(1),Margin=new Thickness(0,0,8,0),VerticalAlignment=VerticalAlignment.Center};
        var g=new Grid{Margin=new Thickness(3,2,3,2)};
        g.RowDefinitions.Add(new(){Height=new GridLength(1,GridUnitType.Star)});
        g.RowDefinitions.Add(new(){Height=new GridLength(5)});
        var screen=new Border{Background=Brush("#4d6b8e"),CornerRadius=new CornerRadius(1),Margin=new Thickness(0,0,8,1)};
        g.Children.Add(screen);
        var dots=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
        for(int i=0;i<4;i++)dots.Children.Add(new Ellipse{Width=2.5,Height=2.5,Fill=Brush("#a8b6cc"),Margin=new Thickness(1,0,1,0)});
        Grid.SetRow(dots,1);g.Children.Add(dots);
        box.Child=g;
        return box;
    }
    UIElement BuildCustomTitleBar()
    {
        var bar=new Border{Height=28,Background=Brush("#1d2128"),BorderBrush=Brush("#14181f"),BorderThickness=new Thickness(0,0,0,1)};
        var grid=new Grid();
        grid.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        grid.ColumnDefinitions.Add(new());
        grid.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        // Right standard Windows controls (Minimize / Maximize / Close)
        var winBtns=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,6,0)};
        Button WinBtn(string glyph,string tip,Action click,bool isClose=false)
        {
            var b=new Button{Content=glyph,ToolTip=tip,Width=32,Height=24,Padding=new Thickness(0),Margin=new Thickness(1,0,0,0),Background=Brushes.Transparent,BorderThickness=new Thickness(0),Foreground=Brush("#c2ccd9"),FontSize=12};
            b.MouseEnter+=(_,_)=>b.Background=isClose?Brush("#c42b1c"):Brush("#2e3645");
            b.MouseLeave+=(_,_)=>b.Background=Brushes.Transparent;
            b.Click+=(_,_)=>click();
            return b;
        }
        winBtns.Children.Add(WinBtn("—",UiText.L("Minimize","Minimizar","Minimizar"),()=>WindowState=WindowState.Minimized));
        winBtns.Children.Add(WinBtn("□",UiText.L("Maximize / Restore","Maximizar / Restaurar","Maximizar / Restaurar"),()=>WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized));
        winBtns.Children.Add(WinBtn("✕",UiText.L("Close","Cerrar","Fechar"),Close,true));
        Grid.SetColumn(winBtns,2);
        grid.Children.Add(winBtns);
        bar.Child=grid;
        bar.MouseLeftButtonDown+=(_,e)=>{if(e.ClickCount==2)WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;else DragMove();};
        return bar;
    }
    void SwitchLanguage(string code)
    {
        var p=AppPreferences.Load();
        (p with{Language=code}).Save();
        UiText.Language=code;
        string msg=code=="pt-BR"?"Idioma alterado para Português (Brasil).\nDeseja reiniciar o aplicativo agora para aplicar em toda a interface?"
            :code=="es"?"Idioma cambiado a Español.\n¿Deseas reiniciar la aplicación ahora para aplicarlo en toda la interfaz?"
            :"Language changed to English.\nDo you want to restart the app now to apply it everywhere?";
        string title=code=="pt-BR"?"Idioma":code=="es"?"Idioma":"Language";
        if(UiDialogs.Show(this,msg,title,MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes)
        {
            if(Environment.ProcessPath is { } exe)
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo{FileName=exe,UseShellExecute=true});
                Application.Current.Shutdown();
            }
        }
    }
    ContextMenu BuildLanguageMenu()
    {
        var menu=DarkContextMenu(this);
        foreach(var (code,label) in new[]{("en","English"),("es","Español"),("pt-BR","Português (Brasil)")})
        {
            var item=new MenuItem{Header=label,IsCheckable=true,IsChecked=UiText.Language==code};
            item.Click+=(_,_)=>SwitchLanguage(code);
            menu.Items.Add(item);
        }
        return menu;
    }
    UIElement BuildExtrasMenu()
    {
        var menu=DarkContextMenu(this);
        var undoItem=new MenuItem{Header=UiText.L("Undo","Deshacer","Desfazer")};undoItem.Click+=(_,_)=>Guard(()=>History(false));menu.Items.Add(undoItem);
        var redoItem=new MenuItem{Header=UiText.L("Redo","Rehacer","Refazer")};redoItem.Click+=(_,_)=>Guard(()=>History(true));menu.Items.Add(redoItem);
        menu.Items.Add(new Separator());
        var chainItem=new MenuItem{Header=UiText.L("Enable CHAIN (A/B Split)","Activar CHAIN (División A/B)","Ativar CHAIN (Divisão A/B)"),IsCheckable=true,IsChecked=current!=null&&ChainRouting.Enabled(current.Document.FxLoopMode),IsEnabled=catalog.IsMx42&&enableChain.IsEnabled};
        chainItem.Click+=(_,_)=>Guard(()=>
        {
            if(current==null||!catalog.IsMx42)return;
            var p=current.Document;bool next=!ChainRouting.Enabled(p.FxLoopMode);
            int split=Math.Clamp(chainSplits.GetValueOrDefault(current,ChainRouting.Boundary(p)),p.RoutingRaw[0],p.RoutingRaw[1]);
            Edit(d=>ChainRouting.SetEnabled(d,next,split,nativeChainModes.GetValueOrDefault(current,0)));
        });
        menu.Items.Add(chainItem);
        var sceneItem=new MenuItem{Header=UiText.L("Enable Scenes (A–D)","Activar Scenes (A–D)","Ativar Scenes (A–D)"),IsCheckable=true,IsChecked=sceneToolbar.Toggle.IsChecked==true,IsEnabled=catalog.IsMx42&&sceneToolbar.Toggle.IsEnabled};
        sceneItem.Click+=async(_,_)=>await sceneToolbar.Run(sceneToolbar.Status==4?2:1);
        menu.Items.Add(sceneItem);
        menu.Items.Add(new Separator());
        var snapItem=new MenuItem{Header=UiText.L("Load SnapTone…","Cargar SnapTone…","Carregar SnapTone…")};snapItem.Click+=(_,_)=>Guard(()=>OpenDevicePanel(()=>new SnapToneImportWindow()));menu.Items.Add(snapItem);
        if(catalog.IsMx42)
        {
            var namItem=new MenuItem{Header=UiText.L("Load NAM…","Cargar NAM…","Carregar NAM…")};namItem.Click+=(_,_)=>Guard(()=>OpenDevicePanel(()=>new Mx42NamWindow()));menu.Items.Add(namItem);
        }
        menu.Items.Add(new Separator());
        var langMenu=new MenuItem{Header=UiText.L("Language","Idioma","Idioma")};
        foreach(var (code,label) in new[]{("en","English"),("es","Español"),("pt-BR","Português (Brasil)")})
        {
            var item=new MenuItem{Header=label,IsCheckable=true,IsChecked=UiText.Language==code};
            item.Click+=(_,_)=>SwitchLanguage(code);
            langMenu.Items.Add(item);
        }
        menu.Items.Add(langMenu);
        menu.Items.Add(new Separator());
        var settingsItem=new MenuItem{Header=UiText.L("Settings…","Configuración…","Configurações…")};settingsItem.Click+=(_,_)=>Guard(()=>OpenDevicePanel(()=>new SettingsWindow()));menu.Items.Add(settingsItem);
        return menu;
    }
    Grid BuildModernShell()
    {
        InstallModernStyles();
        var root=new Grid{Background=new LinearGradientBrush(Color.FromRgb(41,49,62),Color.FromRgb(46,55,70),90)};
        root.RowDefinitions.Add(new(){Height=GridLength.Auto}); // Custom dark titlebar
        root.RowDefinitions.Add(new(){Height=GridLength.Auto}); // Compact top toolbar (~50px)
        root.RowDefinitions.Add(new());                         // Main body (78% / 22%)
        root.RowDefinitions.Add(new(){Height=GridLength.Auto}); // Compact real status bar (errors / save readback)

        // 0. Custom Dark Titlebar
        root.Children.Add(BuildCustomTitleBar());

        // 1. Compact Top Toolbar (~50px)
        var header=new Grid{Height=50,Margin=new Thickness(14,0,14,0)};
        header.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        header.ColumnDefinitions.Add(new());
        header.ColumnDefinitions.Add(new(){Width=GridLength.Auto});

        // Left: Branding (mini GP-200 icon + GP-200 / VALETON)
        var brand=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        brand.Children.Add(BuildMiniDeviceLogo());
        var brandText=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        brandText.Children.Add(new TextBlock{Text="GP-200",FontSize=16.5,FontWeight=FontWeights.Bold,Foreground=Brush("#f0f4fa"),LineHeight=16});
        brandText.Children.Add(new TextBlock{Text="VALETON",FontSize=7.5,FontWeight=FontWeights.SemiBold,Foreground=Brush("#9aa8bc"),Margin=new Thickness(1,0,0,0)});
        brand.Children.Add(brandText);
        brand.Children.Add(connectionBadge);
        brand.ToolTip=UiText.L("Tools: Undo, Redo, CHAIN, Scenes, SnapTone, NAM","Herramientas: Deshacer, Rehacer, CHAIN, Scenes, SnapTone, NAM","Ferramentas: Desfazer, Refazer, CHAIN, Scenes, SnapTone, NAM");
        brand.Cursor=System.Windows.Input.Cursors.Hand;
        brand.MouseLeftButtonDown+=(_,_)=>{if(BuildExtrasMenu() is ContextMenu cm){cm.PlacementTarget=brand;cm.Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom;cm.VerticalOffset=6;cm.IsOpen=true;}};
        header.Children.Add(brand);

        // Center-Left: Load IR + DRUM bar
        var mid=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        var loadIrContent=new StackPanel{Orientation=Orientation.Horizontal};
        loadIrContent.Children.Add(Text(UiText.L("Load IR","Cargar IR","Carregar IR"),11.5,FontWeights.Medium,Brush("#e8eef7")));
        loadIrContent.Children.Add(new TextBlock{Text="⤓",FontSize=13,Margin=new Thickness(7,-1,0,0),Foreground=Brush("#d0dbed")});
        var loadIrBtn=new Button{Content=loadIrContent,Height=30,Padding=new Thickness(12,0,10,0),Margin=new Thickness(0,0,12,0),Background=new LinearGradientBrush(Color.FromRgb(58,68,85),Color.FromRgb(44,52,66),90),BorderBrush=Brush("#4d5a70")};
        loadIrBtn.Click+=(_,_)=>Guard(()=>OpenDevicePanel(()=>new IrImportWindow(()=>DeviceMidi.ReadCatalogAsync(0x1009),async record=>{var response=await DeviceMidi.SendIrAsync(record);if(response.CleanupErrors.Count!=0)throw new IOException(UiText.T("El driver MIDI no se liberó correctamente."));})));
        mid.Children.Add(loadIrBtn);

        // DRUM recessed control capsule (wired to real DeviceSettings when connected)
        async Task SendDrum(DeviceSettingChange change)
        {
            if(live==null||drumSyncing)return;
            drumSyncing=true;
            try{await DeviceSettings.ApplyAsync(change);}
            catch(Exception ex){status.Text=ex.Message;}
            finally{drumSyncing=false;}
        }
        var drumWell=drumControlWell=new Border{Background=Brush("#1b212c"),BorderBrush=Brush("#364052"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(5),Height=30,Padding=new Thickness(10,0,10,0),IsEnabled=false,Opacity=0.55,ToolTip=UiText.L("Connect GP-200 to control Drums","Conecta la GP-200 para controlar los ritmos","Conecte a GP-200 para controlar a bateria")};
        var drumRow=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        drumRow.Children.Add(Text(UiText.L("DRUM","RITMO","BATERIA"),10.5,FontWeights.SemiBold,Brush("#c8d3e3")));
        var playBtn=new Button{Content="▶",Width=22,Height=22,Padding=new Thickness(0),Margin=new Thickness(8,0,8,0),FontSize=9,Background=Brush("#343e4f"),BorderBrush=Brush("#4a576b"),Foreground=Brush("#dce6f5")};
        playBtn.Click+=async(_,_)=>{if(live==null)return;drumPlaying=!drumPlaying;playBtn.Content=drumPlaying?"■":"▶";playBtn.Background=drumPlaying?Brush("#3e7ce6"):Brush("#343e4f");await SendDrum(DeviceSettings.SetDrumPlaying(drumPlaying));};
        drumRow.Children.Add(playBtn);
        var drumPattern=new ComboBox{ItemsSource=DeviceSettings.DrumPatterns,SelectedIndex=0,Width=112,MinHeight=22,Height=22,FontSize=10.5,Margin=new Thickness(0,0,8,0)};
        drumPattern.SelectionChanged+=async(_,_)=>{if(live!=null&&drumPattern.SelectedIndex>=0)await SendDrum(DeviceSettings.SetDrum(0,drumPattern.SelectedIndex));};
        drumRow.Children.Add(drumPattern);
        // Blue BPM stepper
        var bpmPill=new Border{Background=Brush("#3e7ce6"),CornerRadius=new CornerRadius(3),Height=22,Padding=new Thickness(7,0,3,0),Margin=new Thickness(0,0,8,0)};
        var bpmGrid=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        var bpmText=Text($"{drumBpm} BPM",10.5,FontWeights.SemiBold,Brushes.White);bpmText.VerticalAlignment=VerticalAlignment.Center;bpmText.Margin=new Thickness(0,0,5,0);bpmGrid.Children.Add(bpmText);
        var bpmArrows=new StackPanel{Orientation=Orientation.Vertical,VerticalAlignment=VerticalAlignment.Center};
        var bUp=new Button{Content="▲",FontSize=6,Padding=new Thickness(2,0,2,0),Margin=new Thickness(0),Background=Brushes.Transparent,BorderThickness=new Thickness(0),Foreground=Brushes.White};
        var bDn=new Button{Content="▼",FontSize=6,Padding=new Thickness(2,0,2,0),Margin=new Thickness(0),Background=Brushes.Transparent,BorderThickness=new Thickness(0),Foreground=Brushes.White};
        bUp.Click+=async(_,_)=>{if(live==null)return;drumBpm=Math.Min(250,drumBpm+1);bpmText.Text=$"{drumBpm} BPM";await SendDrum(DeviceSettings.SetDrum(2,drumBpm));};
        bDn.Click+=async(_,_)=>{if(live==null)return;drumBpm=Math.Max(40,drumBpm-1);bpmText.Text=$"{drumBpm} BPM";await SendDrum(DeviceSettings.SetDrum(2,drumBpm));};
        bpmArrows.Children.Add(bUp);bpmArrows.Children.Add(bDn);bpmGrid.Children.Add(bpmArrows);
        bpmPill.Child=bpmGrid;drumRow.Children.Add(bpmPill);
        drumRow.Children.Add(new TextBlock{Text="🔊",FontSize=11,Foreground=Brush("#c8d3e3"),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,5,0)});
        var drumVolVal=Text("80",10.5,FontWeights.SemiBold,Brush("#e8eef7"));drumVolVal.VerticalAlignment=VerticalAlignment.Center;drumVolVal.Margin=new Thickness(6,0,0,0);drumVolVal.Width=22;
        var drumSlider=new Slider{Minimum=0,Maximum=100,Value=80,Width=72,VerticalAlignment=VerticalAlignment.Center,IsSnapToTickEnabled=true,TickFrequency=1};
        drumSlider.ValueChanged+=(_,e)=>drumVolVal.Text=$"{(int)e.NewValue}";
        drumSlider.PreviewMouseLeftButtonUp+=async(_,_)=>{if(live!=null)await SendDrum(DeviceSettings.SetDrum(1,(int)drumSlider.Value));};
        drumRow.Children.Add(drumSlider);drumRow.Children.Add(drumVolVal);
        drumWell.Child=drumRow;
        mid.Children.Add(drumWell);
        Grid.SetColumn(mid,1);header.Children.Add(mid);

        // Right: VIEW SIZE + Language (A文) + Settings + circular blue Help (?)
        var rightTools=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center};
        var viewLabel=Text(UiText.L("VIEW SIZE","ESCALA","ESCALA"),9.5,FontWeights.SemiBold,Brush("#b5c1d4"));viewLabel.VerticalAlignment=VerticalAlignment.Center;viewLabel.Margin=new Thickness(0,0,6,0);rightTools.Children.Add(viewLabel);
        var viewDrop=new ComboBox{ItemsSource=new[]{"100%","110%","120%"},Width=66,Height=24,MinHeight=24,FontSize=10.5,Margin=new Thickness(0,0,10,0)};
        int curScale=AppPreferences.Load().ScalePercent;viewDrop.SelectedIndex=curScale==120?2:curScale==110?1:0;
        viewDrop.SelectionChanged+=(_,_)=>{double s=viewDrop.SelectedIndex==2?1.2:viewDrop.SelectedIndex==1?1.1:1.0;applyInterfaceScale?.Invoke(s);};
        rightTools.Children.Add(viewDrop);
        Button HeaderIcon(string glyph,string tip,Action click,bool blueCircle=false)
        {
            var b=new Button{Content=glyph,ToolTip=tip,Width=28,Height=28,Padding=new Thickness(0),Margin=new Thickness(3,0,0,0),FontSize=blueCircle?13:12,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White,Background=blueCircle?Brush("#3e7ce6"):Brush("#343e4f"),BorderBrush=blueCircle?Brush("#639bff"):Brush("#4d5a70")};
            if(blueCircle)
            {
                var template=new ControlTemplate(typeof(Button));
                var border=new FrameworkElementFactory(typeof(Border));
                border.SetValue(Border.CornerRadiusProperty,new CornerRadius(14));
                border.SetBinding(Border.BackgroundProperty,new System.Windows.Data.Binding("Background"){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
                border.SetBinding(Border.BorderBrushProperty,new System.Windows.Data.Binding("BorderBrush"){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
                border.SetValue(Border.BorderThicknessProperty,new Thickness(1));
                var cp=new FrameworkElementFactory(typeof(ContentPresenter));
                cp.SetValue(HorizontalAlignmentProperty,HorizontalAlignment.Center);
                cp.SetValue(VerticalAlignmentProperty,VerticalAlignment.Center);
                border.AppendChild(cp);
                template.VisualTree=border;
                b.Template=template;
            }
            b.Click+=(_,_)=>Guard(click);
            return b;
        }
        Button? langBtn=null;
        langBtn=HeaderIcon("A文",UiText.L("Language","Idioma","Idioma"),()=>{var cm=BuildLanguageMenu();cm.PlacementTarget=langBtn;cm.Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom;cm.VerticalOffset=4;cm.IsOpen=true;});
        rightTools.Children.Add(langBtn);
        rightTools.Children.Add(HeaderIcon("🔧",UiText.L("Settings","Configuración","Configurações"),()=>OpenDevicePanel(()=>new SettingsWindow())));
        rightTools.Children.Add(HeaderIcon("?",UiText.L("Help & About","Ayuda y acerca de","Ajuda e sobre"),()=>new HelpWindow{Owner=this}.ShowDialog(),true));
        Grid.SetColumn(rightTools,2);header.Children.Add(rightTools);

        // Keep SceneToolbar / EnableChain initialized for Custom firmware logic (hidden from classic bar)
        sceneToolbar.Toggle.Style=(Style)FindResource("ChainToggle");
        sceneToolbar.Execute=ExecuteToolbarScene;sceneToolbar.Failed=e=>{status.Text=e.Message;UiDialogs.Show(this,e.Message,"Scenes");};
        SetupChainControls();
        sceneToolbar.Session(catalog.IsMx42,false,null);

        var topBar=new Border{Child=header,Background=new LinearGradientBrush(Color.FromRgb(56,66,82),Color.FromRgb(42,50,62),90),BorderBrush=Brush("#191e26"),BorderThickness=new Thickness(0,0,0,1),Margin=new Thickness(0,0,0,10)};
        Grid.SetRow(topBar,1);root.Children.Add(topBar);

        // 2. Main Body: Left/Center (~78%) + Right Sidebar (~22%)
        var body=new Grid{Margin=new Thickness(12,0,12,12)};
        body.ColumnDefinitions.Add(new(){Width=new GridLength(78,GridUnitType.Star)});
        body.ColumnDefinitions.Add(new(){Width=new GridLength(10)});
        body.ColumnDefinitions.Add(new(){Width=new GridLength(22,GridUnitType.Star),MinWidth=264,MaxWidth=312});

        // Left/Center column: Top unified 4-column container (~66%) + Bottom Signal Chain (~34%)
        details.RowDefinitions.Add(new(){Height=new GridLength(66,GridUnitType.Star)});
        details.RowDefinitions.Add(new(){Height=new GridLength(34,GridUnitType.Star),MinHeight=166});

        // UNIFIED TOP CONTAINER (4 integrated sub-columns inside ONE dark recessed card)
        var unifiedWell=new Border
        {
            Background=new LinearGradientBrush(Color.FromRgb(27,33,44),Color.FromRgb(31,38,51),90),
            BorderBrush=Brush("#364052"),
            BorderThickness=new Thickness(1),
            CornerRadius=new CornerRadius(10),
            ClipToBounds=true,
            Effect=new DropShadowEffect{Color=Colors.Black,BlurRadius=10,ShadowDepth=2,Opacity=0.35}
        };
        var workspace=new Grid();
        workspace.ColumnDefinitions.Add(new(){Width=new GridLength(30,GridUnitType.Star),MinWidth=245}); // 1. Pedal/Amp Visual
        workspace.ColumnDefinitions.Add(new(){Width=new GridLength(24,GridUnitType.Star),MinWidth=165}); // 2. Effect Info
        workspace.ColumnDefinitions.Add(new(){Width=new GridLength(18,GridUnitType.Star),MinWidth=138}); // 3. Model List
        workspace.ColumnDefinitions.Add(new(){Width=new GridLength(28,GridUnitType.Star),MinWidth=215}); // 4. Patch Controls & Setting

        // Sub-col 1: Interactive Pedal/Amp Visual
        tabs.Background=Brushes.Transparent;tabs.Foreground=TextBrush;tabs.BorderThickness=new Thickness(0);
        var presenter=new FrameworkElementFactory(typeof(ContentPresenter));presenter.SetBinding(ContentPresenter.ContentProperty,new System.Windows.Data.Binding("SelectedContent"){RelativeSource=System.Windows.Data.RelativeSource.TemplatedParent});tabs.Template=new ControlTemplate(typeof(TabControl)){VisualTree=presenter};
        workspace.Children.Add(tabs);

        // Sub-col 2: Effect Info (Stylized title + subtitle + scrollable description)
        effectInfoBorder=new Border{Padding=new Thickness(10,14,10,10),Child=effectInfoHost};
        Grid.SetColumn(effectInfoBorder,1);workspace.Children.Add(effectInfoBorder);

        // Sub-col 3: Integrated Model List (darker recessed well inside the same card)
        var modelsWell=new Border{Background=Brush("#171c24"),BorderBrush=Brush("#2d3647"),BorderThickness=new Thickness(1,0,1,0),Padding=new Thickness(6,8,6,8),Child=algorithmHost};
        Grid.SetColumn(modelsWell,2);workspace.Children.Add(modelsWell);

        // Sub-col 4: Patch Controls & Patch Setting
        var presetColumn=new DockPanel{Margin=new Thickness(10,10,10,10)};
        var titleBar=new Border{Background=new LinearGradientBrush(Color.FromRgb(47,96,174),Color.FromRgb(38,77,142),90),CornerRadius=new CornerRadius(4,4,0,0),Padding=new Thickness(10,6,6,6)};
        var titleGrid=new Grid();titleGrid.ColumnDefinitions.Add(new());titleGrid.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        title.FontSize=12.5;title.FontWeight=FontWeights.SemiBold;title.Foreground=Brushes.White;title.TextWrapping=TextWrapping.NoWrap;title.TextTrimming=TextTrimming.CharacterEllipsis;title.VerticalAlignment=VerticalAlignment.Center;
        subtitle.Visibility=Visibility.Collapsed; // Position is embedded right in title
        titleGrid.Children.Add(title);
        var navBtns=new StackPanel{Orientation=Orientation.Horizontal};
        var prevBtn=new Button{Content="◀",ToolTip=UiText.L("Previous preset","Preset anterior","Preset anterior"),Width=20,Height=20,Padding=new Thickness(0),Margin=new Thickness(2,0,0,0),FontSize=8.5,Background=Brushes.Transparent,BorderThickness=new Thickness(0),Foreground=Brush("#dce8ff")};
        var nextBtn=new Button{Content="▶",ToolTip=UiText.L("Next preset","Siguiente preset","Próximo preset"),Width=20,Height=20,Padding=new Thickness(0),Margin=new Thickness(1,0,0,0),FontSize=8.5,Background=Brushes.Transparent,BorderThickness=new Thickness(0),Foreground=Brush("#dce8ff")};
        prevBtn.Click+=(_,_)=>Guard(()=>NavigatePreset(-1));
        nextBtn.Click+=(_,_)=>Guard(()=>NavigatePreset(1));
        navBtns.Children.Add(prevBtn);navBtns.Children.Add(nextBtn);
        Grid.SetColumn(navBtns,1);titleGrid.Children.Add(navBtns);
        titleBar.Child=titleGrid;
        var summaryBody=new Border{Padding=new Thickness(10,10,10,8),Background=Brush("#232a36"),CornerRadius=new CornerRadius(0,0,4,4),Child=presetSummary};
        var infoStack=new StackPanel();infoStack.Children.Add(titleBar);infoStack.Children.Add(summaryBody);
        var infoCard=new Border{Child=infoStack,BorderBrush=Brush("#364052"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(5),Margin=new Thickness(0,0,0,8),ClipToBounds=true};
        DockPanel.SetDock(infoCard,Dock.Top);presetColumn.Children.Add(infoCard);

        var patch=new StackPanel();
        var patchHeader=new Border{Background=Brush("#2b3342"),BorderBrush=Brush("#3a4559"),BorderThickness=new Thickness(0,0,0,1),Padding=new Thickness(10,5,6,5)};
        var patchHeaderGrid=new Grid();patchHeaderGrid.ColumnDefinitions.Add(new());patchHeaderGrid.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        var patchTitle=Text(UiText.L("Patch Setting","Ajustes del preset","Config. do Preset"),11.5,FontWeights.SemiBold,TextBrush);patchTitle.VerticalAlignment=VerticalAlignment.Center;patchHeaderGrid.Children.Add(patchTitle);
        var patchButton=Button("⚙",OpenPatchSettings);patchButton.Margin=new Thickness(0);patchButton.Padding=new Thickness(6,1,6,1);patchButton.FontSize=12;patchButton.Background=Brushes.Transparent;patchButton.BorderThickness=new Thickness(0);patchButton.ToolTip=UiText.L("Patch Setting","Ajustes del preset","Config. do Preset");Grid.SetColumn(patchButton,1);patchHeaderGrid.Children.Add(patchButton);
        patchHeader.Child=patchHeaderGrid;patch.Children.Add(patchHeader);
        var patchBody=new Border{Padding=new Thickness(10,8,10,8),Child=patchOverview};patch.Children.Add(patchBody);
        var patchCard=new Border{Child=patch,Background=Brush("#202631"),BorderBrush=Brush("#364052"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(5),ClipToBounds=true};
        presetColumn.Children.Add(patchCard);
        Grid.SetColumn(presetColumn,3);workspace.Children.Add(presetColumn);

        unifiedWell.Child=workspace;
        details.Children.Add(unifiedWell);

        // Bottom Row: Signal Chain Rack with continuous horizontal audio line
        var chainGrid=new Grid{VerticalAlignment=VerticalAlignment.Center};
        chainSignalLine=new Border{Height=2,Background=Brush("#4d596d"),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(18,-10,18,0)};
        chainGrid.Children.Add(chainSignalLine);
        var chainHost=new ScrollViewer{Content=chain,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled};
        chain.HorizontalAlignment=HorizontalAlignment.Center;
        chainGrid.Children.Add(chainHost);
        var chainContents=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        chainContents.Children.Add(chainOptions);
        chainContents.Children.Add(chainGrid);
        var chainCard=new Border{Child=chainContents,Padding=new Thickness(8,6,8,6),Background=Brush("Transparent"),Margin=new Thickness(0,6,0,0),VerticalAlignment=VerticalAlignment.Stretch};
        Grid.SetRow(chainCard,1);details.Children.Add(chainCard);body.Children.Add(details);
        chainHost.SizeChanged+=(_,e)=>ResizeChain(e.NewSize.Width);

        // Right Sidebar (~22% width, full height)
        var sidebar=new Border{Child=BuildWorkspaceSidebar(),Background=Brush("#262d38"),BorderBrush=Brush("#364052"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(8),ClipToBounds=true};
        Grid.SetColumn(sidebar,2);body.Children.Add(sidebar);
        Grid.SetRow(body,2);root.Children.Add(body);

        // Compact real status strip so save confirmations, backups and MIDI errors are always visible
        status.Foreground=Muted;status.FontSize=10.5;status.TextTrimming=TextTrimming.CharacterEllipsis;
        var statusBar=new Border{Background=Brush("#1d222b"),BorderBrush=Brush("#2d3544"),BorderThickness=new Thickness(0,1,0,0),Padding=new Thickness(14,3,14,3),Child=status};
        Grid.SetRow(statusBar,3);root.Children.Add(statusBar);
        UpdateModernConnection();
        return root;
    }
    void UpdateModernConnection()
    {
        bool online=live!=null;
        connectionBadge.Text=(online?"● USB":"○ Offline")+" · "+(catalog.IsMx42?"Custom":"Stock");
        connectionBadge.Foreground=online?Brush("#38d39f"):Muted;
        connectionBadge.ToolTip=catalog.ProfileStatus;
        if(drumControlWell!=null)
        {
            drumControlWell.IsEnabled=online;
            drumControlWell.Opacity=online?1.0:0.55;
            drumControlWell.ToolTip=online
                ?UiText.L("GP-200 Drum controls","Controles de ritmo GP-200","Controles de bateria GP-200")
                :UiText.L("Connect GP-200 to control Drums","Conecta la GP-200 para controlar los ritmos","Conecte a GP-200 para controlar a bateria");
        }
        UpdateChainInteraction();
    }
    void ResizeChain(double width)
    {
        foreach(var ribbon in chain.Children.OfType<ParallelChainRibbon>())ribbon.Resize(width);
        // Subtract all 12 gaps (16px each) + slight margin so all 11 pedals fit with NO scrollbar
        double blockWidth=Math.Max(58,Math.Floor((width-12*16-14)/11));
        foreach(var block in chain.Children.OfType<StackPanel>())
        {
            if(!block.Children.OfType<ComboBox>().Any())continue;
            foreach(var selector in block.Children.OfType<ComboBox>())selector.Width=blockWidth;
            foreach(var button in block.Children.OfType<Button>())
            {
                button.Width=blockWidth;
                if(button.Content is StackPanel content)
                    foreach(var icon in content.Children.OfType<Image>())icon.Width=Math.Max(32,blockWidth-8);
            }
        }
    }
    void ScrollActivePresetToTop()
    {
        var entry=current;
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,new Action(()=>
        {
            if(entry==null||current!=entry||!library.Items.Contains(entry))return;
            library.ScrollIntoView(entry);library.UpdateLayout();
            ScrollViewer? FindScroll(DependencyObject node)
            {
                if(node is ScrollViewer scroll)return scroll;
                for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)
                    if(FindScroll(VisualTreeHelper.GetChild(node,i)) is ScrollViewer found)return found;
                return null;
            }
            var viewer=FindScroll(library);if(viewer==null)return;
            if(viewer.CanContentScroll)viewer.ScrollToVerticalOffset(library.Items.IndexOf(entry));
            else if(library.ItemContainerGenerator.ContainerFromItem(entry) is FrameworkElement item)
                viewer.ScrollToVerticalOffset(viewer.VerticalOffset+item.TranslatePoint(new Point(),viewer).Y);
        }));
    }
    void InstallModernStyles()
    {
        StyleDialog(this);
    }
    internal static void StyleDialog(Window window)
    {
        window.Background=BackgroundBrush;window.Foreground=TextBrush;window.FontFamily=new FontFamily("Segoe UI");
        var styles=(ResourceDictionary)XamlReader.Parse(ModernStyles);foreach(object key in styles.Keys)window.Resources[key]=styles[key];
        if(window is not EditorWindow)CompactDialogStyles(window);
    }
    internal static ContextMenu DarkContextMenu(Window owner)
    {
        var menu=new ContextMenu();foreach(object key in owner.Resources.Keys)menu.Resources[key]=owner.Resources[key];return menu;
    }
    const string ModernStyles="""
<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
<SolidColorBrush x:Key="{x:Static SystemColors.WindowBrushKey}" Color="#29313e"/>
<SolidColorBrush x:Key="{x:Static SystemColors.WindowTextBrushKey}" Color="#e8eef7"/>
<SolidColorBrush x:Key="{x:Static SystemColors.ControlBrushKey}" Color="#343e4f"/>
<SolidColorBrush x:Key="{x:Static SystemColors.ControlTextBrushKey}" Color="#e8eef7"/>
<SolidColorBrush x:Key="{x:Static SystemColors.MenuBrushKey}" Color="#232a36"/>
<SolidColorBrush x:Key="{x:Static SystemColors.MenuTextBrushKey}" Color="#e8eef7"/>
<SolidColorBrush x:Key="{x:Static SystemColors.GrayTextBrushKey}" Color="#98a4b8"/>
<SolidColorBrush x:Key="{x:Static SystemColors.HighlightBrushKey}" Color="#3e7ce6"/>
<SolidColorBrush x:Key="{x:Static SystemColors.HighlightTextBrushKey}" Color="#FFFFFF"/>
<Style TargetType="ScrollBar">
  <Setter Property="Background" Value="#181e27"/>
  <Setter Property="Width" Value="8"/>
  <Setter Property="MinWidth" Value="8"/>
  <Setter Property="Template">
    <Setter.Value>
      <ControlTemplate TargetType="ScrollBar">
        <Grid Background="{TemplateBinding Background}">
          <Track x:Name="PART_Track" IsDirectionReversed="True">
            <Track.Thumb>
              <Thumb>
                <Thumb.Template>
                  <ControlTemplate TargetType="Thumb">
                    <Border Background="#4a576d" CornerRadius="4" Margin="1.5,1"/>
                  </ControlTemplate>
                </Thumb.Template>
              </Thumb>
            </Track.Thumb>
          </Track>
        </Grid>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
  <Style.Triggers>
    <Trigger Property="Orientation" Value="Horizontal">
      <Setter Property="Width" Value="Auto"/>
      <Setter Property="MinWidth" Value="0"/>
      <Setter Property="Height" Value="8"/>
      <Setter Property="MinHeight" Value="8"/>
      <Setter Property="Template">
        <Setter.Value>
          <ControlTemplate TargetType="ScrollBar">
            <Grid Background="{TemplateBinding Background}">
              <Track x:Name="PART_Track" IsDirectionReversed="False">
                <Track.Thumb>
                  <Thumb>
                    <Thumb.Template>
                      <ControlTemplate TargetType="Thumb">
                        <Border Background="#4a576d" CornerRadius="4" Margin="1,1.5"/>
                      </ControlTemplate>
                    </Thumb.Template>
                  </Thumb>
                </Track.Thumb>
              </Track>
            </Grid>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Trigger>
  </Style.Triggers>
</Style>
<Style TargetType="ListBox"><Setter Property="Background" Value="#1b212c"/><Setter Property="Foreground" Value="#e8eef7"/><Setter Property="BorderBrush" Value="#364052"/><Setter Property="BorderThickness" Value="1"/><Setter Property="ScrollViewer.VerticalScrollBarVisibility" Value="Auto"/><Setter Property="ScrollViewer.HorizontalScrollBarVisibility" Value="Disabled"/><Setter Property="ScrollViewer.CanContentScroll" Value="True"/><Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ListBox"><Border Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="{TemplateBinding BorderThickness}"><ScrollViewer Focusable="False" Padding="{TemplateBinding Padding}"><ItemsPresenter/></ScrollViewer></Border></ControlTemplate></Setter.Value></Setter></Style>
<Style TargetType="Button"><Setter Property="Background" Value="#343e4f"/><Setter Property="Foreground" Value="#e8eef7"/><Setter Property="Padding" Value="10,5"/><Setter Property="Margin" Value="0,0,5,0"/><Setter Property="Cursor" Value="Hand"/><Setter Property="FontSize" Value="11"/><Setter Property="Template"><Setter.Value><ControlTemplate TargetType="Button"><Border x:Name="b" CornerRadius="4" BorderThickness="1" BorderBrush="#49566b" Background="{TemplateBinding Background}" Padding="{TemplateBinding Padding}"><ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center"/></Border><ControlTemplate.Triggers><Trigger Property="IsMouseOver" Value="True"><Setter TargetName="b" Property="Background" Value="#424e63"/><Setter TargetName="b" Property="BorderBrush" Value="#639bff"/></Trigger><Trigger Property="IsPressed" Value="True"><Setter TargetName="b" Property="Background" Value="#3e7ce6"/><Setter TargetName="b" Property="BorderBrush" Value="#75a8ff"/></Trigger><Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value="0.4"/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style TargetType="TextBox"><Setter Property="Foreground" Value="#e8eef7"/><Setter Property="Background" Value="#171c24"/><Setter Property="CaretBrush" Value="#639bff"/><Setter Property="SelectionBrush" Value="#3e7ce6"/><Setter Property="BorderBrush" Value="#364052"/><Setter Property="BorderThickness" Value="1"/><Setter Property="Padding" Value="7,4"/><Setter Property="FontSize" Value="11"/><Setter Property="Template"><Setter.Value><ControlTemplate TargetType="TextBox"><Border x:Name="b" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="{TemplateBinding BorderThickness}" CornerRadius="3" Padding="{TemplateBinding Padding}"><ScrollViewer x:Name="PART_ContentHost"/></Border><ControlTemplate.Triggers><Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="b" Property="BorderBrush" Value="#4a88f5"/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style TargetType="ComboBox"><Setter Property="Foreground" Value="#e8eef7"/><Setter Property="Background" Value="#2e3746"/><Setter Property="FontSize" Value="10.5"/><Setter Property="Padding" Value="6,3"/><Setter Property="MinHeight" Value="24"/><Setter Property="ScrollViewer.HorizontalScrollBarVisibility" Value="Disabled"/><Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ComboBox"><Grid><ToggleButton Focusable="False" IsChecked="{Binding IsDropDownOpen, RelativeSource={RelativeSource TemplatedParent}, Mode=TwoWay}"><ToggleButton.Template><ControlTemplate TargetType="ToggleButton"><Border Background="#2e3746" BorderBrush="#465368" BorderThickness="1" CornerRadius="3"/></ControlTemplate></ToggleButton.Template></ToggleButton><Grid IsHitTestVisible="False" Margin="6,2"><Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition Width="10"/></Grid.ColumnDefinitions><ContentPresenter Content="{TemplateBinding SelectionBoxItem}" ContentTemplate="{TemplateBinding SelectionBoxItemTemplate}" ContentTemplateSelector="{TemplateBinding ItemTemplateSelector}" ContentStringFormat="{TemplateBinding SelectionBoxItemStringFormat}" VerticalAlignment="Center"/><TextBlock Grid.Column="1" Text="▾" FontSize="8.5" Foreground="#b5c3d6" VerticalAlignment="Center"/></Grid><Popup x:Name="PART_Popup" IsOpen="{TemplateBinding IsDropDownOpen}" Placement="Bottom" AllowsTransparency="True" Focusable="False"><Border Background="#232a36" BorderBrush="#4d5c73" BorderThickness="1" CornerRadius="4" MinWidth="{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}" MaxHeight="300"><ScrollViewer><ItemsPresenter/></ScrollViewer></Border></Popup></Grid><ControlTemplate.Triggers><Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value="0.4"/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style TargetType="ComboBoxItem"><Setter Property="Foreground" Value="#e8eef7"/><Setter Property="Padding" Value="7,4"/><Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ComboBoxItem"><Border x:Name="b" Background="Transparent" CornerRadius="2" Padding="{TemplateBinding Padding}"><ContentPresenter/></Border><ControlTemplate.Triggers><Trigger Property="IsHighlighted" Value="True"><Setter TargetName="b" Property="Background" Value="#3e7ce6"/></Trigger><Trigger Property="IsSelected" Value="True"><Setter TargetName="b" Property="Background" Value="#3269c7"/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style TargetType="ListBoxItem"><Setter Property="Foreground" Value="#dce5f2"/><Setter Property="Padding" Value="6,4"/><Setter Property="Margin" Value="0,1"/><Setter Property="HorizontalContentAlignment" Value="Stretch"/><Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ListBoxItem"><Border x:Name="b" Background="Transparent" CornerRadius="3" BorderThickness="0" Padding="{TemplateBinding Padding}"><ContentPresenter/></Border><ControlTemplate.Triggers><Trigger Property="IsMouseOver" Value="True"><Setter TargetName="b" Property="Background" Value="#2d3748"/></Trigger><Trigger Property="IsSelected" Value="True"><Setter TargetName="b" Property="Background" Value="#3e7ce6"/><Setter Property="Foreground" Value="#FFFFFF"/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style x:Key="ChainToggle" TargetType="CheckBox"><Setter Property="Foreground" Value="#c8d3e3"/><Setter Property="FontSize" Value="10"/><Setter Property="Cursor" Value="Hand"/><Setter Property="Template"><Setter.Value><ControlTemplate TargetType="CheckBox"><StackPanel Orientation="Horizontal"><Border x:Name="b" Width="28" Height="15" CornerRadius="7" Background="#434b59"><Ellipse x:Name="dot" Width="9" Height="9" Margin="3" HorizontalAlignment="Left" Fill="#c8d2de"/></Border><ContentPresenter Margin="5,0,0,0" VerticalAlignment="Center"/></StackPanel><ControlTemplate.Triggers><Trigger Property="IsChecked" Value="True"><Setter TargetName="b" Property="Background" Value="#4a80e8"/><Setter TargetName="dot" Property="HorizontalAlignment" Value="Right"/><Setter TargetName="dot" Property="Fill" Value="#FFFFFF"/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style x:Key="ChainTabToggle" TargetType="CheckBox"><Setter Property="Foreground" Value="#cfd8e6"/><Setter Property="FontSize" Value="10"/><Setter Property="FontWeight" Value="SemiBold"/><Setter Property="Cursor" Value="Hand"/><Setter Property="Template"><Setter.Value><ControlTemplate TargetType="CheckBox"><Border x:Name="pill" MinWidth="46" Height="18" CornerRadius="3" Background="#434b59" BorderBrush="#556173" BorderThickness="1" Padding="6,0" HorizontalAlignment="Center"><ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center"/></Border><ControlTemplate.Triggers><Trigger Property="IsChecked" Value="True"><Setter TargetName="pill" Property="Background" Value="#4a80e8"/><Setter TargetName="pill" Property="BorderBrush" Value="#6ea0ff"/><Setter Property="Foreground" Value="#FFFFFF"/></Trigger><Trigger Property="IsMouseOver" Value="True"><Setter TargetName="pill" Property="BorderBrush" Value="#91b7ff"/></Trigger><Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value="0.45"/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style TargetType="Slider"><Setter Property="MinHeight" Value="18"/><Setter Property="Template"><Setter.Value><ControlTemplate TargetType="Slider"><Grid Background="Transparent" MinHeight="18"><Track x:Name="PART_Track" Minimum="{TemplateBinding Minimum}" Maximum="{TemplateBinding Maximum}" Value="{TemplateBinding Value}" IsDirectionReversed="{TemplateBinding IsDirectionReversed}"><Track.DecreaseRepeatButton><RepeatButton Command="Slider.DecreaseLarge"><RepeatButton.Template><ControlTemplate TargetType="RepeatButton"><Border Background="#4a88f5" Height="4" CornerRadius="2"/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.DecreaseRepeatButton><Track.Thumb><Thumb Width="10" Height="14"><Thumb.Template><ControlTemplate TargetType="Thumb"><Border Background="#dce6f5" BorderBrush="#556680" BorderThickness="1" CornerRadius="4"/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb><Track.IncreaseRepeatButton><RepeatButton Command="Slider.IncreaseLarge"><RepeatButton.Template><ControlTemplate TargetType="RepeatButton"><Border Background="#161b24" BorderBrush="#364052" BorderThickness="0.5" Height="4" CornerRadius="2"/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.IncreaseRepeatButton></Track></Grid></ControlTemplate></Setter.Value></Setter></Style>
<Style TargetType="ContextMenu">
  <Setter Property="Background" Value="#232a36"/>
  <Setter Property="Foreground" Value="#e8eef7"/>
  <Setter Property="BorderBrush" Value="#49566b"/>
  <Setter Property="BorderThickness" Value="1"/>
  <Setter Property="Padding" Value="3"/>
  <Setter Property="Template">
    <Setter.Value>
      <ControlTemplate TargetType="ContextMenu">
        <Border Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="{TemplateBinding BorderThickness}" CornerRadius="5" Padding="{TemplateBinding Padding}">
          <StackPanel IsItemsHost="True" KeyboardNavigation.DirectionalNavigation="Cycle"/>
        </Border>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>
<Style TargetType="MenuItem"><Setter Property="Foreground" Value="#e8eef7"/><Setter Property="Background" Value="Transparent"/><Setter Property="Padding" Value="8,6"/><Setter Property="Template"><Setter.Value><ControlTemplate TargetType="MenuItem"><Border x:Name="item" Background="{TemplateBinding Background}" CornerRadius="3" Padding="{TemplateBinding Padding}"><Grid><Grid.ColumnDefinitions><ColumnDefinition Width="18"/><ColumnDefinition Width="*"/><ColumnDefinition Width="18"/></Grid.ColumnDefinitions><TextBlock x:Name="check" Text="✓" Visibility="Collapsed" Foreground="#639bff"/><ContentPresenter Grid.Column="1" ContentSource="Header" RecognizesAccessKey="True" VerticalAlignment="Center" Margin="2,0,12,0"/><TextBlock x:Name="arrow" Grid.Column="2" Text="›" Visibility="Collapsed" Foreground="#b7c8d8"/><Popup x:Name="PART_Popup" IsOpen="{Binding IsSubmenuOpen, RelativeSource={RelativeSource TemplatedParent}}" Placement="Right" AllowsTransparency="True" Focusable="False" PopupAnimation="None"><Border Background="#232a36" BorderBrush="#49566b" BorderThickness="1" CornerRadius="4" Padding="3"><ScrollViewer MaxHeight="600" VerticalScrollBarVisibility="Auto" HorizontalScrollBarVisibility="Disabled"><ItemsPresenter KeyboardNavigation.DirectionalNavigation="Cycle"/></ScrollViewer></Border></Popup></Grid></Border><ControlTemplate.Triggers><Trigger Property="HasItems" Value="True"><Setter TargetName="arrow" Property="Visibility" Value="Visible"/></Trigger><Trigger Property="IsHighlighted" Value="True"><Setter TargetName="item" Property="Background" Value="#3e7ce6"/></Trigger><Trigger Property="IsSubmenuOpen" Value="True"><Setter TargetName="item" Property="Background" Value="#3e7ce6"/></Trigger><Trigger Property="IsChecked" Value="True"><Setter TargetName="check" Property="Visibility" Value="Visible"/></Trigger><Trigger Property="IsEnabled" Value="False"><Setter Property="Foreground" Value="#98a4b8"/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style TargetType="Separator"><Setter Property="Template"><Setter.Value><ControlTemplate TargetType="Separator"><Border Background="#3b4658" Height="1" Margin="6,4"/></ControlTemplate></Setter.Value></Setter></Style>
<Style TargetType="TabControl"><Setter Property="Background" Value="Transparent"/><Setter Property="Foreground" Value="#e8eef7"/><Setter Property="BorderThickness" Value="0"/></Style>
<Style TargetType="TabItem"><Setter Property="Foreground" Value="#a8bbcd"/><Setter Property="Padding" Value="13,10"/><Setter Property="Margin" Value="3,2"/><Setter Property="MinWidth" Value="125"/><Setter Property="FontSize" Value="12"/><Setter Property="Template"><Setter.Value><ControlTemplate TargetType="TabItem"><Border x:Name="b" Background="#232a36" CornerRadius="4" Padding="{TemplateBinding Padding}"><ContentPresenter ContentSource="Header"/></Border><ControlTemplate.Triggers><Trigger Property="IsSelected" Value="True"><Setter TargetName="b" Property="Background" Value="#3e7ce6"/><Setter Property="Foreground" Value="#FFFFFF"/></Trigger><Trigger Property="IsMouseOver" Value="True"><Setter TargetName="b" Property="Background" Value="#344054"/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style TargetType="DataGrid">
  <Setter Property="Background" Value="#181c23"/>
  <Setter Property="Foreground" Value="#e6ebf2"/>
  <Setter Property="BorderBrush" Value="#353c49"/>
  <Setter Property="BorderThickness" Value="1"/>
  <Setter Property="RowBackground" Value="#1c212a"/>
  <Setter Property="AlternatingRowBackground" Value="#212732"/>
  <Setter Property="HorizontalGridLinesBrush" Value="#2b323f"/>
  <Setter Property="VerticalGridLinesBrush" Value="#2b323f"/>
  <Setter Property="HeadersVisibility" Value="Column"/>
  <Setter Property="GridLinesVisibility" Value="Horizontal"/>
  <Setter Property="FontSize" Value="11.5"/>
</Style>
<Style TargetType="DataGridColumnHeader">
  <Setter Property="Background" Value="#2b3342"/>
  <Setter Property="Foreground" Value="#e6ebf2"/>
  <Setter Property="FontWeight" Value="SemiBold"/>
  <Setter Property="FontSize" Value="11.5"/>
  <Setter Property="Padding" Value="8,6"/>
  <Setter Property="BorderBrush" Value="#3d4758"/>
  <Setter Property="BorderThickness" Value="0,0,1,1"/>
  <Setter Property="HorizontalContentAlignment" Value="Left"/>
</Style>
<Style TargetType="DataGridCell">
  <Setter Property="Padding" Value="8,5"/>
  <Setter Property="BorderThickness" Value="0"/>
  <Setter Property="Foreground" Value="#d8e0ec"/>
  <Setter Property="Template">
    <Setter.Value>
      <ControlTemplate TargetType="DataGridCell">
        <Border Background="{TemplateBinding Background}" Padding="{TemplateBinding Padding}">
          <ContentPresenter VerticalAlignment="Center"/>
        </Border>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
  <Style.Triggers>
    <Trigger Property="IsSelected" Value="True">
      <Setter Property="Background" Value="#3e7ce6"/>
      <Setter Property="Foreground" Value="#FFFFFF"/>
    </Trigger>
  </Style.Triggers>
</Style>
<Style TargetType="DataGridRow">
  <Style.Triggers>
    <Trigger Property="IsMouseOver" Value="True">
      <Setter Property="Background" Value="#2d3646"/>
    </Trigger>
    <Trigger Property="IsSelected" Value="True">
      <Setter Property="Background" Value="#3e7ce6"/>
      <Setter Property="Foreground" Value="#FFFFFF"/>
    </Trigger>
  </Style.Triggers>
</Style>
</ResourceDictionary>
""";
}
