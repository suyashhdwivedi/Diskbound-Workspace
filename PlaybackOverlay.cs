using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

partial class Player {
 readonly DispatcherTimer idle=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(75)};
 Popup overlay;
 Button expandButton;
 Border shelf;
 System.Drawing.Point lastPosition;
 DateTime lastMotion;
 bool hiding;
 internal bool Testing;
 internal void PointerMoved(){lastMotion=DateTime.UtcNow;Wake();}
 internal bool Showing {get{return overlay!=null&&overlay.IsOpen;}}
 void ArrangeOverlay(bool on){
  var root=(DockPanel)Content;
  Icons.Apply(expandButton,on?"Exit full screen":"Full screen");
  if(on){
   root.Children.Remove(playerTray);playerTray.Child=null;
   var panel=playerPanel;
   shelf=new Border{Child=panel,Resources=owner.Resources,CornerRadius=new CornerRadius(12),Padding=new Thickness(8,4,8,4),BorderThickness=new Thickness(1),Opacity=0};
   shelf.SetResourceReference(Border.BackgroundProperty,"Bar");shelf.SetResourceReference(Border.BorderBrushProperty,"Hover");shelf.SetResourceReference(TextBlock.ForegroundProperty,"Ink");
   overlay=new Popup{PlacementTarget=this,Placement=PlacementMode.Relative,AllowsTransparency=true,StaysOpen=true,Child=shelf};
   shelf.PreviewKeyDown+=ShelfKey;
   lastPosition=System.Windows.Forms.Cursor.Position;
   owner.Deactivated+=LeaveWindow;
   idle.Tick+=Poll;idle.Start();
  }else{
   idle.Stop();idle.Tick-=Poll;owner.Deactivated-=LeaveWindow;
   overlay.IsOpen=false;shelf.PreviewKeyDown-=ShelfKey;
   shelf.Child=null;overlay.Child=null;overlay=null;shelf=null;
   playerTray.Child=playerPanel;root.Children.Insert(0,playerTray);
  }
 }
 void ShelfKey(object sender,KeyEventArgs e){
  if(e.Key==Key.Escape || e.Key==Key.F11){e.Handled=true;if(!e.IsRepeat)Full();}
  else if(e.Key==Key.M){e.Handled=true;if(!e.IsRepeat)ToggleMute();}
  else if(e.Key==Key.Space){e.Handled=true;if(!e.IsRepeat)TogglePlayback();}
 }
 void LeaveWindow(object sender,EventArgs e){if(overlay!=null)overlay.IsOpen=false;}
 void Poll(object sender,EventArgs e){
  if(!full||overlay==null||(!Testing&&!owner.IsActive)||!IsVisible)return;
  var pos=System.Windows.Forms.Cursor.Position;
  if(!Testing&&pos!=lastPosition){
   lastPosition=pos;var p=PointFromScreen(new Point(pos.X,pos.Y));
   if(p.X>=0&&p.Y>=0&&p.X<ActualWidth&&p.Y<ActualHeight)PointerMoved();
  }
  if(!Showing||hiding)return;
  if(seek.IsMouseCaptureWithin||volume.IsMouseCaptureWithin||controls.Children.OfType<ComboBox>().Any(c=>c.IsDropDownOpen))lastMotion=DateTime.UtcNow;
  if((DateTime.UtcNow-lastMotion).TotalMilliseconds>=2250)Fade(false);
 }
 internal void Wake(){
  if(!full||overlay==null)return;
  lastMotion=DateTime.UtcNow;
  if(Showing&&!hiding)return;
  if(!Showing){
   shelf.Width=Math.Min(920,Math.Max(280,ActualWidth-34));shelf.Measure(new Size(shelf.Width,double.PositiveInfinity));
   overlay.HorizontalOffset=(ActualWidth-shelf.Width)/2;overlay.VerticalOffset=Math.Max(0,ActualHeight-shelf.DesiredSize.Height-22);
   if(Testing)overlay.Opacity=0;
   overlay.IsOpen=true;
  }
  Fade(true);
 }
 internal void Fade(bool visible){
  var current=shelf;hiding=!visible;
  var f=new DoubleAnimation(current.Opacity,visible?1:0,TimeSpan.FromMilliseconds(Motion()?(visible?155:260):0)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}};
  if(!visible)f.Completed+=(s,e)=>{if(hiding&&shelf==current){overlay.IsOpen=false;Focus();}};
  current.BeginAnimation(OpacityProperty,f);
 }
}




