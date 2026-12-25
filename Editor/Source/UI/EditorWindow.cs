using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace Gp200.Replica;

public sealed class LibraryEntry:System.ComponentModel.INotifyPropertyChanged
{
    public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
    string displayLabel="";
    public string DisplayLabel=>displayLabel;
    internal void RefreshDisplayLabel(){string next=ToString();if(next==displayLabel)return;displayLabel=next;PropertyChanged?.Invoke(this,new(nameof(DisplayLabel)));}
    public required string Path {get;init;}
    public required byte[] Original {get;set;}
    public required PresetDocument Document {get;set;}
    internal LocalSceneFile? SceneFile {get;init;}
    internal Catalog? PresetCatalog {get;init;}
    public byte[]? EditingBaseline {get;set;}
    public Stack<byte[]> Undo {get;}=new();
    public Stack<byte[]> Redo {get;}=new();
    internal bool AcceptStoredSnapshot(PresetDocument stored,Catalog catalog)
    {
        if(LoopDraft.HasValue||PanDirty||ScenesDirty||DeviceSlot!=stored.Index||!PresetComparison.EquivalentFunctional(Document,stored,catalog))return false;
        Original=stored.ToBytes();EditingBaseline=stored.ToBytes();return true;
    }
    public bool DeviceSnapshot {get;init;}
    public int? DeviceSlot {get;init;}
    public bool ScenesDirty {get;private set;}
    public void MarkSceneCaptured()=>ScenesDirty=true;
    internal (uint Original,uint Desired)? LoopDraft {get;private set;}
    internal uint DisplayLoopWord=>LoopDraft?.Desired??Document.RoutingWord(1);
    internal void StageEndpoint(uint desired){
        uint original=LoopDraft?.Original??Document.RoutingWord(1);
        LoopDraft=desired==original?null:(original,desired);
    }
    internal PresetDocument WorkingCopy(){
        var copy=new PresetDocument(Document.ToBytes());
        if(LoopDraft is {} draft)copy.SetRoutingWord(1,draft.Desired);
        return copy;
    }
    internal bool PanDirty {get;set;}
    public void ConfirmSceneStore(){ScenesDirty=false;PanDirty=false;LoopDraft=null;}
    public void DiscardSceneChanges(){ScenesDirty=false;PanDirty=false;LoopDraft=null;}
    public bool Dirty=>LoopDraft.HasValue||PanDirty||ScenesDirty||PresetDirty;
    bool PresetDirty=>Undo.Count==0&&Document.ToBytes().AsSpan().SequenceEqual(DeviceSlot.HasValue?EditingBaseline??Original:Original)?false:DeviceSlot.HasValue?
        !PresetComparison.EquivalentStoredSettings(Document,new PresetDocument(EditingBaseline??Original),SharedCatalog)||Undo.Count>0&&!PresetComparison.EquivalentFunctional(Document,new PresetDocument(EditingBaseline??Original),SharedCatalog):
        !Document.ToBytes().SequenceEqual(Original);
    static Catalog SharedCatalog=>CatalogRuntime.Current;
    public string LibraryName=>DeviceSlot.HasValue?new PresetDocument(Original).Name:Document.Name;
    public string PositionLabel=>BankService.Position(DeviceSlot??Document.Index);
    public string StyleLabel=>EffectDescriptions.StyleName(Document.PatchStyle);
    public string ShortName=>LibraryName+(Dirty?" •":"");
    public override string ToString()=>$"{BankService.Position(DeviceSlot??Document.Index)}   {LibraryName}{(Dirty?DeviceSlot.HasValue?UiText.T("  • en edición"):"  •":"")}";
}

public sealed partial class EditorWindow:Window
{
    static readonly Brush BackgroundBrush=Brush("#29313e"),PanelBrush=Brush("#1f2633"),TextBrush=Brush("#e8eef7"),Muted=Brush("#98a4b8"),Accent=Brush("#3e7ce6");
    Catalog catalog=>current?.SceneFile?.Catalog??current?.PresetCatalog??CatalogRuntime.Current;
    readonly List<LibraryEntry> entries=[];
    readonly ListBox library=new();
    readonly TextBox search=new();
    readonly TextBlock title=new(),subtitle=new(),status=new();
    readonly StackPanel chain=new(){Orientation=Orientation.Horizontal};
    readonly StackPanel parameterPanel=new();
    readonly TabControl tabs=new();
    readonly Grid details=new();
    readonly ContentControl presetSummary=new();
    readonly TextBox name=new(),volume=new(),tempo=new();
    LibraryEntry? current;
    int selectedModule=0;
    bool updating;
    LiveEditing? live;
    LibraryEntry? liveEntry;
    bool liveBusy;
    readonly LiveEditCoordinator liveEdits=new();
    PresetDocument? pendingLive {get=>liveEdits.Pending;set=>liveEdits.Pending=value;}
    PresetDocument? desiredLive {get=>liveEdits.Desired;set=>liveEdits.Desired=value;}
    bool livePump=>liveEdits.Running;
    bool polling;
    DateTime nextStoredCheck;
    readonly DevicePollSchedule devicePollSchedule=new();
    bool sliderGesture;
    bool chainGesture;
    bool renderQueued;
    readonly System.Windows.Threading.DispatcherTimer refreshTimer=new(){Interval=TimeSpan.FromMilliseconds(150)};
    readonly Button liveButton=new(){Content=UiText.T("Conectar · edición en vivo")};

    bool autoConnect;
    bool devicePanelOpen;
    DateTime nextConnect;
    public EditorWindow(string[] paths,bool autoConnect=true)
    {
        this.autoConnect=autoConnect;
        Loaded+=async(_,_)=>{if(AppPreferences.ProfileSelectionRequired){status.Text=AppPreferences.LoadWarning??"Select device profile.";UiDialogs.Show(this,status.Text,"Device profile");}else await TryAutoConnect();};
        Title="GP-200";Width=1380;Height=820;MinWidth=1080;MinHeight=680;
        WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.CanResize;
        System.Windows.Shell.WindowChrome.SetWindowChrome(this,new System.Windows.Shell.WindowChrome{CaptionHeight=0,ResizeBorderThickness=new Thickness(6),GlassFrameThickness=new Thickness(0),CornerRadius=new CornerRadius(0)});
        Background=BackgroundBrush;Foreground=TextBrush;FontFamily=new FontFamily("Segoe UI");FontSize=14;
        Resources.Add(typeof(Button),ButtonStyle());
        Resources.Add(typeof(TextBox),InputStyle());
        Resources.Add(typeof(ComboBox),ComboStyle());
        Resources.Add(typeof(TabItem),TabStyle());
        var root=BuildModernShell();
        Content=root;
        void ApplyMaximizePadding()
        {
            if(WindowState==WindowState.Maximized)
            {
                root.Margin=new Thickness(7,7,7,7);
                MaxHeight=SystemParameters.WorkArea.Height+14;
                MaxWidth=SystemParameters.WorkArea.Width+14;
            }
            else
            {
                root.Margin=new Thickness(0);
                MaxHeight=double.PositiveInfinity;
                MaxWidth=double.PositiveInfinity;
            }
        }
        StateChanged+=(_,_)=>ApplyMaximizePadding();
        ApplyMaximizePadding();
        void ApplyScale(double scale){root.LayoutTransform=new ScaleTransform(scale,scale);Width=Math.Min(1380*scale,SystemParameters.WorkArea.Width);Height=Math.Min(820*scale,SystemParameters.WorkArea.Height);}
        applyInterfaceScale=ApplyScale;
        ApplyScale(AppPreferences.Load().ScalePercent/100.0);
        refreshTimer.Tick+=async(_,_)=>{if(live==null)await TryAutoConnect();else await PollDevice();UpdateModernConnection();await RefreshSceneToolbar();if(renderQueued&&!sliderGesture&&!liveBusy&&!livePump)Render();};refreshTimer.Start();Closed+=(_,_)=>refreshTimer.Stop();
        Closing+=(_,eventArgs)=>{if(liveBusy||loadingLibrary){eventArgs.Cancel=true;return;}if(entries.Any(e=>e.Dirty)&&UiDialogs.Show(this,UiText.T("Hay cambios locales sin exportar. ¿Cerrar?"),UiText.T("Cambios locales"),MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)eventArgs.Cancel=true;};
        foreach(string path in paths)Load(path);
        if(entries.Count==0)foreach(var sample in DemoMockBank.Create(CatalogRuntime.Current))entries.Add(sample);
        RefreshLibrary();if(entries.Count>0){library.SelectedItem=entries[0];current=entries[0];Render();status.Text="DEMO MODE (screenshots only) · Not connected to a real GP-200.";}else RenderEmpty();
    }
    static Brush Brush(string color)=>(Brush)new BrushConverter().ConvertFromString(color)!;
    static TextBlock Text(string value,double size=14,FontWeight? weight=null,Brush? brush=null)=>new(){Text=value,FontSize=size,FontWeight=weight??FontWeights.Normal,Foreground=brush??TextBrush,TextWrapping=TextWrapping.Wrap};
    static Style ButtonStyle()
    {
        var style=new Style(typeof(Button));style.Setters.Add(new Setter(Control.BackgroundProperty,Brush("#273647")));style.Setters.Add(new Setter(Control.ForegroundProperty,TextBrush));style.Setters.Add(new Setter(Control.BorderThicknessProperty,new Thickness(0)));style.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(15,10,15,10)));style.Setters.Add(new Setter(FrameworkElement.MarginProperty,new Thickness(0,0,8,0)));style.Setters.Add(new Setter(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Left));style.Setters.Add(new Setter(Control.CursorProperty,System.Windows.Input.Cursors.Hand));return style;
    }
    static Style InputStyle()
    {
        var style=new Style(typeof(TextBox));style.Setters.Add(new Setter(Control.BackgroundProperty,BackgroundBrush));style.Setters.Add(new Setter(Control.ForegroundProperty,TextBrush));style.Setters.Add(new Setter(Control.BorderBrushProperty,Brush("#354456")));style.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(9,7,9,7)));style.Setters.Add(new Setter(Control.FontSizeProperty,14d));return style;
    }
    static Style ComboStyle()
    {
        var style=new Style(typeof(ComboBox));style.Setters.Add(new Setter(Control.ForegroundProperty,Brushes.Black));style.Setters.Add(new Setter(Control.FontSizeProperty,14d));style.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(8,5,8,5)));return style;
    }
    static Style TabStyle()
    {
        var style=new Style(typeof(TabItem));
        style.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(18,12,18,12)));
        style.Setters.Add(new Setter(Control.ForegroundProperty,Muted));
        style.Setters.Add(new Setter(Control.BackgroundProperty,BackgroundBrush));
        var border=new FrameworkElementFactory(typeof(Border));
        border.SetBinding(Border.BackgroundProperty,new System.Windows.Data.Binding("Background"){RelativeSource=System.Windows.Data.RelativeSource.TemplatedParent});
        border.SetBinding(Border.PaddingProperty,new System.Windows.Data.Binding("Padding"){RelativeSource=System.Windows.Data.RelativeSource.TemplatedParent});
        var presenter=new FrameworkElementFactory(typeof(ContentPresenter));presenter.SetValue(ContentPresenter.ContentSourceProperty,"Header");border.AppendChild(presenter);
        style.Setters.Add(new Setter(Control.TemplateProperty,new ControlTemplate(typeof(TabItem)){VisualTree=border}));
        var selected=new Trigger{Property=TabItem.IsSelectedProperty,Value=true};selected.Setters.Add(new Setter(Control.BackgroundProperty,PanelBrush));selected.Setters.Add(new Setter(Control.ForegroundProperty,Accent));style.Triggers.Add(selected);return style;
    }
    Button Button(string label,Action action)
    {
        var button=new Button{Content=label};button.Click+=(_,_)=>Guard(action);return button;
    }
    void Guard(Action action)
    {
        try{action();}catch(Exception error){status.Text=error.Message;UiDialogs.Show(this,error.Message,UiText.T("GP200 Replica"),MessageBoxButton.OK,MessageBoxImage.Warning);}
    }
    void Open()
    {
        var dialog=new OpenFileDialog{Filter=catalog.IsMx42?"GP-200 presets and Scenes|*.prst;*.gpscene":UiText.Filter("GP-200 preset (*.prst)|*.prst"),Multiselect=true};
        if(dialog.ShowDialog(this)!=true)return;
        var failures=new List<string>();
        foreach(string path in dialog.FileNames){try{Load(path);}catch(Exception e){failures.Add($"{Path.GetFileName(path)}: {e.Message}");}}
        librarySource.SelectedIndex=0;RefreshLibrary();if(entries.Any(e=>!e.DeviceSlot.HasValue))library.SelectedItem=entries.Last(e=>!e.DeviceSlot.HasValue);
        status.Text=failures.Count==0?UiText.T($"{entries.Count} presets abiertos. Sin cambios en el equipo."):string.Join(" | ",failures);
    }
    void Load(string path)
    {
        path=Path.GetFullPath(path);if(entries.Any(e=>StringComparer.OrdinalIgnoreCase.Equals(e.Path,path)))return;
        if(Path.GetExtension(path).Equals(".gpscene",StringComparison.OrdinalIgnoreCase))
        {
            var file=new LocalSceneFile(path);
            var document=file.Document;
            entries.Add(new(){Path=path,Original=document.ToBytes(),Document=document,SceneFile=file});
            return;
        }
        byte[] data=File.ReadAllBytes(path);var preset=new PresetDocument(data);
        entries.Add(new(){Path=path,Original=data,Document=preset,PresetCatalog=Catalog.LocalChorusCatalog(preset)});
    }
    void OpenSnapshot(PresetDocument document)
    {
        var entry=entries.FirstOrDefault(e=>e.DeviceSlot==document.Index);
        if(entry==null){entry=new LibraryEntry{Path=$"GP-200 · {BankService.Position(document.Index)}",Original=document.ToBytes(),Document=document,DeviceSnapshot=true,DeviceSlot=document.Index};entries.Add(entry);}else entry.Document=document;
        if(librarySource.Items.Count>0)librarySource.SelectedIndex=1;
        entry.EditingBaseline??=document.ToBytes();current=entry;RefreshLibrary();library.SelectedItem=entry;Render();
    }
    void OpenDevicePanel(Func<Window> create)
    {
        if(liveBusy||livePump)throw new InvalidOperationException(UiText.T("Espera a que se confirme la edición pendiente."));
        live=null;liveEntry=null;liveButton.Content=UiText.T("Conectar · edición en vivo");Title=UiText.T("GP200 Replica · Editor local");
        bool patchRequested=false;
        devicePanelOpen=true;try{var window=create();if(window is SettingsWindow settings){settings.PatchSettingsRequested+=()=>patchRequested=true;}if(window is SnapToneImportWindow snap)snap.CatalogRead+=catalog.UpdateSnapToneNames;window.Owner=this;window.ShowDialog();}finally{devicePanelOpen=false;}Render();
        if(patchRequested)_=OpenPatchAfterSettings();else if(autoConnect)_=TryAutoConnect();
    }
    async Task SaveDevice(int? destination=null)
    {
        var entry=current;
        if(liveBusy||livePump){status.Text=UiText.T("Espera a que termine la edición pendiente.");return;}
        if(live==null||entry==null||entry!=liveEntry){status.Text=UiText.T("Conecta primero la edición en vivo del preset activo. Para importar una copia local usa Importar.");return;}
        liveBusy=true;IsEnabled=false;
        try
        {
            int target=destination??entry.Document.Index;
            bool nativeStore=catalog.IsMx42&&target==entry.DeviceSlot&&entry.LoopDraft==null;
            var service=new BankService();var saved=await service.SaveActiveAsync(target,entry.DeviceSlot,entry.LoopDraft);
            if(target==entry.Document.Index)
            {entry.ConfirmSceneStore();entry.Original=saved.ToBytes();entry.EditingBaseline=saved.ToBytes();entry.Document=saved;live?.AcceptSnapshot(saved);}
            else
            {
                var stored=entries.FirstOrDefault(e=>e.DeviceSlot==target);
                if(stored==null){stored=new LibraryEntry{Path=$"GP-200 · {BankService.Position(target)}",Original=saved.ToBytes(),Document=saved,DeviceSnapshot=true,DeviceSlot=target};entries.Add(stored);}
                stored.Original=saved.ToBytes();stored.EditingBaseline=saved.ToBytes();stored.Document=saved;stored.Undo.Clear();stored.Redo.Clear();stored.ConfirmSceneStore();
            }
            RefreshLibrary();Render();
            string result=nativeStore
                ?(UiText.Language=="es"?"PRST verificado. Persistencia de Scenes sin verificar hasta recargar. ":"PRST verified. Scene persistence unverified without reload. ")
                :UiText.T("Guardado y verificado en GP-200. ");
            status.Text=result+BankService.Position(target)+UiText.T(". Copia anterior: ")+service.LastBackupDirectory;
        }
        catch(Exception error){status.Text=error.Message;UiDialogs.Show(this,error.Message,UiText.T("Guardar GP-200"));}
        finally{liveBusy=false;IsEnabled=true;}
    }
    async Task PollDevice()
    {
        if(polling||sceneStatusPolling||liveBusy||livePump||loadingLibrary||sliderGesture||chainGesture||devicePanelOpen||live==null||liveEntry==null||!devicePollSchedule.Due(DateTime.UtcNow))return;
        polling=true;bool changed=false;var session=live;var entry=liveEntry;
        try
        {
            var actual=await session.ReadCurrentAsync();
            BranchPan? pan=null;
            if(ChainRouting.Enabled(actual.FxLoopMode)&&Mx42Integration.Supports(Mx42Capability.BranchPan)){
                pan=await session.ReadBranchPanAsync();
                if(pan!=null&&pan.Slot!=actual.Index)return;
            }
            if(live!=session||liveEntry!=entry||liveBusy||livePump||pendingLive!=null||sliderGesture)return;
            bool panChanged=pan!=branchPan||panSession!=session;
            branchPan=pan;panSession=session;
            session.AcceptSnapshot(actual);lastPolledSnapshotUtc=DateTime.UtcNow;
            if(entry.Document.Index!=actual.Index||!PresetComparison.EquivalentFunctional(actual,entry.Document,catalog))
            {
                changed=true;
                session.AcceptSnapshot(actual);
                if(entry.Document.Index!=actual.Index)
                {
                    if(entry.Dirty)
                    {
                        string backup=Path.Combine(AppPaths.Backups,"departed-working");Directory.CreateDirectory(backup);
                        File.WriteAllBytes(Path.Combine(backup,$"{BankService.Position(entry.Document.Index)}-{DateTime.UtcNow:yyyyMMdd-HHmmssfff}.prst"),entry.WorkingCopy().ToBytes());
                    }
                    entry.DiscardSceneChanges();entry.Document=new PresetDocument(entry.Original);entry.EditingBaseline=null;entry.Undo.Clear();entry.Redo.Clear();
                    OpenSnapshot(actual);liveEntry=current;liveEntry!.Undo.Clear();liveEntry.Redo.Clear();Render();
                }
                else{entry.Document=actual;RefreshLibrary();if(current==entry)Render();}
                status.Text=UiText.T("GP-200 · Estado actualizado desde la pedalera.");
            }
            else if(panChanged&&current==entry)RenderChainControls();
            // A physical STORE does not change the active sound, so comparing
            // active snapshots alone can never acknowledge that save.
            if(live==session&&liveEntry==entry&&entry.Dirty&&DateTime.UtcNow>=nextStoredCheck)
            {
                nextStoredCheck=DateTime.UtcNow.AddSeconds(2);
                PresetDocument stored;
                await DeviceMidi.OperationGate.WaitAsync();
                try{stored=await new BankService().ReadAsync(entry.Document.Index);}
                finally{DeviceMidi.OperationGate.Release();}
                if(live==session&&liveEntry==entry&&!liveBusy&&!livePump&&pendingLive==null&&
                    entry.AcceptStoredSnapshot(stored,CatalogRuntime.Current))
                {
                    RefreshLibrary();if(current==entry)Render();
                    status.Text=UiText.T("Guardado y verificado en GP-200.");
                }
                else if(live==session&&liveEntry==entry&&entry.ScenesDirty&&
                    PresetComparison.EquivalentFunctional(entry.Document,stored,catalog))
                    status.Text=UiText.T("PRST guardado; persistencia de Scenes sin verificar. La captura sigue pendiente.");
            }
        }
        catch(Exception error){if(live==session){DeviceSession.Current.Reset();live=null;liveEntry=null;liveButton.Content=UiText.T("Conectar · edición en vivo");Title=UiText.T("GP200 Replica · Editor local");status.Text=UiText.T("Conexión interrumpida: ")+error.Message;}}
        finally{devicePollSchedule.Complete(DateTime.UtcNow,changed);polling=false;}
    }
    DataTemplate? patchRowTemplate;
    DataTemplate BuildPatchRowTemplate()
    {
        if(patchRowTemplate!=null)return patchRowTemplate;
        var grid=new FrameworkElementFactory(typeof(Grid));
        var c0=new FrameworkElementFactory(typeof(ColumnDefinition));c0.SetValue(ColumnDefinition.WidthProperty,new GridLength(40));
        var c1=new FrameworkElementFactory(typeof(ColumnDefinition));c1.SetValue(ColumnDefinition.WidthProperty,new GridLength(1,GridUnitType.Star));
        var c2=new FrameworkElementFactory(typeof(ColumnDefinition));c2.SetValue(ColumnDefinition.WidthProperty,new GridLength(50));
        grid.AppendChild(c0);grid.AppendChild(c1);grid.AppendChild(c2);
        var no=new FrameworkElementFactory(typeof(TextBlock));no.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding(nameof(LibraryEntry.PositionLabel)));no.SetValue(TextBlock.FontSizeProperty,10.5d);no.SetValue(TextBlock.VerticalAlignmentProperty,VerticalAlignment.Center);
        var nm=new FrameworkElementFactory(typeof(TextBlock));nm.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding(nameof(LibraryEntry.ShortName)));nm.SetValue(TextBlock.FontSizeProperty,11d);nm.SetValue(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis);nm.SetValue(TextBlock.VerticalAlignmentProperty,VerticalAlignment.Center);nm.SetValue(Grid.ColumnProperty,1);nm.SetValue(FrameworkElement.MarginProperty,new Thickness(2,0,4,0));
        var st=new FrameworkElementFactory(typeof(TextBlock));st.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding(nameof(LibraryEntry.StyleLabel)));st.SetValue(TextBlock.FontSizeProperty,10d);st.SetValue(TextBlock.OpacityProperty,0.85d);st.SetValue(TextBlock.HorizontalAlignmentProperty,HorizontalAlignment.Right);st.SetValue(TextBlock.VerticalAlignmentProperty,VerticalAlignment.Center);st.SetValue(Grid.ColumnProperty,2);
        grid.AppendChild(no);grid.AppendChild(nm);grid.AppendChild(st);
        patchRowTemplate=new DataTemplate(typeof(LibraryEntry)){VisualTree=grid};
        return patchRowTemplate;
    }
    void RefreshLibrary()
    {
        if(pressedDevicePreset!=null)return;
        updating=true;
        try
        {
            var rows=VisibleEntries().ToList();foreach(var row in rows)row.RefreshDisplayLabel();
            rows=rows.Where(e=>e.DisplayLabel.Contains(search.Text,StringComparison.OrdinalIgnoreCase)).ToList();
            library.DisplayMemberPath="";
            library.ItemTemplate=BuildPatchRowTemplate();
            if(library.ItemsSource is not List<LibraryEntry> old||!old.SequenceEqual(rows))library.ItemsSource=rows;
            if(current!=null&&library.Items.Contains(current))library.SelectedItem=current;
        }
        finally{updating=false;}
    }
    void SelectEntry(){if(updating)return;var selected=library.SelectedItem as LibraryEntry;if(selected==null)return;if(selected.DeviceSlot.HasValue)return;current=selected;Render();}
    void RenderEmpty(){title.Text=UiText.T("Un espacio para tu sonido");subtitle.Text=UiText.T("Abre tus presets para explorar bloques, parámetros y asignaciones.");tabs.Items.Clear();chain.Children.Clear();RenderChainControls();}
    void Render()
    {
        if(chainGesture){renderQueued=true;return;}
        if(current==null)return;renderQueued=false;
        int tab=tabs.SelectedIndex;var doc=current.Document;
        title.Text=$"{BankService.Position(current.DeviceSlot??doc.Index)}   {doc.Name}{(current.Dirty?" •":"")}";
        subtitle.Text=UiText.T($"{(current==liveEntry&&live!=null?UiText.T("EN VIVO · "):"LOCAL · ")}{doc.Index/4+1:00}-{(char)('A'+doc.Index%4)}    ·    {doc.Tempo} BPM    ·    {Path.GetFileName(current.Path)}");
        RenderEffectInfoPanel(doc);
        chain.Children.Clear();
        double available=details.ActualWidth>0?details.ActualWidth:Width-340;
        double blockWidth=Math.Max(58,Math.Floor((available-12*16-36)/11));
        int chainPosition=0;
        bool parallel=catalog.IsMx42&&ChainRouting.Enabled(doc.FxLoopMode);
        if(chainSignalLine!=null)chainSignalLine.Visibility=parallel?Visibility.Collapsed:Visibility.Visible;
        if(details.RowDefinitions.Count>=2)
        {
            details.RowDefinitions[1].Height=parallel?GridLength.Auto:new GridLength(34,GridUnitType.Star);
            details.RowDefinitions[1].MinHeight=parallel?270:166;
        }
        if(parallel)chain.Children.Add(BuildParallelChain(doc,available));
        foreach(byte module in parallel?Array.Empty<byte>():doc.Chain)
        {
            AddGap(chainPosition++);
            if(module>=11){chain.Children.Add(Text(UiText.T($"Módulo {module}")));continue;}
            var effect=doc.GetEffect(module);var algorithm=catalog.Find(module,effect.Code);
            var text=new StackPanel{VerticalAlignment=VerticalAlignment.Center};var icon=ChainVisual(doc,module,62);
            if(icon!=null){icon.HorizontalAlignment=HorizontalAlignment.Center;icon.Margin=new Thickness(0);text.Children.Add(icon);}else text.Children.Add(EffectDescriptions.MiniPedalFallback(EffectLabel(doc,module),48));
            var button=new Button{Content=text,Width=blockWidth,Height=78,Margin=new Thickness(0),Background=module==selectedModule?new LinearGradientBrush(Color.FromArgb(145,62,124,230),Color.FromArgb(95,38,78,158),90):Brushes.Transparent,BorderBrush=module==selectedModule?Brush("#5f9dff"):Brushes.Transparent,BorderThickness=new Thickness(module==selectedModule?1:0),Padding=new Thickness(2)};
            button.ToolTip=UiText.T($"{EffectLabel(doc,module)} · {algorithm?.Name}\nArrastra el bloque a otra posición.");
            button.AllowDrop=true;Point? dragStart=null;
            button.LostMouseCapture+=(_,_)=>dragStart=null;
            button.PreviewMouseLeftButtonUp+=(_,_)=>dragStart=null;
            button.PreviewMouseLeftButtonDown+=(_,args)=>dragStart=args.GetPosition(button);
            button.PreviewMouseMove+=(_,args)=>
            {
                if(dragStart is not Point origin||args.LeftButton!=System.Windows.Input.MouseButtonState.Pressed)return;
                var point=args.GetPosition(button);if(Math.Abs(point.X-origin.X)+Math.Abs(point.Y-origin.Y)<8)return;
                dragStart=null;
                StartChainDrag(button,new DataObject("GP200.Module",module));
            };
            int blockPosition=chainPosition-1;
            ConfigureChainDrop(button,args=>blockPosition+(args.GetPosition(button).X>button.ActualWidth/2?1:0));
            button.Click+=(_,_)=>{selectedModule=module;algorithmFilter="";Render();tabs.SelectedIndex=0;};
            var block=new StackPanel{Tag=$"chain-module-{module}"};var bypass=new CheckBox{Style=(Style)Resources["ChainTabToggle"],Content=EffectLabel(doc,module),IsChecked=algorithm?.IsNone==true?false:effect.Enabled,IsEnabled=algorithm?.IsNone!=true,Foreground=TextBrush,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,2,0,4)};
            if(catalog.IsMx42&&ChainRouting.Enabled(doc.FxLoopMode)){string group=blockPosition<doc.RoutingRaw[0]?"IN":blockPosition<ChainRouting.Boundary(doc)?"A":blockPosition<doc.RoutingRaw[1]?"B":"OUT";block.Children.Add(Text(group,10,FontWeights.Bold,group=="A"?Accent:group=="B"?Brush("#BD9EFF"):Muted));}
            bypass.Click+=(_,_)=>Guard(()=>Edit(d=>{var e=d.GetEffect(module);d.SetEffect(module,bypass.IsChecked==true,e.Parameters);}));block.Children.Add(bypass);block.Children.Add(button);
            var modelText=new FrameworkElementFactory(typeof(TextBlock));
            modelText.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding("Name"));
            modelText.SetValue(TextBlock.TextWrappingProperty,TextWrapping.NoWrap);
            modelText.SetValue(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis);
            var choices=new ComboBox{Tag=$"chain-model-{module}",ItemsSource=catalog.ForEffect(module,effect.Code),ItemTemplate=new DataTemplate{VisualTree=modelText},SelectedValuePath=nameof(AlgorithmInfo.Code),SelectedValue=effect.Code,Width=blockWidth,MinHeight=26,Margin=new Thickness(0,5,0,0),ToolTip=algorithm?.Name};
            choices.SelectionChanged+=(_,_)=>{if(ReferenceEquals(block.Parent,chain)&&choices.SelectedItem is AlgorithmInfo choice&&current!=null){selectedModule=module;algorithmFilter="";var editable=current==liveEntry&&desiredLive!=null?desiredLive:current.Document;if(editable.GetEffect(module).Code!=choice.Code)Guard(()=>Edit(d=>d.SetAlgorithm(module,choice)));if(!sliderGesture)Render();else renderQueued=true;}};block.Children.Add(choices);chain.Children.Add(block);
        }
        if(!parallel)AddGap(chainPosition);
        void AddGap(int position)
        {
            var gap=new StackPanel{Tag=$"chain-gap-{position}",MinWidth=16,MinHeight=86,VerticalAlignment=VerticalAlignment.Center,Background=Brushes.Transparent,AllowDrop=true};
            foreach(bool returnNode in new[]{false,true})
                if(doc.RoutingRaw[returnNode?1:0]==position)
                {
                    var node=new ChainEndpointHandle(returnNode,22,source=>StartChainDrag(source,new DataObject("GP200.Loop",returnNode)));
                    gap.Children.Add(node);
                }
            if(catalog.IsMx42&&ChainRouting.Enabled(doc.FxLoopMode)&&ChainRouting.Boundary(doc)==position)
            {
                var split=new Border{Tag="chain-split",Width=18,Height=22,CornerRadius=new CornerRadius(5),Background=Brush("#137F77"),Cursor=System.Windows.Input.Cursors.SizeAll,Child=new TextBlock{Text="◆",Foreground=TextBrush,HorizontalAlignment=HorizontalAlignment.Center},ToolTip="Split A/B · drag between Send and Return"};Point start=default;
                split.PreviewMouseLeftButtonDown+=(_,e)=>start=e.GetPosition(split);split.MouseMove+=(_,e)=>{if(e.LeftButton==System.Windows.Input.MouseButtonState.Pressed&&(e.GetPosition(split)-start).Length>5)StartChainDrag(split,new DataObject("GP200.Split",true));};gap.Children.Add(split);
            }
            ConfigureChainDrop(gap,_=>position);chain.Children.Add(gap);
        }
        UpdateModernConnection();
        tabs.Items.Clear();AddTab(UiText.T("Bloque"),EffectPanel());
        tabs.SelectedIndex=tab>=0&&tab<tabs.Items.Count?tab:0;
        RenderWorkspacePanels();
        RenderChainControls();
    }
    void AddTab(string title,UIElement content)=>tabs.Items.Add(new TabItem{Header=UiText.T(title),Content=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=content,Padding=new Thickness(8,6,6,6)}});
    StackPanel Section(string title,string description)
    {
        var p=new StackPanel();p.Children.Add(Text(title,22,FontWeights.SemiBold));var descriptionLabel=Text(description,13,FontWeights.Normal,Muted);descriptionLabel.Margin=new Thickness(0,7,0,22);p.Children.Add(descriptionLabel);return p;
    }
    void Labelled(StackPanel host,string label,Control control)
    {
        var row=new Grid{Margin=new Thickness(0,0,0,14)};row.ColumnDefinitions.Add(new(){Width=new GridLength(175)});row.ColumnDefinitions.Add(new(){Width=new GridLength(260)});
        var title=Text(label);title.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(title);Grid.SetColumn(control,1);row.Children.Add(control);host.Children.Add(row);
    }
    UIElement General()
    {
        var doc=current!.Document;var p=Section(UiText.T("Tu preset"),current==liveEntry&&live!=null?UiText.T("Edición en tiempo real del preset activo. Guardar en GP-200 conserva los cambios en esta posición."):UiText.T("Edita una copia local. Exporta el resultado a un archivo nuevo cuando quieras conservarlo."));
        var n=new TextBox{Text=doc.Name,MaxLength=16,Tag="preset-name"};var v=new TextBox{Text=doc.Volume.ToString()};var t=new TextBox{Text=doc.Tempo.ToString()};
        Labelled(p,UiText.T("Nombre"),n);Labelled(p,UiText.T("Volumen · 0–100"),v);Labelled(p,"Tempo · BPM",t);
        var volumeSlider=new Slider{Minimum=0,Maximum=100,Value=doc.Volume,TickFrequency=1,IsSnapToTickEnabled=true,Width=260,HorizontalAlignment=HorizontalAlignment.Left};
        AddDelayedSlider(volumeSlider,value=>Edit(d=>d.SetGeneral(d.Name,(int)value,d.Tempo)));Labelled(p,UiText.T("Volumen en tiempo real"),volumeSlider);
        var tempoSlider=new Slider{Minimum=40,Maximum=250,Value=doc.Tempo,TickFrequency=1,IsSnapToTickEnabled=true,Width=260,HorizontalAlignment=HorizontalAlignment.Left};
        AddDelayedSlider(tempoSlider,value=>Edit(d=>d.SetGeneral(d.Name,d.Volume,(int)value)));Labelled(p,UiText.T("Tempo en tiempo real"),tempoSlider);
        var panSlider=new Slider{Minimum=-100,Maximum=100,Value=doc.Pan,TickFrequency=1,IsSnapToTickEnabled=true,Width=260,HorizontalAlignment=HorizontalAlignment.Left};
        AddDelayedSlider(panSlider,value=>Edit(d=>d.SetPatchOptions(pan:(int)value)));Labelled(p,UiText.T("Pan · −100…100"),panSlider);
        var apply=Button(current==liveEntry&&live!=null?UiText.T("Aplicar a GP-200"):UiText.T("Aplicar al archivo local"),()=>Edit(d=>d.SetGeneral(n.Text,int.Parse(v.Text),int.Parse(t.Text))));apply.Tag="apply-general";p.Children.Add(apply);apply.Visibility=Visibility.Collapsed;
        AutoText(n,()=>Edit(d=>d.SetGeneral(n.Text,d.Volume,d.Tempo)));
        AutoText(v,()=>Edit(d=>d.SetGeneral(d.Name,int.Parse(v.Text),d.Tempo)));
        AutoText(t,()=>Edit(d=>d.SetGeneral(d.Name,d.Volume,int.Parse(t.Text))));
        var metadata=new StackPanel{Margin=new Thickness(0,28,0,0)};
        var author=new TextBox{Text=doc.Author,MaxLength=16};var notes=new TextBox{Text=doc.Notes,MaxLength=40};
        Labelled(metadata,UiText.T("Autor"),author);Labelled(metadata,UiText.T("Notas"),notes);
        AutoText(author,()=>Edit(d=>d.SetMetadata(author.Text,d.Notes)));AutoText(notes,()=>Edit(d=>d.SetMetadata(d.Author,notes.Text)));p.Children.Add(metadata);
        var style=new ComboBox{ItemsSource=Enumerable.Range(0,20).Select(i=>UiText.T($"Tipo {i+1:00}")).ToArray(),SelectedIndex=doc.PatchStyle};Labelled(metadata,UiText.T("Tipo de preset"),style);
        style.SelectionChanged+=(_,_)=>Guard(()=>Edit(d=>d.SetPatchStyle(style.SelectedIndex)));
        var move=new StackPanel{Margin=new Thickness(0,30,0,0)};move.Children.Add(Text(UiText.T("Orden de bloques"),18,FontWeights.SemiBold));
        var hint=Text(UiText.T("Arrastra un bloque en la cadena superior hasta otro bloque o hueco. También puedes seleccionarlo y usar estas flechas."),13,FontWeights.Normal,Muted);hint.Margin=new Thickness(0,8,0,14);move.Children.Add(hint);
        var buttons=new StackPanel{Orientation=Orientation.Horizontal};buttons.Children.Add(Button(UiText.T("← Mover bloque"),()=>Move(-1)));buttons.Children.Add(Button(UiText.T("Mover bloque →"),()=>Move(1)));move.Children.Add(buttons);p.Children.Add(move);
        var loop=new StackPanel{Margin=new Thickness(0,28,0,0)};loop.Children.Add(Text(UiText.T("Nodos de FX loop"),18,FontWeights.SemiBold));
        var send=new TextBox{Text=doc.RoutingRaw[0].ToString()};var ret=new TextBox{Text=doc.RoutingRaw[1].ToString()};
        Labelled(loop,UiText.T("Send · hueco 0–11"),send);Labelled(loop,UiText.T("Return · hueco 0–11"),ret);
        var loopButtons=new StackPanel{Orientation=Orientation.Horizontal};loopButtons.Children.Add(Button(UiText.T("Mover send"),()=>Edit(d=>d.SetLoopNode(false,int.Parse(send.Text)))));loopButtons.Children.Add(Button(UiText.T("Mover return"),()=>Edit(d=>d.SetLoopNode(true,int.Parse(ret.Text)))));loopButtons.Visibility=Visibility.Collapsed;loop.Children.Add(loopButtons);AutoText(send,()=>Edit(d=>d.SetLoopNode(false,int.Parse(send.Text))));AutoText(ret,()=>Edit(d=>d.SetLoopNode(true,int.Parse(ret.Text))));
        var sendLevel=new TextBox{Text=doc.FxSendLevel.ToString()};var returnLevel=new TextBox{Text=doc.FxReturnLevel.ToString()};
        var mode=new ComboBox{ItemsSource=new[]{"Parallel","Series"},SelectedIndex=doc.FxLoopMode};
        Labelled(loop,"Send Level · 0–100",sendLevel);Labelled(loop,"Return Level · 0–100",returnLevel);Labelled(loop,UiText.T("FX loop · modo"),mode);
        AutoText(sendLevel,()=>Edit(d=>d.SetPatchOptions(sendLevel:int.Parse(sendLevel.Text))));AutoText(returnLevel,()=>Edit(d=>d.SetPatchOptions(returnLevel:int.Parse(returnLevel.Text))));mode.SelectionChanged+=(_,_)=>Guard(()=>Edit(d=>d.SetPatchOptions(loopMode:mode.SelectedIndex)));
        p.Children.Add(loop);return p;
    }
    void Move(int direction)
    {
        byte[] order=current!.Document.Chain;int position=Array.IndexOf(order,(byte)selectedModule),target=position+direction;
        if(position<0||target<0||target>=order.Length)return;(order[position],order[target])=(order[target],order[position]);Edit(d=>d.SetChain(order));
    }
    void RenderEffectInfoPanel(PresetDocument doc)
    {
        var eff=doc.GetEffect(selectedModule);
        var alg=catalog.Find(selectedModule,eff.Code);
        string modLabel=EffectLabel(doc,selectedModule);
        string displayName=alg?.Name??modLabel;
        var stack=new StackPanel{VerticalAlignment=VerticalAlignment.Stretch};
        // Stylized large title
        var bigTitle=new TextBlock
        {
            Text=displayName,
            FontSize=28,
            FontStyle=FontStyles.Italic,
            FontWeight=FontWeights.SemiBold,
            FontFamily=new FontFamily("Georgia, Segoe UI"),
            Foreground=Brush("#e6edf7"),
            TextAlignment=TextAlignment.Center,
            TextTrimming=TextTrimming.CharacterEllipsis,
            Margin=new Thickness(0,8,0,2)
        };
        stack.Children.Add(bigTitle);
        // Subtitle framed by horizontal rules (— Boost —)
        var subRow=new Grid{Margin=new Thickness(10,0,10,16)};
        subRow.ColumnDefinitions.Add(new());
        subRow.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        subRow.ColumnDefinitions.Add(new());
        subRow.Children.Add(new Border{Height=1,Background=Brush("#4d5a70"),VerticalAlignment=VerticalAlignment.Center});
        var subTxt=new TextBlock{Text=displayName,FontSize=11,FontStyle=FontStyles.Italic,Foreground=Brush("#9fb0c8"),Margin=new Thickness(8,0,8,0)};
        Grid.SetColumn(subTxt,1);subRow.Children.Add(subTxt);
        var rightLine=new Border{Height=1,Background=Brush("#4d5a70"),VerticalAlignment=VerticalAlignment.Center};
        Grid.SetColumn(rightLine,2);subRow.Children.Add(rightLine);
        stack.Children.Add(subRow);
        // Scrollable description text
        var desc=new TextBlock
        {
            Text=EffectDescriptions.Describe(alg,modLabel),
            FontSize=12.5,
            LineHeight=20,
            Foreground=Brush("#d5dfed"),
            TextWrapping=TextWrapping.Wrap,
            Margin=new Thickness(4,0,4,0)
        };
        stack.Children.Add(new ScrollViewer{Content=desc,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=220});
        effectInfoHost.Content=stack;
    }
    UIElement EffectPanel()
    {
        var effect=current!.Document.GetEffect(selectedModule);var algorithm=catalog.Find(selectedModule,effect.Code);
        string modLabel=EffectLabel(current.Document,selectedModule);
        bool isWideHead=modLabel is "AMP" or "CAB";
        Grid.SetColumnSpan(tabs,isWideHead?2:1);
        if(effectInfoBorder!=null)effectInfoBorder.Visibility=isWideHead?Visibility.Collapsed:Visibility.Visible;

        int module=selectedModule;
        var inputs=new TextBox[15];
        var visible=new System.Windows.Controls.Primitives.UniformGrid{Columns=isWideHead?6:3,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Stretch};
        int visibleCount=0;
        foreach(int i in algorithm is {FamilyId:11,Parameters.Count:5} or {IsPeq:true}
            ? algorithm.Parameters.Select(p=>p.Slot).Union(Enumerable.Range(0,15))
            : Enumerable.Range(0,15))
        {
            var parameter=algorithm?.Parameters.FirstOrDefault(x=>x.Slot==i);
            inputs[i]=new TextBox{Text=parameter?.EditText(effect.Parameters[i])??effect.Parameters[i].ToString("R",CultureInfo.InvariantCulture),Tag=$"parameter-{i}",ToolTip=parameter==null?UiText.T("Parámetro conservado sin etiqueta"):UiText.T($"{parameter.Kind} · rango visual: {parameter.Range} {parameter.Unit}")};
            if(parameter==null)continue;
            visibleCount++;
            var card=new StackPanel{Margin=new Thickness(3,2,3,4),VerticalAlignment=VerticalAlignment.Center,IsEnabled=!(catalog.IsMx42&&current==liveEntry&&live!=null&&module==10&&i==12&&!Mx42Integration.Supports(Mx42Capability.SlotElevenParameter12))};
            var label=Text(parameter.Name,11,FontWeights.Medium,isWideHead?Brush("#dfe6f0"):Brush("#d6e0f0"));label.TextAlignment=TextAlignment.Center;label.TextWrapping=TextWrapping.NoWrap;label.TextTrimming=TextTrimming.CharacterEllipsis;label.Margin=new Thickness(0,0,0,3);card.Children.Add(label);
            int slot=i;
            card.ToolTip=card.IsEnabled?UiText.L("Double-click to restore the default value.","Doble clic para restaurar el valor predeterminado.","Clique duas vezes para restaurar o valor padrão."):UiText.L("Reserved word in slot 11. Read-only control.","Palabra reservada en slot 11. Solo lectura.","Palavra reservada no slot 11. Somente leitura.");
            card.PreviewMouseLeftButtonDown+=(_,args)=>
            {
                if(args.ClickCount!=2)return;
                args.Handled=true;
                Guard(()=>Edit(d=>
                {
                    var active=d.GetEffect(module);
                    float value=!parameter.Power&&parameter.Bind>=0&&parameter.Bind<15&&active.Parameters[parameter.Bind]>0?4:Catalog.DefaultValue(parameter.Default);
                    d.SetParameter(module,slot,value,catalog);
                }));
            };
            if(parameter.Kind=="Switch")
            {
                bool isOn=effect.Parameters[i]>0;
                var ledBar=new Border{Width=26,Height=3.5,CornerRadius=new CornerRadius(1.5),Background=isOn?Brush("#5da0ff"):Brush("#232c3b"),BorderBrush=isOn?Brush("#9cc6ff"):Brush("#141922"),BorderThickness=new Thickness(0.5),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
                var pushBtn=new Button{Width=56,Height=24,Padding=new Thickness(0),Margin=new Thickness(0,4,0,4),Background=new LinearGradientBrush(Color.FromRgb(42,50,64),Color.FromRgb(22,27,36),90),BorderBrush=Brush("#4d5970"),Content=ledBar};
                pushBtn.Click+=(_,_)=>Guard(()=>Edit(d=>d.SetParameter(module,slot,isOn?0:1,catalog)));
                card.Children.Add(pushBtn);
            }
            else if(parameter.Kind=="Combox"&&parameter.Menus.Count>0)
            {
                var menu=new ComboBox{ItemsSource=parameter.Menus,DisplayMemberPath="Name",SelectedItem=parameter.Menus.FirstOrDefault(m=>m.Value==effect.Parameters[slot]),Margin=new Thickness(2,6,2,6)};
                menu.SelectionChanged+=(_,_)=>{if(menu.SelectedItem is ParameterMenu choice)Guard(()=>Edit(d=>d.SetParameter(module,slot,choice.Value,catalog)));};card.Children.Add(menu);
            }
            else
            {
                var (low,high)=parameter.Bounds(effect);
                if(float.IsFinite(effect.Parameters[i])&&high>low&&effect.Parameters[i]>=low&&effect.Parameters[i]<=high)
                {
                    double step=parameter.Bind>=0&&parameter.Bind<15&&effect.Parameters[parameter.Bind]>0?1:Math.Max(parameter.Number("step",1),.0001f);
                    var slider=new RotaryKnob{Tag=$"knob-{module}-{slot}",Minimum=low,Maximum=high,Value=effect.Parameters[i],TickFrequency=step,PeqWord=parameter.IsPeq?slot:null,IsSnapToTickEnabled=true,Margin=new Thickness(0,0,0,2),HorizontalAlignment=HorizontalAlignment.Center,ToolTip=parameter.Name+" · "+UiText.T("Arrastra verticalmente o usa la rueda; también puedes escribir el valor.")};
                    slider.ValueChanged+=(_,args)=>inputs[slot].Text=parameter.EditText((float)args.NewValue);
                    AddDelayedSlider(slider,value=>Edit(d=>d.SetParameter(module,slot,(float)value,catalog)));card.Children.Add(slider);
                }
                inputs[i].Width=46;inputs[i].Height=21;inputs[i].Padding=new Thickness(3,1,3,1);inputs[i].FontSize=10.5;inputs[i].Background=Brush("#12171f");inputs[i].BorderBrush=Brush("#3a4557");inputs[i].VerticalContentAlignment=VerticalAlignment.Center;inputs[i].HorizontalAlignment=HorizontalAlignment.Center;inputs[i].TextAlignment=TextAlignment.Center;
                AutoText(inputs[i],()=>Edit(d=>{
                    string text=inputs[slot].Text.Trim();
                    if(parameter.IsPeq&&text==parameter.EditText(effect.Parameters[slot]))return;
                    float value=parameter.IsPeq&&slot is 0 or 13&&text.Equals("OFF",StringComparison.OrdinalIgnoreCase)
                        ?(slot==0?19:20001):ParseNumber(text);
                    d.SetParameter(module,slot,value,catalog);
                }));card.Children.Add(inputs[i]);
                if(!parameter.IsPeq)inputs[i].KeyDown+=(_,args)=>{if(args.Key==System.Windows.Input.Key.Enter)Guard(()=>Edit(d=>d.SetParameter(module,slot,ParseNumber(inputs[slot].Text),catalog)));};
            }
            visible.Children.Add(card);
        }

        var applyParameters=Button(UiText.T("Aplicar parámetros"),()=>{var values=inputs.Select(x=>ParseNumber(x.Text)).ToArray();Edit(d=>d.SetEffect(selectedModule,d.GetEffect(selectedModule).Enabled,values));});applyParameters.Tag="apply-parameters";applyParameters.Visibility=Visibility.Collapsed;

        if(isWideHead)
        {
            visible.Columns=Math.Max(1,Math.Min(6,visibleCount));
            // Wide horizontal AMP / CAB head chassis matching official GP-200
            var headChassis=new Border
            {
                CornerRadius=new CornerRadius(12),
                Padding=new Thickness(8),
                Margin=new Thickness(4,6,4,4),
                Background=new LinearGradientBrush(Color.FromRgb(42,45,50),Color.FromRgb(18,20,24),90),
                BorderBrush=Brush("#5a6370"),
                BorderThickness=new Thickness(1.5),
                HorizontalAlignment=HorizontalAlignment.Stretch,
                VerticalAlignment=VerticalAlignment.Stretch
            };
            var headDock=new DockPanel{LastChildFill=true};
            // Bottom brushed metal knob panel strip (single horizontal row of up to 6 knobs)
            var controlStrip=new Border
            {
                CornerRadius=new CornerRadius(0,0,7,7),
                Background=new LinearGradientBrush(Color.FromRgb(92,98,106),Color.FromRgb(46,50,56),90),
                BorderBrush=Brush("#2a2f36"),
                BorderThickness=new Thickness(0,1.5,0,0),
                Padding=new Thickness(12,8,12,8),
                Child=visible
            };
            DockPanel.SetDock(controlStrip,Dock.Bottom);headDock.Children.Add(controlStrip);

            // Top black grille face with BIG hero amp/cab artwork + description
            var grille=new Border
            {
                CornerRadius=new CornerRadius(7,7,0,0),
                Background=new LinearGradientBrush(Color.FromRgb(14,16,20),Color.FromRgb(24,27,32),90),
                BorderBrush=Brush("#363d47"),
                BorderThickness=new Thickness(1),
                Padding=new Thickness(14,10,14,10),
                Margin=new Thickness(0,0,0,1)
            };
            var gGrid=new Grid();
            gGrid.ColumnDefinitions.Add(new(){Width=new GridLength(1.15,GridUnitType.Star)});
            gGrid.ColumnDefinitions.Add(new(){Width=new GridLength(14)});
            gGrid.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
            if(algorithm?.IsNone!=true&&algorithm!=null&&EffectArtwork.Load(EffectArtwork.EffectPath(algorithm),260) is Image headArt)
            {
                headArt.Width=double.NaN;headArt.MaxWidth=360;headArt.Height=195;headArt.Stretch=Stretch.Uniform;headArt.HorizontalAlignment=HorizontalAlignment.Center;headArt.VerticalAlignment=VerticalAlignment.Center;headArt.Margin=new Thickness(0);headArt.ToolTip=algorithm.Name;
                gGrid.Children.Add(headArt);
            }
            else
            {
                var bigName=new TextBlock{Text=algorithm?.Name??modLabel,FontSize=38,FontWeight=FontWeights.Bold,Foreground=Brush("#e8eef7"),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
                gGrid.Children.Add(bigName);
            }
            var infoSide=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            infoSide.Children.Add(new TextBlock{Text=algorithm?.Name??modLabel,FontSize=24,FontWeight=FontWeights.Bold,Foreground=Brush("#f0f4fa"),Margin=new Thickness(0,0,0,8)});
            infoSide.Children.Add(new TextBlock{Text=EffectDescriptions.Describe(algorithm,modLabel),FontSize=13,LineHeight=21,Foreground=Brush("#cfd8e6"),TextWrapping=TextWrapping.Wrap});
            Grid.SetColumn(infoSide,2);gGrid.Children.Add(infoSide);
            grille.Child=gGrid;
            headDock.Children.Add(grille);
            headChassis.Child=headDock;
            var wrapHead=new Grid();wrapHead.Children.Add(headChassis);wrapHead.Children.Add(applyParameters);
            return wrapHead;
        }

        // Narrow vertical metallic stompbox chassis for pedals (PRE, DST, MOD, DLY, RVB, etc.)
        var chassis=new Border
        {
            CornerRadius=new CornerRadius(14),
            Padding=new Thickness(7),
            Margin=new Thickness(2,4,2,4),
            Background=new LinearGradientBrush(Color.FromRgb(186,192,202),Color.FromRgb(110,118,132),90),
            BorderBrush=Brush("#5c6575"),
            BorderThickness=new Thickness(1.5),
            HorizontalAlignment=HorizontalAlignment.Stretch,
            VerticalAlignment=VerticalAlignment.Stretch
        };
        var faceplate=new Border
        {
            CornerRadius=new CornerRadius(10),
            Padding=new Thickness(12,12,12,10),
            Background=new LinearGradientBrush(Color.FromRgb(22,28,38),Color.FromRgb(13,17,24),90),
            BorderBrush=Brush("#2f394a"),
            BorderThickness=new Thickness(1)
        };
        var inner=new DockPanel{LastChildFill=true};

        bool hasPedalArt=algorithm?.IsNone!=true&&algorithm!=null&&EffectArtwork.Load(EffectArtwork.EffectPath(algorithm),220) is Image;
        if(hasPedalArt&&algorithm!=null&&EffectArtwork.Load(EffectArtwork.EffectPath(algorithm),220) is Image pedalArt)
        {
            pedalArt.Width=double.NaN;pedalArt.MaxWidth=265;pedalArt.Height=155;pedalArt.Stretch=Stretch.Uniform;
            pedalArt.HorizontalAlignment=HorizontalAlignment.Center;pedalArt.Margin=new Thickness(0,2,0,8);pedalArt.ToolTip=algorithm.Name;
            DockPanel.SetDock(pedalArt,Dock.Top);inner.Children.Add(pedalArt);
        }
        else
        {
            var footer=new StackPanel{Margin=new Thickness(0,8,0,0),HorizontalAlignment=HorizontalAlignment.Center};
            footer.Children.Add(new TextBlock
            {
                Text=algorithm?.Name??modLabel,
                FontSize=24,
                FontStyle=FontStyles.Italic,
                FontWeight=FontWeights.SemiBold,
                FontFamily=new FontFamily("Georgia, Segoe UI"),
                Foreground=Brush("#e8eef7"),
                TextAlignment=TextAlignment.Center
            });
            var fRule=new Grid{Width=150,Margin=new Thickness(0,2,0,0)};
            fRule.ColumnDefinitions.Add(new());fRule.ColumnDefinitions.Add(new(){Width=GridLength.Auto});fRule.ColumnDefinitions.Add(new());
            fRule.Children.Add(new Border{Height=1,Background=Brush("#6b788e"),VerticalAlignment=VerticalAlignment.Center});
            var fSub=new TextBlock{Text=modLabel,FontSize=10,FontStyle=FontStyles.Italic,Foreground=Brush("#9aa8bc"),Margin=new Thickness(6,0,6,0)};
            Grid.SetColumn(fSub,1);fRule.Children.Add(fSub);
            var fRight=new Border{Height=1,Background=Brush("#6b788e"),VerticalAlignment=VerticalAlignment.Center};
            Grid.SetColumn(fRight,2);fRule.Children.Add(fRight);
            footer.Children.Add(fRule);
            DockPanel.SetDock(footer,Dock.Bottom);inner.Children.Add(footer);
        }

        visible.Columns=visibleCount<=3?Math.Max(1,visibleCount):3;
        inner.Children.Add(visible);
        faceplate.Child=inner;
        chassis.Child=faceplate;
        var wrap=new Grid();wrap.Children.Add(chassis);wrap.Children.Add(applyParameters);
        return wrap;
    }
    void AutoText(TextBox box,Action commit,bool reusable=false,Func<bool>? suppress=null)
    {
        // Text commits on Enter or leaving the field; sliders and choices send
        // immediately. Never send an incomplete number on each keystroke.
        bool changed=false;var entry=current;
        box.TextChanged+=(_,_)=>{if(suppress?.Invoke()==true){changed=false;return;}if(box.IsKeyboardFocusWithin){changed=true;if(reusable)entry=current;}};
        void Apply(){if(!changed||current!=entry)return;changed=false;Guard(commit);}
        box.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter){Apply();e.Handled=true;}};
        box.LostKeyboardFocus+=(_,_)=>{if(box.IsLoaded)Apply();};
    }
    static float ParseNumber(string text)=>float.Parse(text.Trim().Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture);
    void AddDelayedSlider(System.Windows.Controls.Primitives.RangeBase slider,Action<double> change,bool reusable=false,Func<bool>? suppress=null)
    {
        CancellationTokenSource? pending=null;var entry=current;bool hasPending=false,gesture=false;double latest=slider.Value;
        void Flush()
        {
            pending?.Cancel();if(!hasPending)return;hasPending=false;
            if(current==entry)Guard(()=>change(latest));
        }
        void FinishGesture()
        {
            if(!gesture)return;gesture=false;sliderGesture=false;Flush();
            // A stationary first click must keep the same knob alive so WPF
            // can recognize the second click as a double-click.
            if(current==entry&&renderQueued){if(!livePump&&!liveBusy)Render();else renderQueued=true;}
        }
        slider.PreviewMouseLeftButtonDown+=(_,_)=>{gesture=true;sliderGesture=true;};
        slider.AddHandler(System.Windows.Input.Mouse.PreviewMouseUpEvent,new System.Windows.Input.MouseButtonEventHandler((_,_)=>FinishGesture()),true);
        slider.LostMouseCapture+=(_,_)=>FinishGesture();
        slider.Unloaded+=(_,_)=>{pending?.Cancel();hasPending=false;if(gesture){gesture=false;sliderGesture=false;renderQueued=true;}};
        slider.ValueChanged+=async(_,args)=>
        {
            if(suppress?.Invoke()==true){pending?.Cancel();hasPending=false;return;}
            if(reusable)entry=current;var pendingEntry=entry;
            pending?.Cancel();pending=new();var token=pending.Token;latest=args.NewValue;hasPending=true;
            try
            {
                await Task.Delay(45,token);
                if(!token.IsCancellationRequested&&current==pendingEntry&&entry==pendingEntry){hasPending=false;Guard(()=>change(latest));}
            }
            catch(OperationCanceledException){}
        };
    }
    UIElement Expressions()
    {
        var p=Section(UiText.T("Expresión"),UiText.T("Asignaciones existentes y sus extremos. Los valores internos se conservan sin suponer unidades."));
        foreach(var assignment in current!.Document.Expression)
        {
            string bank=(assignment.Slot>>4) switch{0=>"EXP A",1=>"EXP B",2=>UiText.T("EXP externo"),_=>"EXP"};
            var box=new StackPanel{Margin=new Thickness(0,0,0,22)};box.Children.Add(Text(UiText.T($"{bank} · destino {(assignment.Slot&15)+1}"),16,FontWeights.SemiBold));
            box.Children.Add(Text(UiText.T($"{ModuleName(assignment.Module)} · parámetro {assignment.Parameter}"),13,FontWeights.Normal,Muted));
            box.Children.Add(Destination(false,assignment));
            var a=new TextBox{Text=assignment.End1.ToString("R",CultureInfo.InvariantCulture)};
            var b=new TextBox{Text=assignment.End0.ToString("R",CultureInfo.InvariantCulture)};
            Labelled(box,UiText.T("Extremo 1"),a);Labelled(box,UiText.T("Extremo 0"),b);
            AutoText(a,()=>Edit(d=>d.SetExpression(assignment.Slot,ParseNumber(a.Text),ParseNumber(b.Text))));AutoText(b,()=>Edit(d=>d.SetExpression(assignment.Slot,ParseNumber(a.Text),ParseNumber(b.Text))));p.Children.Add(box);
        }
        p.Children.Add(Text(UiText.T("Acceso rápido"),18,FontWeights.SemiBold));foreach(var q in current.Document.Quick){p.Children.Add(Text(UiText.T($"Acceso {q.Slot+1}"),15,FontWeights.SemiBold));p.Children.Add(Destination(true,q));}return p;
    }
    UIElement Destination(bool quick,Assignment assignment)
    {
        var panel=new StackPanel{Margin=new Thickness(0,8,0,12)};
        var module=new ComboBox{ItemsSource=Enumerable.Range(0,11).Select(i=>EffectLabel(current!.Document,i)).Concat(new[]{UiText.T("Sin asignar")}).ToArray(),SelectedIndex=assignment.Module==255?11:assignment.Module,Width=260,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,0,0,8)};
        var parameter=new ComboBox{Width=260,HorizontalAlignment=HorizontalAlignment.Left,SelectedValuePath="Tag",Margin=new Thickness(0,0,0,8)};
        void RefreshParameters(ushort selected)
        {
            var algorithm=module.SelectedIndex is >=0 and <11?catalog.Find(module.SelectedIndex,current!.Document.GetEffect(module.SelectedIndex).Code):null;
            parameter.ItemsSource=(catalog.IsMx42?(algorithm?.Parameters.Select(algorithm.AssignmentIndex)??Enumerable.Empty<int>()):Enumerable.Range(0,15)).Select(i=>new ComboBoxItem{Tag=(ushort)i,Content=UiText.T($"{i} · {algorithm?.Assignment(i)?.Name??UiText.T("Parámetro interno")}")}).ToArray();parameter.SelectedValue=selected;
        }
        RefreshParameters(assignment.Parameter);
        bool refreshing=false;
        void CommitDestination(){if(!refreshing&&module.SelectedIndex>=0&&parameter.SelectedValue is ushort value)Guard(()=>Edit(d=>d.SetDestination(quick,assignment.Slot,module.SelectedIndex==11?(byte)255:(byte)module.SelectedIndex,value,catalog)));}
        module.SelectionChanged+=(_,_)=>{refreshing=true;RefreshParameters(0);refreshing=false;CommitDestination();};
        parameter.SelectionChanged+=(_,_)=>CommitDestination();
        panel.Children.Add(module);panel.Children.Add(parameter);
        return panel;
    }
    static string ModuleName(byte value)=>value==255?UiText.T("Sin asignar"):value<11?PresetDocument.Modules[value]:UiText.T($"Módulo {value}");
    UIElement Controls()
    {
        var p=Section(UiText.T("Asignaciones CTRL"),UiText.T("Elige los bloques afectados por cada asignación. Se conservan los bits adicionales del archivo."));
        foreach(var ctrl in current!.Document.Controls)
        {
            var block=new StackPanel{Margin=new Thickness(0,0,0,24)};block.Children.Add(Text(UiText.T($"CTRL {ctrl.Slot+1}"),17,FontWeights.SemiBold));
            var flow=new WrapPanel{Margin=new Thickness(0,10,0,12)};
            var document=current.Document;
            for(int visual=0;visual<document.Chain.Length;visual++)
            {
                int owner=CtrlAssignmentView.OwnerAt(document,visual);
                var check=new CheckBox{Content=CtrlAssignmentView.CardLabel(catalog,document,visual,owner),Tag=owner,IsChecked=CtrlAssignmentView.IsAssigned(ctrl.Mask,owner),Foreground=TextBrush,Margin=new Thickness(0,0,16,10)};
                check.Click+=(_,_)=>Guard(()=>Edit(d=>CtrlAssignmentView.SetAssigned(d,ctrl.Slot,owner,check.IsChecked==true)));
                flow.Children.Add(check);
            }
            block.Children.Add(flow);p.Children.Add(block);
        }
        return p;
    }
    UIElement Comparison()
    {
        var p=Section(UiText.T("Cambios locales"),UiText.T("Comparación con el archivo abierto originalmente."));var original=new PresetDocument(current!.Original);var doc=current.Document;
        var lines=new List<string>();if(original.Name!=doc.Name)lines.Add(UiText.T($"Nombre: {original.Name} → {doc.Name}"));if(original.Volume!=doc.Volume)lines.Add(UiText.T($"Volumen: {original.Volume} → {doc.Volume}"));if(original.Tempo!=doc.Tempo)lines.Add($"Tempo: {original.Tempo} → {doc.Tempo}");
        if(!original.Chain.SequenceEqual(doc.Chain))lines.Add(UiText.T("Orden de bloques modificado"));
        if(original.Author!=doc.Author)lines.Add(UiText.T($"Autor: {original.Author} → {doc.Author}"));if(original.Notes!=doc.Notes)lines.Add(UiText.T($"Notas: {original.Notes} → {doc.Notes}"));
        if(!original.RoutingRaw.SequenceEqual(doc.RoutingRaw))lines.Add($"Send/return: {original.RoutingRaw[0]}/{original.RoutingRaw[1]} → {doc.RoutingRaw[0]}/{doc.RoutingRaw[1]}");
        for(int i=0;i<11;i++){var a=original.GetEffect(i);var b=doc.GetEffect(i);if(a.Enabled!=b.Enabled)lines.Add($"{PresetDocument.Modules[i]}: {(b.Enabled?UiText.T("activado"):UiText.T("desactivado"))}");for(int n=0;n<15;n++)if(BitConverter.SingleToInt32Bits(a.Parameters[n])!=BitConverter.SingleToInt32Bits(b.Parameters[n]))lines.Add(UiText.T($"{PresetDocument.Modules[i]} · parámetro {n+1}: {a.Parameters[n]:R} → {b.Parameters[n]:R}"));}
        byte[] bytes=doc.ToBytes();int count=Enumerable.Range(0,bytes.Length-4).Count(i=>bytes[i]!=current.Original[i]);
        if(count==0)lines.Add(UiText.T("Sin cambios."));else lines.Add(UiText.T($"\n{count} bytes de contenido modificados. Checksum actualizado al exportar."));
        if(lines.Count==1&&count>0)lines.Insert(0,UiText.T("Cambios en asignaciones u otros campos conocidos."));
        foreach(string line in lines){var item=Text(line);item.Margin=new Thickness(0,0,0,9);p.Children.Add(item);}return p;
    }
    UIElement Info()
    {
        var p=Section(UiText.T("Detalles del archivo"),UiText.T("Los datos desconocidos se preservan. El tamaño no se utiliza para decidir si un preset es de fábrica o de usuario."));
        p.Children.Add(Text(current!.Path,13,FontWeights.Normal,Muted));p.Children.Add(Text(UiText.T($"\n{current.Original.Length} bytes · {current.Document.Records.Count} registros · checksum válido")));
        if(current.DeviceSnapshot)p.Children.Add(Text(UiText.T("\nArchivo local generado desde una lectura MIDI. No es una exportación realizada por el editor oficial."),13,FontWeights.Normal,Muted));
        p.Children.Add(Text(UiText.T($"\nSend/return: bytes conservados {Convert.ToHexString(current.Document.RoutingRaw)}"),13,FontWeights.Normal,Muted));
        p.Children.Add(Text(UiText.T("\nEditor Stock / MX42. Las operaciones en vivo se verifican por lectura. Guardar conserva el preset y sus Scenes en la GP-200."),13,FontWeights.Normal,Muted));
        return p;
    }
    void Edit(Action<PresetDocument> action)
    {
        if(current==null||loadingLibrary)return;byte[] before=(current==liveEntry&&desiredLive!=null?desiredLive:current.Document).ToBytes();var candidate=new PresetDocument(before);action(candidate);Mx42NamLimit.Validate(candidate);if(catalog.IsMx42&&current==liveEntry&&live!=null)Mx42Policy.RequireTransition(new PresetDocument(before),candidate);
        if(candidate.ToBytes().SequenceEqual(before))return;
        if(current==liveEntry&&live!=null){QueueLive(candidate);return;}
        current.Undo.Push(before);current.Redo.Clear();current.Document=candidate;RefreshLibrary();if(!sliderGesture)Render();else renderQueued=true;status.Text=UiText.T("Cambio aplicado a la copia local. Puedes deshacerlo o exportar otro archivo.");
    }
    void History(bool redo)
    {
        if(current==null)return;var from=redo?current.Redo:current.Undo;var to=redo?current.Undo:current.Redo;if(from.Count==0)return;
        if(current==liveEntry&&live!=null){_=CommitLive(current,new PresetDocument(from.Peek()),redo);return;}
        Mx42NamLimit.Validate(new PresetDocument(from.Peek()));
        to.Push(current.Document.ToBytes());current.Document=new(from.Pop());RefreshLibrary();Render();status.Text=redo?UiText.T("Cambio rehecho."):UiText.T("Cambio deshecho.");
    }
    async Task TryAutoConnect()
    {
        if(AppPreferences.ProfileSelectionRequired||!autoConnect||devicePanelOpen||live!=null||liveBusy||livePump||DateTime.UtcNow<nextConnect)return;
        nextConnect=DateTime.UtcNow.AddSeconds(3);
        if(ReadOnlyMidi.IsDeviceAvailable())await ToggleLive(true);
    }
    async Task ToggleLive(bool automatic=false)
    {
        if(liveBusy)return;
        if(live!=null){autoConnect=false;DeviceSession.Current.Reset();live=null;liveEntry=null;liveButton.Content=UiText.T("Conectar · edición en vivo");Title=UiText.T("GP200 Replica · Editor local");status.Text=UiText.T("Edición en vivo desconectada. Los cambios del preset activo permanecen en la pedalera; no se han guardado en memoria.");return;}
        liveBusy=true;IsEnabled=false;status.Text=UiText.T("Conectando y leyendo el preset activo…");
        try
        {
            live=await LiveEditing.ConnectAsync();autoConnect=true;OpenSnapshot(live.Baseline);liveEntry=current;liveEntry!.Undo.Clear();liveEntry.Redo.Clear();
            catalog.UpdateUserIrNames(IrService.Catalog(await DeviceMidi.ReadCatalogAsync(0x1009)));
            catalog.UpdateSnapToneNames(SnapToneSlots.Catalog(await DeviceMidi.ReadCatalogAsync(0x1012)));
            Render();
            liveButton.Content=UiText.T("Desconectar edición en vivo");Title=UiText.T("GP200 Replica · GP-200 conectada");
            await LoadDeviceLibrary();
            ScrollActivePresetToTop();
            status.Text=catalog.IsMx42?"MX42 · Live edits use negotiated USB capabilities and readback. Local inventory alone does not identify installed models. STORE is separate.":UiText.T("EN VIVO · Parámetros, bloques, cadena y asignaciones se envían y se verifican. Guardar en GP-200 es una acción separada.");
        }
        catch(Exception error){live=null;liveEntry=null;status.Text=error.Message;if(!automatic)UiDialogs.Show(this,error.Message,UiText.T("Conexión GP-200"));}
        finally{liveBusy=false;IsEnabled=true;}
    }
    void QueueLive(PresetDocument candidate)
    {
        devicePollSchedule.Activity(DateTime.UtcNow);
        liveEdits.Validate(live!,candidate);liveEdits.Queue(candidate);if(!livePump)_=PumpLive();
    }
    async Task PumpLive()
    {
        liveBusy=true;var entry=liveEntry!;
        try
        {
            await liveEdits.RunAsync(live!,entry,
                ()=>status.Text=UiText.T("Enviando edición en tiempo real…"),
                ()=>status.Text=UiText.T("GP-200 · Edición confirmada por lectura. Pendiente de guardar en memoria."));
            desiredLive=null;RefreshLibrary();if(current==entry){if(!sliderGesture)Render();else renderQueued=true;}
        }
        catch(Exception error){pendingLive=desiredLive=null;live=null;liveEntry=null;liveButton.Content=UiText.T("Conectar · edición en vivo");Title=UiText.T("GP200 Replica · Editor local");status.Text=error.Message;UiDialogs.Show(this,error.Message,UiText.T("Edición interrumpida · vuelve a conectar"));}
        finally{liveBusy=false;}
    }
    async Task CommitLive(LibraryEntry entry,PresetDocument candidate,bool? redo)
    {
        if(liveBusy)return;
        // Validate the whole change before disabling the UI or sending anything.
        try{liveEdits.Validate(live!,candidate);}catch(Exception e){status.Text=e.Message;UiDialogs.Show(this,e.Message,UiText.T("Edición en vivo"));return;}
        liveBusy=true;IsEnabled=false;status.Text=UiText.T("Enviando y verificando edición en GP-200…");
        try
        {
            await liveEdits.CommitAsync(live!,entry,candidate,redo);RefreshLibrary();Render();status.Text=UiText.T("GP-200 · Edición confirmada por lectura del preset activo. Sin guardar en memoria.");
        }
        catch(Exception error)
        {
            live=null;liveEntry=null;liveButton.Content=UiText.T("Conectar · edición en vivo");Title=UiText.T("GP200 Replica · Editor local");
            status.Text=error.Message;UiDialogs.Show(this,error.Message,UiText.T("Edición interrumpida · vuelve a conectar"));
        }
        finally{liveBusy=false;IsEnabled=true;}
    }
    async void Export()
    {
        if(current==null)return;
        try{Mx42NamLimit.Validate(current.Document);}catch(Exception e){UiDialogs.Show(this,e.Message,"Export");return;}
        if(CatalogRuntime.Current.IsMx42&&(!catalog.IsMx42||Mx42Integration.Supports(Mx42Capability.SceneSnapshot|Mx42Capability.SceneRestore|Mx42Capability.PresetAdmission))&&current.DeviceSlot is int slot)
        {
            if(liveBusy||livePump||loadingLibrary)return;
            var sceneDialog=new SaveFileDialog{Filter="Custom preset with Scenes|*.gpscene",FileName=BankService.Position(slot)+".gpscene"};
            if(sceneDialog.ShowDialog(this)!=true)return;
            liveBusy=true;IsEnabled=false;
            try{var bundle=await new Mx42PresetTransactions("export").ExportAsync(slot,true);bundle.Save(sceneDialog.FileName);status.Text="Preset and Scenes exported: "+sceneDialog.FileName;}
            catch(Exception e){status.Text=e.Message;UiDialogs.Show(this,e.Message,"Export Scenes");}
            finally{liveBusy=false;IsEnabled=true;}return;
        }
        string baseName=current.DeviceSnapshot?string.Concat(current.Document.Name.Select(c=>Path.GetInvalidFileNameChars().Contains(c)?'_':c)):Path.GetFileNameWithoutExtension(current.Path);
        var entry=current;
        var dialog=new SaveFileDialog{Filter=entry.SceneFile!=null?"Custom preset with Scenes|*.gpscene|PRST (without Scenes)|*.prst":UiText.Filter("GP-200 preset (*.prst)|*.prst"),FileName=baseName+"-replica",OverwritePrompt=true,AddExtension=true};
        if(dialog.ShowDialog(this)!=true)return;
        try
        {
            if(File.Exists(dialog.FileName))throw new IOException(UiText.T("Elige un nombre nuevo para conservar los archivos existentes."));
            if(entry.SceneFile!=null&&dialog.FilterIndex==1)
            {
                if(!dialog.FileName.EndsWith(".gpscene",StringComparison.OrdinalIgnoreCase))throw new IOException("Use .gpscene for a preset with Scenes.");
                entry.SceneFile.Export(entry.Document,dialog.FileName);
                status.Text="Preset and Scenes exported: "+dialog.FileName;
                return;
            }
            if(!dialog.FileName.EndsWith(".prst",StringComparison.OrdinalIgnoreCase))throw new IOException("Use .prst for a preset without Scenes.");
            byte[] bytes=entry.Document.ToBytes();using(var stream=new FileStream(dialog.FileName,FileMode.CreateNew,FileAccess.Write,FileShare.None))stream.Write(bytes);
            status.Text=catalog.IsMx42?"MX42 current snapshot exported WITHOUT SC10/Scenes/BASE bank: "+dialog.FileName:UiText.T($"Copia exportada: {dialog.FileName}");
        }
        catch(Exception e){status.Text=e.Message;UiDialogs.Show(this,e.Message,"Export");}
    }
}

