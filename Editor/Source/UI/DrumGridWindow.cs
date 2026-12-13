using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Gp200.Replica;

internal sealed class DrumGridWindow : Window
{
    static string L(string en, string es) => UiText.Language == "es" ? es : en;
    static readonly string Factory = Path.Combine(AppContext.BaseDirectory, "Data", "factory.gpdrums");
    const int Step = 30; // One sixteenth at 120 ticks per quarter.
    const int CellWidth = 24, CellHeight = 21, CellGap = 2;
    static readonly string[] Instruments = ["E-Kick", "Kick", "Rim / Snare", "E-Snare", "Clap", "Snare", "Closed Hi-Hat", "Open Hi-Hat", "Ride"];
    readonly ComboBox patterns = new(), voices = new();
    readonly ComboBox meter = new(){Width=76}, bars = new(){Width=66};
    readonly WrapPanel timing = new(){Margin=new(0,4,0,4)};
    readonly TextBox tempo = new(){Width=54,MaxLength=3,TextAlignment=TextAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center};
    int currentBpm;
    readonly TextBlock lengthPreview = new(){VerticalAlignment=VerticalAlignment.Center,Margin=new(10,0,0,0),Foreground=Brushes.Turquoise};
    readonly TextBox tick = new(){Width=65}, value = new(){Width=50};
    readonly WrapPanel edit = new();
    readonly StackPanel rows = new(), labels = new();
    readonly TextBlock info = new();
    readonly DrumLive device = new();
    readonly WrapPanel bar = new();
    readonly Button play = new(), stop = new(), save = new();
    readonly TextBlock connection = new(){TextWrapping=TextWrapping.Wrap,Margin=new(0,6,0,2)};
    DrumSnapshot? active;
    bool busy, pending;
    readonly ScrollViewer scroll = new(){HorizontalScrollBarVisibility=ScrollBarVisibility.Auto, VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    DrumPattern[] bank = DrumBank.Load(Factory);
    readonly int[] lengths;
    DrumPattern Pattern => bank[patterns.SelectedIndex];
    int selected = -1;
    readonly HashSet<int> edited = [];
    bool initialized;

    internal DrumGridWindow(int initial)
    {
        lengths = bank.Select(p => p.Duration).ToArray();
        EditorWindow.StyleDialog(this);
        Width=1000; Height=520; MinWidth=600; MinHeight=420; WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var root=new DockPanel{Margin=new(12)};
        Content=root;
        var top=new StackPanel();
        DockPanel.SetDock(top,Dock.Top); root.Children.Add(top);
        top.Children.Add(bar);
        patterns.ItemsSource=DeviceSettings.DrumPatterns.Select((name,i)=>$"{i+1:00} · {name}").ToArray();
        patterns.SelectedIndex=Math.Clamp(initial,0,bank.Length-1);
        bar.Children.Add(patterns);
        foreach(var button in new[]{play,stop,save})
        {
            button.Margin=new(6,0,0,0);
            button.Padding=new(12,4,12,4);
            bar.Children.Add(button);
        }
        play.Content=L("Play","Reproducir");
        stop.Content=L("Stop","Parar");
        save.Content=L("Save bank","Guardar banco");
        play.Click+=(_,_)=>_ = Run(()=>Playback(true));
        stop.Click+=(_,_)=>_ = Run(()=>Playback(false));
        save.Click+=(_,_)=>_ = Run(WriteBank);
        top.Children.Add(connection);
        top.Children.Add(timing);
        meter.ItemsSource=new[]{4,8}.SelectMany(unit=>Enumerable.Range(1,12).Select(n=>new DrumMeter(n,unit))).ToArray();
        bars.ItemsSource=Enumerable.Range(1,DrumMeter.MaxBars).ToArray();
        Field(timing,L("Meter","Compás"),meter);
        Field(timing,L("Bars","Compases"),bars);
        ActionButton(timing,L("Set length","Aplicar duración"),SetLength);
        timing.Children.Add(lengthPreview);
        var bpm=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(14,0,0,0)};
        timing.Children.Add(bpm);
        bpm.Children.Add(new TextBlock{Text="Tempo (BPM)",Margin=new(4,0,4,0),VerticalAlignment=VerticalAlignment.Center});
        ActionButton(bpm,"−",()=>ChangeTempo(-1));
        tempo.Margin=new(4,0,0,0);
        tempo.ToolTip=L("40–250 BPM · Enter to apply","40–250 BPM · Intro para aplicar");
        bpm.Children.Add(tempo);
        ActionButton(bpm,"+",()=>ChangeTempo(1));
        tempo.PreviewKeyDown+=(_,e)=>{
            if(e.Key is not (Key.Enter or Key.Up or Key.Down or Key.Escape))return;
            e.Handled=true;
            if(e.Key==Key.Escape)tempo.Text=currentBpm.ToString();
            else ChangeTempo(e.Key==Key.Up?1:e.Key==Key.Down?-1:0);
        };
        tempo.LostKeyboardFocus+=(_,e)=>{
            if(e.NewFocus is not Button button || button.Parent!=bpm)ChangeTempo(0);
        };
        meter.SelectionChanged+=(_,_)=>PreviewLength();
        bars.SelectionChanged+=(_,_)=>PreviewLength();
        top.Children.Add(new TextBlock{Text=L("Left-click to add or remove a hit. Right-click to edit.","Clic izquierdo para añadir o quitar un golpe. Clic derecho para editar."),TextWrapping=TextWrapping.Wrap,Margin=new(0,8,0,8)});
        top.Children.Add(edit);
        voices.ItemsSource=Instruments;
        voices.Width=128;
        Field(edit,L("Instrument","Instrumento"),voices); Field(edit,"Tick",tick); Field(edit,L("Value","Valor"),value);
        ActionButton(edit,L("Apply","Aplicar"),Apply);
        ActionButton(edit,L("Delete hit","Quitar golpe"),()=>{Pattern.Hits.RemoveAt(selected); selected=-1; Changed();});
        DockPanel.SetDock(info,Dock.Bottom); root.Children.Add(info);
        var grid=new DockPanel();
        var names=new ScrollViewer{Content=labels,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Width=110,IsHitTestVisible=false};
        DockPanel.SetDock(names,Dock.Left);grid.Children.Add(names);
        scroll.ScrollChanged+=(_,e)=>{
            names.Height=e.ViewportHeight;
            names.VerticalAlignment=VerticalAlignment.Top;
            names.ScrollToVerticalOffset(e.VerticalOffset);
        };
        scroll.Content=rows; grid.Children.Add(scroll);root.Children.Add(grid);
        patterns.SelectionChanged+=(_,_)=>{
            if(!busy && patterns.SelectedIndex>=0)
                _=Run(()=>LoadPattern(patterns.SelectedIndex));
        };
        Closing+=(_,e)=>e.Cancel=busy||!CanDiscard();
        Title=L("Drum grid","Editor de ritmos")+" · GP-200";
        bar.IsEnabled=timing.IsEnabled=scroll.IsEnabled=edit.IsEnabled=false;
        Loaded+=(_,_)=>_ = Run(()=>LoadPattern(null));
    }

    static void Field(Panel panel,string name,Control input)
    {
        panel.Children.Add(new TextBlock{Text=name,Margin=new(6),VerticalAlignment=VerticalAlignment.Center});
        panel.Children.Add(input);
    }

    void ChangeTempo(int delta)
    {
        if(busy || active==null)return;
        if(!int.TryParse(tempo.Text,out int value) || value is <40 or >250)
        {
            tempo.Text=currentBpm.ToString();
            connection.Foreground=Brushes.SandyBrown;
            connection.Text=L("Enter a tempo from 40 to 250 BPM.","Introduce un tempo de 40 a 250 BPM.");
            return;
        }
        int next=Math.Clamp(value+delta,40,250);
        if(next==currentBpm){tempo.Text=currentBpm.ToString();return;}
        _=Run(async()=>{
            var settings=await DeviceSettings.ApplyAsync(DeviceSettings.SetDrum(2,next));
            currentBpm=settings.Drum(2);
            tempo.Text=currentBpm.ToString();
            Status();
        });
    }

    void PreviewLength()
    {
        if(patterns.SelectedIndex<0 || meter.SelectedItem is not DrumMeter m || bars.SelectedItem is not int count)return;
        int ticks=m.BarTicks*count;
        lengthPreview.Text=(ticks==Pattern.Duration?"":$"{Pattern.Duration} → ")+$"{ticks} ticks";
    }

    void SetLength()
    {
        if(busy || meter.SelectedItem is not DrumMeter m || bars.SelectedItem is not int count)return;
        int slot=patterns.SelectedIndex;
        var next=Pattern.Resize(m,count,slot,lengths[slot]);
        if(next.Duration==Pattern.Duration && next.Meter==Pattern.Meter)return;
        try
        {
            if(active!=null)device.RequireLengthSupport(next.Meter.HasValue);
            DrumLive.Encode(next);
        }
        catch(Exception ex){Alert(ex.Message);return;}
        int removed=Pattern.Hits.Count-next.Hits.Count;
        if(removed>0 && MessageBox.Show(this,
            L($"Shortening the pattern removes {removed} hits beyond the new end. Continue?",
              $"Al acortar el patrón se eliminarán {removed} golpes fuera del nuevo final. ¿Continuar?"),
            Title,MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)
        {ShowLength();return;}
        bank[slot]=next;selected=-1;
        scroll.ScrollToLeftEnd();
        Changed();
    }

    void ShowLength()
    {
        var m=Pattern.Meter??DrumMeter.Factory(patterns.SelectedIndex);
        meter.SelectedItem=m;
        bars.SelectedItem=Math.Max(1,(Pattern.Duration+m.BarTicks/2)/m.BarTicks);
        PreviewLength();
    }

    static void ActionButton(Panel panel,string name,Action action)
    {
        var b=new Button{Content=name,Margin=new(4,0,0,0),Padding=new(8,3,8,3)};
        b.Click+=(_,_)=>action(); panel.Children.Add(b);
    }

    bool CanDiscard()=>edited.Count==0 || MessageBox.Show(this,
        L("Close without saving the bank to the GP-200? The active pattern stays in RAM until you change rhythms.",
          "¿Cerrar sin guardar el banco en la GP-200? El patrón activo seguirá en RAM hasta cambiar de ritmo."),
        Title,MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;

    void Alert(string text)=>MessageBox.Show(this,text,Title);

    void Track(int slot,byte[] bytes)
    {
        if(device.Differs(slot,bytes))edited.Add(slot);else edited.Remove(slot);
        Title=L("Drum grid","Editor de ritmos")+" · GP-200"+(edited.Count==0?"":" *");
    }

    void Status(string? message=null)
    {
        connection.Foreground=Brushes.Turquoise;
        connection.Text=message??(!device.HasBank
            ? L("GP-200 · Temporary edits only. Saving requires Drum Bank firmware.",
                "GP-200 · Edición temporal. Guardar requiere el firmware Drum Bank.")
            : edited.Count==0 ? L("GP-200 · Up to date","GP-200 · Al día")
            : L($"GP-200 · Unsaved patterns: {edited.Count}",$"GP-200 · Patrones sin guardar: {edited.Count}")+
              (active?.Playing==true?L(" · Stop before saving."," · Para la batería antes de guardar."):""));
    }

    void Changed()
    {
        if(active==null)return;
        try { Track(active.Slot,DrumLive.Encode(Pattern)); }
        catch(InvalidDataException ex)
        {
            bank[active.Slot]=Decode(active);
            Track(active.Slot,active.Bytes);
            selected=-1;pending=false;Draw();Alert(ex.Message);return;
        }
        Draw();
        pending=true;
        if(!busy)_=Run(SendChanges,allowEdits:true);
    }

    async Task Run(Func<Task> action, bool allowEdits=false)
    {
        if(busy)return;
        busy=true;
        bar.IsEnabled=timing.IsEnabled=false;
        if(!allowEdits)scroll.IsEnabled=edit.IsEnabled=false;
        try{await action();}
        catch(Exception ex)
        {
            pending=false;active=null;selected=-1;
            patterns.SelectedIndex=-1;
            rows.Children.Clear();labels.Children.Clear();
            info.Text=lengthPreview.Text="";
            connection.Foreground=Brushes.SandyBrown;
            connection.Text=ex.Message+L(" Select a pattern to reconnect."," Elige un patrón para reconectar.");
        }
        finally
        {
            busy=false;
            bar.IsEnabled=true;
            timing.IsEnabled=scroll.IsEnabled=active!=null;
            edit.IsEnabled=active!=null && selected>=0;
            play.IsEnabled=active?.Playing==false;
            stop.IsEnabled=active?.Playing==true;
            save.IsEnabled=device.HasBank && edited.Count>0 && active?.Playing==false;
        }
    }

    DrumPattern Decode(DrumSnapshot snapshot)
    {
        var pattern=DrumBank.DecodePattern(snapshot.Bytes);
        if(!pattern.ValidLength(lengths[snapshot.Slot]))
            throw new InvalidDataException(L("Unexpected loop duration.","Duración de bucle inesperada."));
        return pattern;
    }

    async Task LoadPattern(int? requested)
    {
        connection.Foreground=Brushes.LightGray;
        connection.Text=L("Loading from GP-200…","Cargando desde la GP-200…");
        var current=active??await device.Connect();
        if(!initialized)
        {
            if(device.SupportsBank)
            {
                bank=await device.ReadBank(lengths,s=>connection.Text=s);
                current=await device.Connect();
            }
            initialized=true;
        }
        if(requested is int target && current.Slot!=target)
            (current,currentBpm)=await device.Select(target);
        else currentBpm=(await DeviceSettings.ReadAsync()).Drum(2);
        tempo.Text=currentBpm.ToString();
        int slot=current.Slot;
        var incoming=Decode(current);
        if(edited.Contains(slot))
        {
            // The pedal only keeps the active pattern in RAM. Reapply this
            // slot's unsaved edits when the user explicitly returns to it.
            current=await device.Write(current,DrumLive.Encode(bank[slot]));
        }
        else
        {
            bank[slot]=incoming;
            if(device.HasBank)Track(slot,current.Bytes);
        }
        active=current;
        patterns.SelectedIndex=slot;
        selected=-1;
        scroll.ScrollToLeftEnd();
        Draw();
        Status();
    }

    async Task WriteBank()
    {
        bool Confirm(int changed)=>MessageBox.Show(this,
            L($"Save the bank permanently on the GP-200? Changed patterns: {changed}. Keep the GP-200 on.",
              $"¿Guardar el banco de forma permanente en la GP-200? Patrones modificados: {changed}. No apagues la GP-200."),
            Title,MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;
        if(!await device.WriteBank(bank,lengths,Confirm,s=>connection.Text=s)){Status();return;}
        edited.Clear();
        active=null; // A bank commit advances the active RAM revision.
        await LoadPattern(null);
        if(edited.Count==0)Status(L("GP-200 · Bank saved and verified","GP-200 · Banco guardado y verificado"));
    }

    async Task Playback(bool on)
    {
        var before=active!;
        bool playing=await device.Play(before,on);
        active=before with{Playing=playing};
        Status();
    }

    async Task SendChanges()
    {
        while(pending)
        {
            pending=false;
            active=await device.Write(active!,DrumLive.Encode(Pattern));
        }
        Status();
    }

    void Apply()
    {
        if(!int.TryParse(tick.Text,out int t)||t<0||t>=Pattern.Duration||
           !int.TryParse(value.Text,out int v)||v is <0 or >127||voices.SelectedIndex<0)
        { Alert($"Tick: 0–{Pattern.Duration-1}   ·   {L("Value","Valor")}: 0–127");return;}
        var hit=new DrumHit(t,DrumBank.Voices[voices.SelectedIndex],v);
        if(Pattern.Hits[selected]!=hit){Pattern.Hits[selected]=hit;Changed();}
    }

    void Draw()
    {
        var p=Pattern;
        ShowLength();
        info.Text=$"{p.Duration} ticks   ·   {L("Hits","Golpes")}: {p.Hits.Count}   ·   1/16 = {Step} ticks";
        edit.IsEnabled=selected>=0;
        var hit=selected>=0?p.Hits[selected]:null;
        voices.SelectedIndex=hit==null?-1:Array.IndexOf(DrumBank.Voices,hit.Voice);
        tick.Text=hit?.Tick.ToString()??""; value.Text=hit?.Value.ToString()??"";
        var groups=p.Hits.Select((h,i)=>(h,i)).ToLookup(x=>(x.h.Voice,x.h.Tick/Step),x=>x.i);
        rows.Children.Clear();labels.Children.Clear();
        var header=Row(L("Bar.Beat","Compás.Tiempo"));
        int columns=(p.Duration+Step-1)/Step;
        var signature=p.Meter??DrumMeter.Factory(patterns.SelectedIndex);
        for(int col=0;col<columns;col++)
        {
            int t=col*Step, phase=t%signature.BarTicks;
            string label=t+Step>p.Duration && phase==0?$"+{p.Duration-t}":
                phase%signature.BeatTicks==0?$"{t/signature.BarTicks+1}.{phase/signature.BeatTicks+1}":"·";
            header.Children.Add(new TextBlock{Width=CellWidth+CellGap,Text=label,FontSize=label.Length>4?9:10,TextAlignment=TextAlignment.Center,
                Foreground=phase==0?Brushes.Turquoise:Brushes.WhiteSmoke});
        }
        foreach(int voice in DrumBank.Voices)
        {
            var row=Row(Instruments[Array.IndexOf(DrumBank.Voices,voice)]);
            for(int col=0;col<columns;col++)
            {
                int start=col*Step;
                var indices=groups[(voice,col)].ToArray();
                var cell=new Button{Width=CellWidth,Height=CellHeight,MinHeight=0,Margin=new(CellGap/2.0),Padding=new(0),
                    Content=indices.Length switch{0=>"",1=>"●",_=>indices.Length.ToString()},
                    ToolTip=indices.Length==0?$"Tick {start}":string.Join(", ",indices.Select(i=>$"{p.Hits[i].Tick} ({p.Hits[i].Value})"))};
                if(indices.Length>0)cell.Background=indices.Contains(selected)?Brushes.Teal:Brushes.DarkSlateGray;
                void Choose(int index,bool remove)
                {
                    if(remove){p.Hits.RemoveAt(index);selected=-1;Changed();}
                    else{selected=index;Draw();}
                }
                void Pick(bool remove)
                {
                    if(indices.Length==1){Choose(indices[0],remove);return;}
                    var menu=EditorWindow.DarkContextMenu(this);
                    foreach(int index in indices)
                    {
                        var verb=remove?L("Remove","Quitar"):L("Edit","Editar");
                        var item=new MenuItem{Header=$"{verb} · Tick {p.Hits[index].Tick} · {p.Hits[index].Value}"};
                        item.Click+=(_,_)=>Choose(index,remove);menu.Items.Add(item);
                    }
                    menu.PlacementTarget=cell;menu.IsOpen=true;
                }
                cell.Click+=(_,_)=>
                {
                    if(indices.Length==0){p.Hits.Add(new(start,voice,100));selected=p.Hits.Count-1;Changed();return;}
                    Pick(true);
                };
                if(indices.Length>0)cell.MouseRightButtonUp+=(_,e)=>{e.Handled=true;Pick(false);};
                row.Children.Add(cell);
            }
        }
    }

    StackPanel Row(string label)
    {
        var row=new StackPanel{Orientation=Orientation.Horizontal,Height=rows.Children.Count==0?19:CellHeight+CellGap};
        labels.Children.Add(new Border{Height=row.Height,Child=new TextBlock{Text=label,VerticalAlignment=VerticalAlignment.Center}});
        rows.Children.Add(row);return row;
    }
}
