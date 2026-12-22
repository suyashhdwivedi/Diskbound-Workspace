using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Input;
using System.Xml.Linq;

sealed partial class OfficeDesk {
 readonly List<Dictionary<string,Item>> undoCells=new List<Dictionary<string,Item>>(),redoCells=new List<Dictionary<string,Item>>();
 Dictionary<string,Item> Snapshot(IEnumerable<string> keys){
  var copy=new Dictionary<string,Item>();
  foreach(var key in keys){
   Item x;
   copy[key]=cells.TryGetValue(key,out x)?new Item{Value=x.Value,File=x.File,Node=new XElement(x.Node),Label=x.Label,Locked=x.Locked,LocalResult=x.LocalResult}:null;
  }
  return copy;
 }
 void RecordCells(IEnumerable<string> keys){
  var copy=Snapshot(keys);redoCells.Clear();undoCells.Add(copy);
  while(undoCells.Count>40||undoCells.Sum(x=>x.Count)>20000)undoCells.RemoveAt(0);
 }
 internal void HistoryStep(bool redo){
  FlushVisual();
  var source=redo?redoCells:undoCells;var target=redo?undoCells:redoCells;
  if(source.Count==0){hint.Text="No more cell edits on this sheet";return;}
  var patch=source.Last();source.RemoveAt(source.Count-1);target.Add(Snapshot(patch.Keys));
  foreach(var pair in patch){
   var key=pair.Key;var old=pair.Value;Item existing;
   if(!cells.TryGetValue(key,out existing)){
    if(old==null)continue;
    WriteCell(key,"",false);existing=cells[key];
   }
   entries.Remove(existing);
   if(old==null){existing.Node.Remove();cells.Remove(key);}
   else{existing.Node.ReplaceWith(old.Node);entries.Add(old);cells[key]=old;}
   int index=int.Parse(key.Substring(Col(Column(key)).Length))-1;
   ((GridLine)grid.Items[index]).Refresh();
  }
  MarkEdited(sheetFile);RecalculateRanges();
  cells.TryGetValue(addr,out current);
  formula.IsReadOnly=current!=null&&current.Locked;formula.Text=current==null?"":current.Value;pending=false;
  hint.Text=(redo?"Redid":"Undid")+" change to "+patch.Count+" cell(s)";
 }
 void SheetHistoryTools(){
  Cmd("Undo",()=>HistoryStep(false));Cmd("Redo",()=>HistoryStep(true));
  grid.PreviewKeyDown+=(s,e)=>{
   if(Keyboard.Modifiers!=ModifierKeys.Control||(e.Key!=Key.Z&&e.Key!=Key.Y))return;
   e.Handled=true;HistoryStep(e.Key==Key.Y);
  };
 }
}
