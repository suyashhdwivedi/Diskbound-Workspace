using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Automation;
using System.Collections.Generic;

static class Icons {
 static readonly FontFamily font=new FontFamily("Segoe MDL2 Assets");
 static readonly Dictionary<string,int> codes=new Dictionary<string,int>{
  {"Save",0xE74E},{"Save As",0xE792},{"Open",0xE8B7},{"All tools",0xE8A9},{"Edit",0xE70F},{"Hide tools",0xE70D},{"Crop",0xE7A8},{"Draw",0xE76D},{"Highlight",0xE7E6},
  {"Find next",0xE721},{"Copy text",0xE8C8},{"Add pages",0xE710},{"+ Add pages",0xE710},{"Fit",0xE9A6},{"Remove",0xE74D},
  {"Bold",0xE8DD},{"Italic",0xE8DB},{"Underline",0xE8DC},{"Left",0xE8E4},{"Center",0xE8E3},{"Right",0xE8E2},
  {"Undo",0xE7A7},{"Redo",0xE7A6},{"Cut",0xE8C6},{"Copy",0xE8C8},{"Paste",0xE77F},{"Paste cells",0xE77F},
  {"Print",0xE749},{"Picture",0xE8B9},{"Present",0xE786},{"A+",0xE8E8},{"A−",0xE8E7},{"New slide",0xE710},
  {"Move up",0xE74A},{"Move down",0xE74B},{"Delete shape",0xE74D},{"Duplicate",0xE8C8},{"−",0xE71F},{"+",0xE8A3},
  {"Previous",0xE892},{"Next",0xE893},{"Play",0xE768},{"Pause",0xE769},{"Stop",0xE71A},{"Mute",0xE74F},{"Unmute",0xE767},
  {"Repeat",0xE8ED},{"Audio",0xE8D6},{"Add to queue",0xE710},{"Remove from queue",0xE74D},{"Queue",0xEA37},{"Snapshot",0xE722},{"Full screen",0xE740},{"Exit full screen",0xE73F},
  {"Zoom out",0xE71F},{"Zoom in",0xE8A3},{"Search",0xE721},{"Subtitles",0xE7F0}
 };
 public static Button Apply(Button button,string name,string tip=null){
  int code;if(!codes.TryGetValue(name,out code))return button;
  button.FontFamily=font;button.FontSize=15;button.FontWeight=FontWeights.Normal;
  button.Content=((char)code).ToString();button.Padding=new Thickness(0);button.Width=32;button.Height=30;button.MinHeight=0;
  button.ToolTip=tip??name;AutomationProperties.SetName(button,tip??name);ToolTipService.SetInitialShowDelay(button,350);return button;
 }
}





