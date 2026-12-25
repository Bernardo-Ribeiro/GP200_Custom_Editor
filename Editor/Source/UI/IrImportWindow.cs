using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
namespace Gp200.Replica;
public sealed class IrImportWindow:Window
{
    readonly Func<Task<IReadOnlyList<WireRecord>>> read;
    readonly Func<WireRecord,Task> send;
    readonly ComboBox target=new(){MinWidth=280};
    readonly TextBox name=new(){MaxLength=16,MinWidth=280};
    readonly TextBlock file=new(){Foreground=Brushes.WhiteSmoke,Text=UiText.T("Ningún WAV seleccionado"),TextWrapping=TextWrapping.Wrap};
    readonly TextBlock status=new(){Foreground=Brushes.WhiteSmoke,TextWrapping=TextWrapping.Wrap};
    readonly StackPanel panel=new(){Margin=new Thickness(16)};
    readonly Button load=new(){Content=UiText.T("Load"),Padding=new Thickness(12,4,12,4)};
    string? path;bool busy;
    public IrImportWindow(Func<Task<IReadOnlyList<WireRecord>>> read,Func<WireRecord,Task> send)
    {
        EditorWindow.StyleDialog(this);
        this.read=read;this.send=send;Title=UiText.L("Load IR","Cargar IR","Carregar IR");Width=560;Height=410;
        panel.Background=ModalChrome.BodyBg;panel.Margin=new Thickness(22,18,22,18);
        panel.Children.Add(new TextBlock{Foreground=ModalChrome.TextLabel,FontSize=12,FontWeight=FontWeights.SemiBold,Text=UiText.L("WAV file","Archivo WAV","Arquivo WAV"),Margin=new Thickness(0,0,0,5)});
        var fileBox=new Border{Background=ModalChrome.InputBg,BorderBrush=ModalChrome.InputBorder,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(4),Padding=new Thickness(10,7,10,7),Margin=new Thickness(0,0,0,10)};
        file.Foreground=ModalChrome.TextMain;file.FontSize=11.5;fileBox.Child=file;panel.Children.Add(fileBox);
        var browse=new Button{Content=UiText.L("Select WAV…","Seleccionar WAV…","Selecionar WAV…"),Padding=new Thickness(12,6,12,6),Margin=new Thickness(0,0,8,14)};browse.Click+=(_,_)=>ChooseFile();
        var manage=new Button{Content=UiText.L("Manage slots…","Gestionar slots…","Gerenciar slots…"),Padding=new Thickness(12,6,12,6),Margin=new Thickness(0,0,0,14)};manage.Click+=async(_,_)=>{new IrWindow(read,send){Owner=this}.ShowDialog();await Refresh();};
        var fileActions=new WrapPanel();fileActions.Children.Add(browse);fileActions.Children.Add(manage);panel.Children.Add(fileActions);
        panel.Children.Add(new TextBlock{Foreground=ModalChrome.TextLabel,FontSize=12,Text="IR NO.",Margin=new Thickness(0,0,0,5)});
        target.Margin=new Thickness(0,0,0,14);target.Height=28;panel.Children.Add(target);
        panel.Children.Add(new TextBlock{Foreground=ModalChrome.TextLabel,FontSize=12,Text=UiText.L("IR Name · 16 characters maximum","Nombre del IR · máximo 16 caracteres","Nome do IR · máx. 16 caracteres"),Margin=new Thickness(0,0,0,5)});
        name.Margin=new Thickness(0,0,0,16);name.Background=ModalChrome.InputBg;name.BorderBrush=ModalChrome.InputBorder;panel.Children.Add(name);
        var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
        var cancel=new Button{Content=UiText.L("Cancel","Cancelar","Cancelar"),Padding=new Thickness(14,6,14,6),Margin=new Thickness(0,0,8,0)};cancel.Click+=(_,_)=>Close();
        load.Content=UiText.L("Load","Cargar","Carregar");
        load.Padding=new Thickness(18,6,18,6);load.Margin=new Thickness(0);ModalChrome.MakePrimary(load);load.Click+=async(_,_)=>await Import();
        buttons.Children.Add(cancel);buttons.Children.Add(load);
        Content=ModalChrome.Apply(this,Title,panel,status,buttons);
        Loaded+=async(_,_)=>await Refresh();Closing+=(_,e)=>{if(busy)e.Cancel=true;};
    }
    async Task Refresh()
    {
        busy=true;load.IsEnabled=false;
        try{var slots=IrService.Catalog(await read());if(slots.Count!=20)throw new IOException(UiText.T("Catálogo IR incompleto."));target.ItemsSource=slots;target.SelectedItem=slots.FirstOrDefault(s=>s.State==1)??slots[0];status.Text=UiText.T("Selecciona un WAV y su posición de destino.");}
        catch(Exception e){status.Text=e.Message;}finally{busy=false;load.IsEnabled=target.Items.Count==20;}
    }
    void ChooseFile()
    {
        var dialog=new OpenFileDialog{Filter=UiText.Filter("Impulso WAV|*.wav"),CheckFileExists=true};if(dialog.ShowDialog(this)!=true)return;
        path=dialog.FileName;file.Text=Path.GetFileName(path);string label=Path.GetFileNameWithoutExtension(path);name.Text=IrService.CanonicalName(new string(label.Where(c=>c>=32&&c<=126).Take(16).ToArray()));
    }
    async Task Import()
    {
        if(busy||path==null||target.SelectedItem is not IrSlot slot){status.Text=UiText.T("Selecciona archivo, slot y nombre.");return;}
        try
        {
            name.Text=IrService.CanonicalName(name.Text);
            var prepared=IrService.ReadWav(path,slot.Index,name.Text,useLeftChannelForStereo24:true);
            if(slot.State!=1&&UiDialogs.Show(this,UiText.T($"Reemplazar USER IR {slot.Index+1} · {slot.Name}?"),UiText.T("Reemplazar IR"),MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
            busy=true;panel.IsEnabled=false;status.Text=UiText.T("Importando IR…");await send(prepared.Record);
            var confirmed=await IrService.ConfirmImportAsync(read,slot.Index,name.Text);UpdateSlot(confirmed);
            status.Text=UiText.T($"Importación confirmada · USER IR {slot.Index+1} · {prepared.RetainedFrames} muestras.");UiDialogs.Show(this,UiText.T("IR importado correctamente."),UiText.T("Load IR"));
        }catch(Exception e){status.Text=e.Message;}finally{busy=false;panel.IsEnabled=true;}
    }
    void UpdateSlot(IrSlot actual){target.ItemsSource=target.Items.Cast<IrSlot>().Select(s=>s.Index==actual.Index?actual:s).ToArray();target.SelectedItem=actual;}
    internal void Preview(string capturePath,string wav,string output)
    {
        using var capture=System.Text.Json.JsonDocument.Parse(File.ReadAllText(capturePath));
        var slots=IrService.Catalog(capture.RootElement.GetProperty("ir").EnumerateArray().Select(r=>new WireRecord(r.GetProperty("Type").GetUInt16(),Convert.FromBase64String(r.GetProperty("Value").GetString()!))));
        target.ItemsSource=slots;target.SelectedItem=slots.First(s=>s.State==1);path=wav;file.Text=Path.GetFileName(wav);name.Text=new string(Path.GetFileNameWithoutExtension(wav).Take(16).ToArray());
        _=IrService.ReadWav(wav,((IrSlot)target.SelectedItem).Index,name.Text);var root=(FrameworkElement)Content;root.Measure(new Size(550,420));root.Arrange(new Rect(0,0,550,420));root.UpdateLayout();
        var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(550,420,96,96,System.Windows.Media.PixelFormats.Pbgra32);bitmap.Render(root);var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));using var stream=new FileStream(output,FileMode.CreateNew);encoder.Save(stream);
    }
}
