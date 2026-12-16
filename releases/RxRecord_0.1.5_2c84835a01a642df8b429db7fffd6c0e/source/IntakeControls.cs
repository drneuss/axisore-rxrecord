using System;
using System.IO;
using System.Drawing;
using System.Drawing.Printing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Collections.Generic;

namespace Axisore.RadRecord {
 internal sealed class PrinterChoice {
  internal string Value,Label;public override string ToString(){return Label;}
 }
 public partial class MainForm {
  ComboBox currentPrinter;
  bool refreshingPrinter;
  void ScanNow(){
   if(!Master)return;if(s.Config.Acquisition==null||!s.Config.Acquisition.Configured){if(!ConfigureScanner())return;}ScannerProfile profile=s.Config.Acquisition.Clone();string path=ScannerProgress.Run<string>(this,"Scanning with "+profile.DeviceName+"…",delegate{return ProfileScanner.Acquire(s,profile);});if(path==null)return;
   if(!AcceptPrescription(path,ScanArrivalSession.Signature(path)))MessageBox.Show(this,"The acquired scan was retained. You can import it later from:\r\n"+path,"Scan retained");
  }
  void AddPrinterSelector(FlowLayoutPanel bar){
   bar.Controls.Add(new Label{Text="Printer:",AutoSize=true,Margin=new Padding(4,7,2,0)});
   currentPrinter=new ComboBox{Name="CurrentPrinter",DropDownStyle=ComboBoxStyle.DropDownList,Width=275,DropDownWidth=420,Margin=new Padding(2,3,6,3)};bar.Controls.Add(currentPrinter);
   currentPrinter.DropDown+=delegate{RefreshPrinterSelector();};
   currentPrinter.SelectionChangeCommitted+=delegate{if(refreshingPrinter)return;PrinterChoice choice=currentPrinter.SelectedItem as PrinterChoice;if(choice==null)return;Guard(delegate{string prior=s.Config.Printing.Printer;s.Config.Printing.Printer=choice.Value;try{s.SaveSettings();}catch{s.Config.Printing.Printer=prior;throw;}finally{RefreshPrinterSelector();}});};
   RefreshPrinterSelector();
  }
  void RefreshPrinterSelector(){
   if(currentPrinter==null)return;refreshingPrinter=true;currentPrinter.BeginUpdate();try{
    string configured=s.Config.Printing.Printer??"",systemDefault="";List<string> installed=new List<string>();
    try{systemDefault=new PrinterSettings().PrinterName??"";foreach(string p in PrinterSettings.InstalledPrinters)installed.Add(p);}catch(Exception e){s.Log(e);}
    installed.Sort(StringComparer.CurrentCultureIgnoreCase);currentPrinter.Items.Clear();
    bool hasDefault=installed.Exists(x=>String.Equals(x,systemDefault,StringComparison.OrdinalIgnoreCase));currentPrinter.Items.Add(new PrinterChoice{Value="",Label="Default: "+(hasDefault?systemDefault:"(no available printer)")});int selected=0;
    foreach(string name in installed){int index=currentPrinter.Items.Add(new PrinterChoice{Value=name,Label=name});if(String.Equals(name,configured,StringComparison.OrdinalIgnoreCase))selected=index;}
    if(configured.Length>0&&selected==0)selected=currentPrinter.Items.Add(new PrinterChoice{Value=configured,Label=configured+" (unavailable)"});
    currentPrinter.SelectedIndex=selected;
   }finally{currentPrinter.EndUpdate();refreshingPrinter=false;}
  }
 }
}
