using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace Gp200.Replica;
public sealed partial class EditorWindow
{
    bool workspaceRefreshing;
    Slider[]? summarySliders;
    TextBlock[] summaryLabels=[];
    TextBlock? tempoReadout;
    TextBox? workspaceName,workspaceAuthor,workspaceNotes;
    TextBlock? workspaceStyleTag;
    ComboBox? workspaceStyle;
    LibraryEntry? workspaceEntry;
    string? workspaceLanguage;
    void UpdateWorkspaceValues(PresetDocument doc)
    {
        workspaceRefreshing=true;
        try
        {
            if(workspaceLanguage!=UiText.Language){summarySliders=null;workspaceLanguage=UiText.Language;}
            if(summarySliders==null)
            {
                var summary=new StackPanel{Margin=new Thickness(0,2,0,0)};
                summarySliders=new Slider[3];summaryLabels=new TextBlock[3];

                // Patch VOL
                {
                    var row=new Grid{Margin=new Thickness(0,0,0,8)};
                    row.ColumnDefinitions.Add(new(){Width=new GridLength(68)});
                    row.ColumnDefinitions.Add(new());
                    row.ColumnDefinitions.Add(new(){Width=new GridLength(36)});
                    var nameLabel=Text(UiText.L("Patch VOL","Volumen","Volume"),11,FontWeights.Normal,Muted);nameLabel.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(nameLabel);
                    var text=summaryLabels[0]=Text("",11,FontWeights.SemiBold,TextBrush);text.TextAlignment=TextAlignment.Right;text.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(text,2);row.Children.Add(text);
                    var slider=summarySliders[0]=new Slider{Minimum=0,Maximum=100,IsSnapToTickEnabled=true,TickFrequency=1,VerticalAlignment=VerticalAlignment.Center};
                    slider.ValueChanged+=(_,e)=>text.Text=$"{(int)e.NewValue}";
                    AddDelayedSlider(slider,n=>Edit(d=>d.SetGeneral(d.Name,(int)n,d.Tempo)),true,()=>workspaceRefreshing);
                    Grid.SetColumn(slider,1);row.Children.Add(slider);summary.Children.Add(row);
                }
                // Patch Pan
                {
                    var row=new Grid{Margin=new Thickness(0,0,0,8)};
                    row.ColumnDefinitions.Add(new(){Width=new GridLength(68)});
                    row.ColumnDefinitions.Add(new());
                    row.ColumnDefinitions.Add(new(){Width=new GridLength(36)});
                    var nameLabel=Text(UiText.L("Patch Pan","Panorama","Pan"),11,FontWeights.Normal,Muted);nameLabel.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(nameLabel);
                    var text=summaryLabels[1]=Text("",11,FontWeights.SemiBold,TextBrush);text.TextAlignment=TextAlignment.Right;text.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(text,2);row.Children.Add(text);
                    var slider=summarySliders[1]=new Slider{Minimum=-100,Maximum=100,IsSnapToTickEnabled=true,TickFrequency=1,VerticalAlignment=VerticalAlignment.Center};
                    slider.ValueChanged+=(_,e)=>text.Text=$"{(int)e.NewValue}";
                    AddDelayedSlider(slider,n=>Edit(d=>d.SetPatchOptions(pan:(int)n)),true,()=>workspaceRefreshing);
                    Grid.SetColumn(slider,1);row.Children.Add(slider);summary.Children.Add(row);
                }
                // Tempo spinner box (120 BPM ▲▼)
                {
                    var row=new Grid{Margin=new Thickness(0,0,0,2)};
                    row.ColumnDefinitions.Add(new(){Width=new GridLength(68)});
                    row.ColumnDefinitions.Add(new());
                    var nameLabel=Text("Tempo",11,FontWeights.Normal,Muted);nameLabel.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(nameLabel);
                    var spinnerBox=new Border{Background=Brush("#171c24"),BorderBrush=Brush("#364052"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(3),Padding=new Thickness(8,2,2,2)};
                    var spinnerGrid=new Grid();spinnerGrid.ColumnDefinitions.Add(new());spinnerGrid.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
                    tempoReadout=summaryLabels[2]=Text("120 BPM",11,FontWeights.SemiBold,TextBrush);tempoReadout.VerticalAlignment=VerticalAlignment.Center;tempoReadout.HorizontalAlignment=HorizontalAlignment.Right;tempoReadout.Margin=new Thickness(0,0,8,0);spinnerGrid.Children.Add(tempoReadout);
                    var arrows=new StackPanel{Orientation=Orientation.Vertical,VerticalAlignment=VerticalAlignment.Center};
                    var upBtn=new Button{Content="▲",FontSize=7,Padding=new Thickness(5,0,5,0),Margin=new Thickness(0,0,0,1),Background=Brush("#2c3545"),BorderThickness=new Thickness(0),MinHeight=10};
                    var dnBtn=new Button{Content="▼",FontSize=7,Padding=new Thickness(5,0,5,0),Margin=new Thickness(0),Background=Brush("#2c3545"),BorderThickness=new Thickness(0),MinHeight=10};
                    upBtn.Click+=(_,_)=>Guard(()=>Edit(d=>d.SetGeneral(d.Name,d.Volume,Math.Min(250,d.Tempo+1))));
                    dnBtn.Click+=(_,_)=>Guard(()=>Edit(d=>d.SetGeneral(d.Name,d.Volume,Math.Max(40,d.Tempo-1))));
                    arrows.Children.Add(upBtn);arrows.Children.Add(dnBtn);Grid.SetColumn(arrows,1);spinnerGrid.Children.Add(arrows);
                    spinnerBox.Child=spinnerGrid;Grid.SetColumn(spinnerBox,1);row.Children.Add(spinnerBox);
                    summary.Children.Add(row);
                    // Hidden slider reference to keep array consistent
                    summarySliders[2]=new Slider{Minimum=40,Maximum=250,Visibility=Visibility.Collapsed};
                }
                presetSummary.Content=summary;

                // Edit Info card at bottom of right sidebar
                var infoBox=new Border{Background=Brush("#1d232e"),BorderBrush=Brush("#364052"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(5),Padding=new Thickness(10,6,10,8)};
                var info=new StackPanel();
                var infoHeader=Text(UiText.L("Edit Info","Editar info","Editar Info"),11.5,FontWeights.SemiBold,TextBrush);infoHeader.TextAlignment=TextAlignment.Center;infoHeader.Margin=new Thickness(0,0,0,6);info.Children.Add(infoHeader);
                void AddInfoRow(string labelText,FrameworkElement field)
                {
                    var r=new Grid{Margin=new Thickness(0,0,0,5)};
                    r.ColumnDefinitions.Add(new(){Width=new GridLength(46)});
                    r.ColumnDefinitions.Add(new());
                    var lbl=Text(labelText,10.5,FontWeights.Normal,Muted);lbl.VerticalAlignment=VerticalAlignment.Center;r.Children.Add(lbl);
                    Grid.SetColumn(field,1);r.Children.Add(field);info.Children.Add(r);
                }
                workspaceName=new TextBox{MaxLength=16,Tag="preset-name",Visibility=Visibility.Collapsed};
                workspaceAuthor=new TextBox{MaxLength=16,Padding=new Thickness(6,3,6,3),FontSize=11,Background=Brush("#151a22"),BorderBrush=Brush("#364052")};
                workspaceStyle=new ComboBox{FontSize=10.5,MinHeight=23,Padding=new Thickness(6,2,6,2)};
                workspaceStyleTag=Text("Metal",10.5,FontWeights.Normal,TextBrush);workspaceStyleTag.VerticalAlignment=VerticalAlignment.Center;workspaceStyleTag.HorizontalAlignment=HorizontalAlignment.Center;
                var styleGrid=new Grid();styleGrid.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});styleGrid.ColumnDefinitions.Add(new(){Width=new GridLength(6)});styleGrid.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
                styleGrid.Children.Add(workspaceStyle);
                var styleTagBox=new Border{Background=Brush("#232b38"),BorderBrush=Brush("#364052"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(3),Padding=new Thickness(6,2,6,2),Child=workspaceStyleTag};
                Grid.SetColumn(styleTagBox,2);styleGrid.Children.Add(styleTagBox);
                workspaceNotes=new TextBox{MaxLength=40,Padding=new Thickness(6,4,6,4),FontSize=11,Height=48,TextWrapping=TextWrapping.Wrap,AcceptsReturn=false,VerticalContentAlignment=VerticalAlignment.Top,Background=Brush("#151a22"),BorderBrush=Brush("#364052")};
                AddInfoRow(UiText.L("Author","Autor","Autor"),workspaceAuthor);
                AddInfoRow(UiText.L("Style","Estilo","Estilo"),styleGrid);
                AddInfoRow(UiText.L("Note","Nota","Nota"),workspaceNotes);
                commitPresetName=()=>Edit(d=>d.SetGeneral(workspaceName.Text,d.Volume,d.Tempo));
                AutoText(workspaceName,()=>commitPresetName(),true,()=>workspaceRefreshing);
                AutoText(workspaceAuthor,()=>Edit(d=>d.SetMetadata(workspaceAuthor.Text,d.Notes)),true,()=>workspaceRefreshing);
                AutoText(workspaceNotes,()=>Edit(d=>d.SetMetadata(d.Author,workspaceNotes.Text)),true,()=>workspaceRefreshing);
                workspaceStyle.SelectionChanged+=(_,_)=>{if(!workspaceRefreshing&&workspaceStyle.SelectedItem is PresetStyle s){if(workspaceStyleTag!=null)workspaceStyleTag.Text=s.Name;Guard(()=>Edit(d=>d.SetPatchStyle(s.Index)));}};
                infoBox.Child=info;metadataHost.Content=infoBox;
            }
            summarySliders[0].Value=doc.Volume;summaryLabels[0].Text=$"{doc.Volume}";
            summarySliders[1].Value=doc.Pan;summaryLabels[1].Text=$"{doc.Pan}";
            if(tempoReadout!=null)tempoReadout.Text=$"{doc.Tempo} BPM";
            bool changedEntry=workspaceEntry!=current;workspaceEntry=current;
            if(changedEntry||!workspaceName!.IsKeyboardFocusWithin)workspaceName!.Text=doc.Name;
            if(changedEntry||!workspaceAuthor!.IsKeyboardFocusWithin)workspaceAuthor!.Text=doc.Author;
            if(changedEntry||!workspaceNotes!.IsKeyboardFocusWithin)workspaceNotes!.Text=doc.Notes;
            var styles=presetStyles.Count==20?presetStyles:Enumerable.Range(0,20).Select(i=>new PresetStyle(i,EffectDescriptions.StyleName(i))).ToArray();
            if(workspaceStyle!.ItemsSource is not IEnumerable<PresetStyle> old||!old.SequenceEqual(styles))workspaceStyle.ItemsSource=styles;
            var selectedStyle=styles.FirstOrDefault(s=>s.Index==doc.PatchStyle)??styles[0];
            workspaceStyle.SelectedItem=selectedStyle;
            if(workspaceStyleTag!=null)workspaceStyleTag.Text=selectedStyle.Name;
        }
        finally{workspaceRefreshing=false;}
    }
}
