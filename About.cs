using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

partial class Studio {
    void ShowAbout(Window owner) {
        var panel=new DockPanel { Margin=new Thickness(18) };
        var about=new Window {
            Owner=owner, Title="About Diskbound", WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Width=Math.Min(760,SystemParameters.WorkArea.Width), Height=Math.Min(540,SystemParameters.WorkArea.Height),
            Resources=window.Resources, Background=window.Background, Foreground=window.Foreground,
            Content=panel, ShowInTaskbar=false
        };
        var title=new TextBlock { Text="Diskbound Workspace 0.1.2",FontSize=21,FontWeight=FontWeights.SemiBold };
        DockPanel.SetDock(title,Dock.Top);
        panel.Children.Add(title);
        var licenses=new Expander { Header="Third-party licenses",IsExpanded=true,Margin=new Thickness(0,12,0,0),Foreground=window.Foreground };
        panel.Children.Add(licenses);
        var files=new DockPanel { Margin=new Thickness(0,10,0,0) };
        licenses.Content=files;
        var choices=new ComboBox { Margin=new Thickness(0,0,0,10),Padding=new Thickness(8,4,8,4) };
        DockPanel.SetDock(choices,Dock.Top);
        files.Children.Add(choices);
        var text=new TextBox {
            IsReadOnly=true, TextWrapping=TextWrapping.Wrap, VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            Padding=new Thickness(12), Background=window.Background,Foreground=window.Foreground
        };
        files.Children.Add(text);
        string root=AppDomain.CurrentDomain.BaseDirectory;
        string directory=Path.Combine(root,"licenses");
        choices.Items.Add("licenses/Sources.txt");
        foreach(string file in new[]{"office/license.txt","office/NOTICE","ffmpeg/NOTICE.txt","ffmpeg/COPYING.txt",
            "ffmpeg/BUILD.txt","ffmpeg/imageio-ffmpeg-LICENSE.txt","qpdf/LICENSE.txt","qpdf/NOTICE.txt","PDFium-LICENSE.txt","LICENSE"})
            choices.Items.Add(file);
        if(Directory.Exists(directory))
            foreach(string file in Directory.GetFiles(directory).OrderBy(f=>f))
                if(Path.GetFileName(file)!="Sources.txt") choices.Items.Add("licenses/"+Path.GetFileName(file));
        choices.SelectionChanged+=(sender,args)=>{
            try { text.Text=File.ReadAllText(Path.Combine(root,(string)choices.SelectedItem)); }
            catch(Exception error){ text.Text=error.Message; }
            text.ScrollToHome();
        };
        choices.SelectedIndex=0;
        about.ShowDialog();
    }
}
