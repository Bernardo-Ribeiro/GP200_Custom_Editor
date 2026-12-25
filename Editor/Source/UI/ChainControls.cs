using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
namespace Gp200.Replica;
public sealed partial class EditorWindow
{
    readonly CheckBox enableChain=new(){Content="Enable CHAIN",Margin=new Thickness(12,0,2,0),VerticalAlignment=VerticalAlignment.Center};
    readonly ContentControl chainOptions=new();
    readonly Dictionary<LibraryEntry,int> nativeChainModes=[];
    readonly Dictionary<LibraryEntry,int> chainSplits=[];
    static string ChainText(string en,string es)=>UiText.L(en,es,en switch
    {
        "Drop here"=>"Arraste aqui",
        "Enable independent A/B routing. Save to retain changes."=>"Ativa as rotas paralelas A/B. Salve para manter as alterações.",
        "Legacy BLEND · the first BLEND edit separates it from VOL."=>"BLEND legado · a primeira edição separa do VOL.",
        "BLEND: 0 = A, 50 = centre, 100 = B. ALIGN: + delays A / − delays B (stereo samples). Drag blocks between IN, A, B and OUT to change routing."=>"BLEND: 0 = A, 50 = centro, 100 = B. ALIGN: + atrasa A / − atrasa B. Arraste os blocos entre IN, A, B e OUT para mudar as rotas.",
        "FX Loop changed. Save to apply to the GP-200."=>"FX Loop alterado. Salve para aplicar na GP-200.",
        "Routing matches the preset."=>"O roteamento corresponde ao preset.",
        _=>es
    });
    BranchPan? branchPan;
    LiveEditing? panSession;
    void AddBranchPan(Panel panel,LibraryEntry entry,LiveEditing session,BranchPan pan,int branch)
    {
        int initial=branch==0?pan.A:pan.B;
        var group=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,18,4)};
        var label=Text(branch==0?"Pan A":"Pan B",11);label.Width=48;group.Children.Add(label);
        var slider=new Slider{Minimum=-100,Maximum=100,Value=initial,TickFrequency=1,IsSnapToTickEnabled=true,Width=125};
        var number=Text(initial.ToString(),12);number.Width=32;number.Margin=new Thickness(7,0,0,0);
        slider.ValueChanged+=(_,_)=>number.Text=((int)slider.Value).ToString();
        bool dragging=false;
        async Task Commit()
        {
            int value=(int)slider.Value;
            if(value==initial||liveBusy||livePump||current!=entry||liveEntry!=entry||live!=session)return;
            liveBusy=true;chainOptions.IsEnabled=false;
            try{
                var result=await session.SetBranchPanAsync(pan.Slot,branch,value);
                if(live==session&&liveEntry==entry){branchPan=result;entry.PanDirty=true;RefreshLibrary();}
            }catch(Exception error){branchPan=null;status.Text=error.Message;}
            finally{liveBusy=false;chainOptions.IsEnabled=true;Render();}
        }
        slider.PreviewMouseLeftButtonDown+=(_,_)=>{dragging=true;sliderGesture=true;};
        async void Finish(){if(!dragging)return;dragging=false;sliderGesture=false;await Commit();}
        slider.AddHandler(Mouse.PreviewMouseUpEvent,new MouseButtonEventHandler((_,_)=>Finish()),true);
        slider.LostMouseCapture+=(_,_)=>Finish();
        slider.KeyUp+=async(_,_)=>await Commit();
        slider.Unloaded+=(_,_)=>{if(dragging){dragging=false;sliderGesture=false;}};
        group.Children.Add(slider);group.Children.Add(number);panel.Children.Add(group);
    }
    void SetupChainControls()
    {
        enableChain.Style=(Style)FindResource("ChainToggle");enableChain.FontSize=12;
        enableChain.ToolTip=ChainText("Enable independent A/B routing. Save to retain changes.","Activa las ramas A/B. Guardar conserva los cambios.");
        enableChain.Click+=(_,_)=>Guard(()=>
        {
            if(current==null)return;
            var p=current.Document;bool next=!ChainRouting.Enabled(p.FxLoopMode);
            int split=Math.Clamp(chainSplits.GetValueOrDefault(current,ChainRouting.Boundary(p)),p.RoutingRaw[0],p.RoutingRaw[1]);
            Edit(d=>ChainRouting.SetEnabled(d,next,split,nativeChainModes.GetValueOrDefault(current,0)));
        });
    }
    void RenderChainControls()
    {
        bool supported=CatalogRuntime.Current.IsMx42||catalog.IsMx42;
        enableChain.Visibility=catalog.IsMx42?Visibility.Visible:Visibility.Collapsed;
        enableChain.IsEnabled=supported&&!(catalog.IsMx42&&current==liveEntry&&live!=null&&!Mx42ChainUsb.Available)&&current!=null&&(!current.DeviceSlot.HasValue||current==liveEntry&&live!=null)&&!liveBusy&&!livePump&&!loadingLibrary&&!devicePanelOpen;
        chainOptions.Content=null;chainOptions.Visibility=Visibility.Collapsed;
        if(current==null){enableChain.IsChecked=false;return;}
        var doc=current.Document;bool on=ChainRouting.Enabled(doc.FxLoopMode);enableChain.IsChecked=on;
        if(doc.FxLoopMode is 0 or 1)nativeChainModes[current]=doc.FxLoopMode;
        if(ChainRouting.Extended(doc.FxLoopMode))chainSplits[current]=ChainRouting.Boundary(doc);
        if(!supported||!on)return;
        chainOptions.Visibility=Visibility.Visible;
        var panel=new StackPanel{Margin=new Thickness(4,2,4,4),IsEnabled=!(catalog.IsMx42&&current==liveEntry&&live!=null&&!Mx42ChainUsb.Available)};
        if(!panel.IsEnabled)panel.ToolTip="The connected MX42 firmware does not advertise the CHAIN USB extension.";
        var sound=new WrapPanel();panel.Children.Add(sound);
        if(!ChainRouting.Independent(doc))panel.Children.Add(Text(ChainText("Legacy BLEND · the first BLEND edit separates it from VOL.","BLEND heredado · el primer cambio de BLEND lo separa de VOL."),10,brush:Muted));
        void Parameter(string label,double min,double max,double value,Action<PresetDocument,double> set,double reset)
        {
            var group=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,18,4)};var title=Text(label,11);title.Width=48;group.Children.Add(title);
            var slider=new Slider{Minimum=min,Maximum=max,Value=value,TickFrequency=1,IsSnapToTickEnabled=true,Width=170,Tag="chain-"+label};
            var number=Text(((int)value).ToString(),12);number.Width=30;number.Margin=new Thickness(7,0,0,0);slider.ValueChanged+=(_,e)=>number.Text=((int)e.NewValue).ToString();
            slider.PreviewMouseDoubleClick+=(_,e)=>{slider.Value=reset;e.Handled=true;};AddDelayedSlider(slider,v=>Edit(d=>set(d,v)));group.Children.Add(slider);group.Children.Add(number);sound.Children.Add(group);
        }
        Parameter("BLEND",0,100,Math.Clamp(ChainRouting.Blend(doc),0,100),(d,v)=>ChainRouting.SetBlend(d,(float)v),50);
        var alignment=ChainRouting.Alignment(doc);Parameter("ALIGN",-32,32,alignment.frames,(d,v)=>ChainRouting.SetAlignment(d,(int)v,ChainRouting.Alignment(d).inverted),0);
        var phase=new CheckBox{Content="PHASE B · invert",IsChecked=alignment.inverted,Style=(Style)FindResource("ChainToggle"),FontSize=11,Margin=new Thickness(0,0,0,4),Tag="chain-phase"};
        phase.Click+=(_,_)=>Guard(()=>Edit(d=>ChainRouting.SetAlignment(d,ChainRouting.Alignment(d).frames,phase.IsChecked==true)));sound.Children.Add(phase);
        panel.ToolTip=ChainText("BLEND: 0 = A, 50 = centre, 100 = B. ALIGN: + delays A / − delays B (stereo samples). Drag blocks between IN, A, B and OUT to change routing.","BLEND: 0 = A, 50 = centro, 100 = B. ALIGN: + retrasa A / − retrasa B (muestras estéreo). Arrastra bloques entre IN, A, B y OUT para cambiar las rutas.");
        if(!Catalog.IsPeqCode(doc.GetEffect(0).Code)&&current==liveEntry&&live!=null&&live==panSession&&branchPan is {} pan&&pan.Slot==doc.Index&&Mx42Integration.Supports(Mx42Capability.BranchPan)){
            var pans=new WrapPanel{Margin=new Thickness(0,4,0,2)};
            panel.Children.Add(pans);
            AddBranchPan(pans,current,live,pan,0);AddBranchPan(pans,current,live,pan,1);
        }
        chainOptions.Content=panel;
    }
    void UpdateChainInteraction()
    {
        enableChain.IsEnabled=(CatalogRuntime.Current.IsMx42||catalog.IsMx42)&&!(catalog.IsMx42&&current==liveEntry&&live!=null&&!Mx42ChainUsb.Available)&&current!=null&&(!current.DeviceSlot.HasValue||current==liveEntry&&live!=null)&&!liveBusy&&!livePump&&!loadingLibrary&&!devicePanelOpen;
    }
}
