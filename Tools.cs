using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

partial class Studio {
 void AllTools(){
  var tools=new Dictionary<string,Action>();
  tools.Add("Open files…",Choose);
  tools.Add("Convert files…",ShowConverter);
  tools.Add("Create PDF from files…",()=>PickBundle());
  tools.Add("Create ZIP archive…",()=>{
   var pick=new OpenFileDialog{Multiselect=true,Title="Select files to zip"};
   if(pick.ShowDialog(window)!=true)return;
   var save=new SaveFileDialog{Filter="ZIP archive|*.zip",DefaultExt=".zip",FileName="Archive.zip"};
   if(save.ShowDialog(window)!=true)return;
   try{ArchiveDesk.CreateArchive(save.FileName,pick.FileNames);Status("Saved ZIP: "+Path.GetFileName(save.FileName));}
   catch(Exception ex){Status(ex.Message);}
  });
  if(Current!=null){
   tools.Add("Export PDF or image…",()=>Button("Save").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent)));
   tools.Add("Edit page",()=>{editing=true;Layout();});
   tools.Add("Create PDF from this tab",()=>Save("pdf"));
   tools.Add("Combine open tabs into PDF",()=>Save("pdf",false,true));
   tools.Add("Organize pages",()=>{editing=true;Sidebar(true);});
   tools.Add("Add comment…",()=>PlaceNote(false));
   tools.Add("Prepare signature request…",()=>PlaceNote(true));
   tools.Add("Draw signature",()=>{editing=true;Layout();SelectTool("Pen");});
   tools.Add("Scan image or PDF with OCR",InspectText);
   tools.Add("Create searchable PDF",()=>Save("ocr"));
   tools.Add("Protect PDF with password…",Protect);
   tools.Add("Redact area",()=>{editing=true;Layout();SelectTool("Redact");Status("Drag over sensitive areas and export a new PDF. Check every page and metadata before sharing. The original stays unchanged.");});
   tools.Add("Compress a copy",Compress);
   tools.Add("Export text",SaveText);
  }
  Menu("AllTools",tools);
 }
 async void PickBundle(){
  if(loading)return;
  var picker=new OpenFileDialog{Multiselect=true,Filter=Filter.Replace(";"+Player.Extensions,"")};
  if(picker.ShowDialog(window)!=true)return;
  var batch=new Document{Name="Combined pages"};
  loading=true;
  try{
   foreach(string file in picker.FileNames){
    if(Office.Supports(file))batch.Items.AddRange(await Task.Run(()=>Office.Open(file)));
    else if(Path.GetExtension(file).Equals(".pdf",StringComparison.OrdinalIgnoreCase)){
     int count=await Task.Run(()=>Pdf.Count(file));
     for(int i=0;i<count;i++)batch.Items.Add(new Page{FileName=file,Index=i});
    }else batch.Items.Add(new Page{FileName=file,Index=-1});
   }
   if(batch.Items.Count==0)return;
   tabs.Items.Add(batch);tabs.SelectedItem=batch;Sidebar(true);
  }catch(Exception ex){Status(ex.Message);}
  finally{loading=false;}
 }
 Window ToolDialog(string title,StackPanel content){
  content.Margin=new Thickness(20);
  return new Window{Title=title,Content=content,Owner=window,Width=410,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,
   WindowStartupLocation=WindowStartupLocation.CenterOwner,Resources=window.Resources,Foreground=window.Foreground,Background=window.Background};
 }
 void PlaceNote(bool sign){
  var panel=new StackPanel();
  var dialog=ToolDialog(sign?"Prepare for signature":"Add comment",panel);
  panel.Children.Add(new TextBlock{TextWrapping=TextWrapping.Wrap,Text=sign?"Enter the signer’s name. Click the page to place a signature line, then export the PDF for manual delivery.":"Enter a visible note. Click the page to place it. Exported notes are flattened."});
  var input=new TextBox{Margin=new Thickness(0,12,0,12),Padding=new Thickness(6),MaxLength=sign?24:100};
  panel.Children.Add(input);
  var ok=new Button{Content="Place on page",IsDefault=true,Background=window.Resources["Hover"] as System.Windows.Media.Brush};
  panel.Children.Add(ok);
  ok.Click+=(s,e)=>{if(input.Text.Trim().Length>0)dialog.DialogResult=true;};
  dialog.Loaded+=(s,e)=>input.Focus();
  if(dialog.ShowDialog()!=true)return;
  editing=true;Layout();
  Find<TextBox>("Note").Text=sign?"Sign here: "+input.Text.Trim()+"  ______________":input.Text.Trim();
  SelectTool("Text");
 }
 static async Task EncryptFile(string source,string destination,string password){
  if(password.Length<8 || password.StartsWith("@") || password.StartsWith("-") || password.IndexOfAny(new[]{'\r','\n','\0'})>=0)throw new InvalidOperationException("Use at least eight characters and start with a letter or digit.");
  var info=new ProcessStartInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"qpdf","qpdf.exe"),"@-"){
   RedirectStandardInput=true,RedirectStandardError=true,UseShellExecute=false,CreateNoWindow=true};
  string temp=destination+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   using(var process=Process.Start(info))
  using(var limits=new WorkerLimits(process,120)){
    var errors=process.StandardError.BaseStream.CopyToAsync(Stream.Null);
    var lines=new[]{source,"--encrypt",password,password,"256","--",temp};
    byte[] payload=System.Text.Encoding.UTF8.GetBytes(string.Join("\n",lines)+"\n");
    process.StandardInput.BaseStream.Write(payload,0,payload.Length);
    Array.Clear(payload,0,payload.Length);
    process.StandardInput.Close();
    await Task.Run(()=>process.WaitForExit());
    await errors;
    if(process.ExitCode!=0 || !File.Exists(temp))throw new IOException("Encryption failed. Check the PDF and destination.");
   }
   if(File.Exists(destination))File.Replace(temp,destination,null);else File.Move(temp,destination);
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 async void Protect(){
  var file=Current.FileName;
  if(Current.Index<0 || active.Changed || active.Items.Any(p=>p.FileName!=file||p.HasEdits||p.Turns!=0)){
   Status("Export your edits as a new PDF and reopen it before protecting.");return;
  }
  var panel=new StackPanel();
  var dialog=ToolDialog("Protect PDF",panel);
  panel.Children.Add(new TextBlock{Text="Create a password-protected copy (AES-256). Keep the password to open the file in a compatible reader.",TextWrapping=TextWrapping.Wrap});
  var one=new PasswordBox{Margin=new Thickness(0,12,0,8),Padding=new Thickness(6),MaxLength=100};
  var two=new PasswordBox{Margin=new Thickness(0,4,0,12),Padding=new Thickness(6),MaxLength=100};
  panel.Children.Add(one);panel.Children.Add(new TextBlock{Text="Confirm password"});panel.Children.Add(two);
  var save=new Button{Content="Save protected copy",IsDefault=true,Background=window.Resources["Hover"] as System.Windows.Media.Brush};
  panel.Children.Add(save);
  save.Click+=(s,e)=>{
   if(one.Password!=two.Password || one.Password.Length<8 || System.Text.Encoding.UTF8.GetByteCount(one.Password)>127){MessageBox.Show(dialog,"Enter matching passwords, at least 8 characters and at most 127 UTF-8 bytes.");return;}
   dialog.DialogResult=true;
  };
  if(dialog.ShowDialog()!=true)return;
  var picker=new SaveFileDialog{Filter="PDF|*.pdf",FileName=Path.GetFileNameWithoutExtension(file)+" - protected.pdf"};
  if(picker.ShowDialog(window)!=true)return;
  if(tabs.Items.Cast<Document>().SelectMany(d=>d.Items).Any(p=>string.Equals(p.FileName,picker.FileName,StringComparison.OrdinalIgnoreCase))){Status("Choose a new file name.");return;}
  try{await EncryptFile(file,picker.FileName,one.Password);Status("Protected copy saved.");}
  catch(Exception ex){Status(ex.Message);}
  finally{one.Clear();two.Clear();}
 }
}


