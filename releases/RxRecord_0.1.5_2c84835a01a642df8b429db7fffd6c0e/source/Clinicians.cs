using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
namespace Axisore.RadRecord {
 public static class ClinicianDirectory {
  public static List<string> Names(Settings s){return (s.Radiologists??new List<string>()).Where(x=>!String.IsNullOrEmpty(x)).Distinct(StringComparer.CurrentCultureIgnoreCase).OrderBy(x=>x,StringComparer.CurrentCultureIgnoreCase).ToList();}
  public static bool Change(Store s,string old,string value){
   List<string> next=Names(s.Config);if(old!=null){int i=next.FindIndex(x=>String.Equals(x,old,StringComparison.CurrentCultureIgnoreCase));if(i<0)return false;next.RemoveAt(i);}
   if(value!=null){value=value.Trim();if(value.Length==0||next.Any(x=>String.Equals(x,value,StringComparison.CurrentCultureIgnoreCase)))return false;next.Add(value);}
   List<string> previous=s.Config.Radiologists;s.Config.Radiologists=next;try{s.SaveSettings();}catch{s.Config.Radiologists=previous;throw;}return true;
  }
  public static void Fill(ComboBox box,Settings settings,string current){
   box.BeginUpdate();try{box.Items.Clear();box.Items.Add("");foreach(string n in Names(settings))box.Items.Add(n);box.SelectedIndex=-1;box.Text=current??"";if(String.IsNullOrEmpty(current))box.SelectedIndex=0;}finally{box.EndUpdate();}
  }
 }
 public sealed class ClinicianManager:Form {
  readonly Store store;readonly ListBox list=new ListBox{Name="ClinicianList",Dock=DockStyle.Fill,IntegralHeight=false,HorizontalScrollbar=true};
  public ClinicianManager(Store s){store=s;Text="Manage radiologists / sonologists";StartPosition=FormStartPosition.CenterParent;Size=new Size(600,430);MinimumSize=new Size(480,320);Font=new Font("Segoe UI",9);FlowLayoutPanel buttons=new FlowLayoutPanel{AutoSize=true,WrapContents=true,Padding=new Padding(6)};
   buttons.Controls.Add(Ui.Button("Add",delegate{Change(false);}));buttons.Controls.Add(Ui.Button("Edit",delegate{Change(true);}));buttons.Controls.Add(Ui.Button("Remove",delegate{Remove();}));buttons.Controls.Add(Ui.Button("Close",delegate{Close();}));list.DoubleClick+=delegate{Change(true);};list.KeyDown+=delegate(object sender,KeyEventArgs e){if(e.KeyCode==Keys.Delete){Remove();e.Handled=true;}else if(e.KeyCode==Keys.F2){Change(true);e.Handled=true;}};
   Controls.Add(Ui.Stack(1,new Label{Text="Names available during patient registration. Changes to this list do not alter past examinations.",AutoSize=true,MaximumSize=new Size(540,0),Padding=new Padding(8)},list,buttons));RefreshNames(null);
  }
  void RefreshNames(string selected){list.BeginUpdate();try{list.Items.Clear();foreach(string n in ClinicianDirectory.Names(store.Config))list.Items.Add(n);if(selected!=null)list.SelectedItem=selected;}finally{list.EndUpdate();}}
  void Change(bool edit){string old=edit?list.SelectedItem as string:null;if(edit&&old==null)return;string value=Ui.Ask(edit?"Edit name":"Add radiologist / sonologist","Name",old??"",false);if(value==null)return;value=value.Trim();try{if(!ClinicianDirectory.Change(store,old,value)){MessageBox.Show(this,"Enter a non-empty name that is not already in the list.");return;}RefreshNames(value);}catch(Exception ex){store.Log(ex);MessageBox.Show(this,ex.Message,"Could not save list");}}
  void Remove(){string old=list.SelectedItem as string;if(old==null)return;if(MessageBox.Show(this,"Remove "+old+" from the selection list? Existing patient records will retain this name.","Remove name",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;try{ClinicianDirectory.Change(store,old,null);RefreshNames(null);}catch(Exception ex){store.Log(ex);MessageBox.Show(this,ex.Message,"Could not save list");}}
 }
}
