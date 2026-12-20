using System.Windows;using System.Windows.Controls;
namespace Gp200.Replica;
public sealed class DeviceProfilePanel:StackPanel
{
 static string L(string en,string es)=>UiText.Language=="es"?es:en;
 public DeviceProfilePanel(){var p=AppPreferences.Load();Children.Add(new TextBlock{Text=L("Device profile","Perfil del dispositivo"),FontSize=16});
 var mode=new ComboBox{ItemsSource=new[]{"Stock","Custom"},SelectedIndex=p.DeviceProfile=="MX42"?1:0,Width=200,HorizontalAlignment=HorizontalAlignment.Left};Children.Add(mode);
 Children.Add(new TextBlock{Text=L("Select the installed firmware. Restart after changing profile.","Selecciona el firmware instalado y reinicia tras cambiar de perfil."),TextWrapping=TextWrapping.Wrap});
 var eq=new ComboBox{ItemsSource=new[]{L("Auto (from Scenes)","Auto (desde Scenes)"),"6 EQ","7 EQ - Parametric EQ R2"},SelectedIndex=p.EqModels switch{6=>1,7=>2,_=>0},Width=230,HorizontalAlignment=HorizontalAlignment.Left};
 Children.Add(new TextBlock{Text=L("Custom EQ catalog","Catálogo EQ de Custom")});Children.Add(eq);
 eq.IsEnabled=mode.SelectedIndex==1;mode.SelectionChanged+=(_,_)=>eq.IsEnabled=mode.SelectedIndex==1;
 var save=new Button{Content=L("Save profile","Guardar perfil"),HorizontalAlignment=HorizontalAlignment.Left};Children.Add(save);
 save.Click+=(_,_)=>{try{(AppPreferences.Load() with{EqModels=eq.SelectedIndex switch{1=>6,2=>7,_=>0},DeviceProfile=mode.SelectedIndex==1?"MX42":"Stock",NeedsProfileSelection=false}).Save();UiDialogs.Show(Window.GetWindow(this),L("Profile saved. Restart the editor to connect.","Perfil guardado. Reinicia el editor para conectar."),L("Device profile","Perfil del dispositivo"));}catch(Exception e){UiDialogs.Show(Window.GetWindow(this),e.Message,"Device profile");}};
 }
}
