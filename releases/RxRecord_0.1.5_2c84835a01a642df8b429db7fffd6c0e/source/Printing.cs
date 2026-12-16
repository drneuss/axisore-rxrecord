using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Threading;

namespace Axisore.RadRecord {
 [Serializable] public class PrintPreferences {
  public bool Direct=false;
  public string Printer=""; // blank = Windows default at start of each batch
  public int Copies=1;
  public bool Collate=true;
  public int HeaderPoints=11;
  public PrintPreferences Clone(){return new PrintPreferences{Direct=Direct,Printer=Printer??"",Copies=Copies,Collate=Collate,HeaderPoints=HeaderPoints};}
  public void Validate(){if(HeaderPoints<9||HeaderPoints>16)throw new ArgumentOutOfRangeException("HeaderPoints","Choose 9–16 points.");if(Copies<1||Copies>99)throw new ArgumentOutOfRangeException("Copies","Choose 1–99 copies.");}
  public string ResolvePrinter(){Validate();string p=String.IsNullOrEmpty(Printer)?new PrinterSettings().PrinterName:Printer;
   if(String.IsNullOrEmpty(p)||!PrinterSettings.InstalledPrinters.Cast<string>().Any(x=>String.Equals(x,p,StringComparison.OrdinalIgnoreCase)))throw new IOException("The selected printer is unavailable. Open Settings > Printing options and select an installed printer. No alternate printer was selected.");return p;}
 }
 public class PrintOptionsDialog:Form {
  RadioButton preview=new RadioButton{Text="Show print preview first",AutoSize=true};
  RadioButton direct=new RadioButton{Text="Print directly (no preview)",AutoSize=true};
  ComboBox printer=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill};
  NumericUpDown copies=new NumericUpDown{Minimum=1,Maximum=99,Width=80};
  NumericUpDown header=new NumericUpDown{Minimum=9,Maximum=16,Width=80};
  CheckBox collate=new CheckBox{Text="Collate copies",AutoSize=true};
  public PrintPreferences Result;
  public PrintOptionsDialog(PrintPreferences existing){
   Text="Printing options";StartPosition=FormStartPosition.CenterParent;Size=new Size(580,390);MinimumSize=new Size(480,340);Font=new Font("Segoe UI",9);MinimizeBox=false;MaximizeBox=false;
   preview.Checked=!existing.Direct;direct.Checked=existing.Direct;
   printer.Items.Add("Windows default printer");foreach(string p in PrinterSettings.InstalledPrinters)printer.Items.Add(p);
   if(!String.IsNullOrEmpty(existing.Printer)&&!printer.Items.Contains(existing.Printer))printer.Items.Add(existing.Printer);
   printer.SelectedIndex=String.IsNullOrEmpty(existing.Printer)?0:printer.Items.IndexOf(existing.Printer);
   copies.Value=Math.Max(1,Math.Min(99,existing.Copies));collate.Checked=existing.Collate;header.Value=Math.Max(9,Math.Min(16,existing.HeaderPoints));
   TableLayoutPanel panel=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,Padding=new Padding(12),AutoScroll=true};
   panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,115));panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   FlowLayoutPanel modes=new FlowLayoutPanel{AutoSize=true,FlowDirection=FlowDirection.TopDown,WrapContents=false};modes.Controls.Add(preview);modes.Controls.Add(direct);AddRow(panel,"Default action",modes);AddRow(panel,"Printer",printer);AddRow(panel,"Copies",copies);AddRow(panel,"Order",collate);AddRow(panel,"Patient header (pt)",header);AddRow(panel,"Pages",new Label{Text="All pages of each selected format",AutoSize=true});
   Label note=new Label{Text="Direct printing uses these saved settings, the format's page setup and the printer driver's defaults. Preview remains available from the patient menu.",AutoSize=true,MaximumSize=new Size(490,0),Padding=new Padding(12,2,12,2)};
   FlowLayoutPanel buttons=new FlowLayoutPanel{AutoSize=true,FlowDirection=FlowDirection.RightToLeft,WrapContents=false};
   Button cancel=Ui.Button("Cancel",delegate{DialogResult=DialogResult.Cancel;});Button save=Ui.Button("Save",delegate{Result=new PrintPreferences{Direct=direct.Checked,Printer=printer.SelectedIndex<=0?"":printer.SelectedItem.ToString(),Copies=(int)copies.Value,Collate=collate.Checked,HeaderPoints=(int)header.Value};Result.Validate();DialogResult=DialogResult.OK;});buttons.Controls.Add(cancel);buttons.Controls.Add(save);AcceptButton=save;CancelButton=cancel;
   Controls.Add(Ui.Stack(0,panel,note,buttons));
  }
  static void AddRow(TableLayoutPanel panel,string label,Control control){if(String.IsNullOrEmpty(control.Name))control.Name="Print:"+label;int row=panel.RowCount++;panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));panel.Controls.Add(new Label{Text=label,AutoSize=true,Anchor=AnchorStyles.Left,Margin=new Padding(0,6,6,6)},0,row);control.Anchor=AnchorStyles.Left|AnchorStyles.Right;control.Margin=new Padding(0,4,0,4);panel.Controls.Add(control,1,row);}
 }
 // Separate preparation, print policy and external print backend; no Office PIA or new dependency.
 public interface IFormatPrintBackend { void Preview(string file); void Submit(string file,PrintPreferences options,string resolvedPrinter); }
 public sealed class WordFormatPrintBackend:IFormatPrintBackend {
  public void Preview(string file){Ops.PrintPreview(file);}
  public void Preview(string file,string printer){WordPreview.Open(file,printer);}
  static object Call(object target,string name,params object[] args){return target.GetType().InvokeMember(name,BindingFlags.InvokeMethod|BindingFlags.OptionalParamBinding,null,target,args);}
  static object Get(object target,string name){return target.GetType().InvokeMember(name,BindingFlags.GetProperty,null,target,null);}
  static void Set(object target,string name,object value){target.GetType().InvokeMember(name,BindingFlags.SetProperty,null,target,new object[]{value});}
  static void Release(object obj){if(obj!=null&&Marshal.IsComObject(obj))Marshal.ReleaseComObject(obj);}
  public void Submit(string file,PrintPreferences options,string resolvedPrinter){
   options.Validate();if(String.IsNullOrEmpty(resolvedPrinter))throw new IOException("No printer was selected.");
   Type type=Type.GetTypeFromProgID("Word.Application");if(type==null)throw new IOException("Microsoft Word is not installed. The generated format has been retained.");
   object app=null,docs=null,doc=null,basic=null;
   try{
    app=Activator.CreateInstance(type);Set(app,"AutomationSecurity",3); // force-disable macros in this automation instance
    basic=Get(app,"WordBasic");
    // DoNotSetAsSysDefault avoids setting Windows' system-wide default printer.
    basic.GetType().InvokeMember("FilePrintSetup",BindingFlags.InvokeMethod|BindingFlags.OptionalParamBinding,null,basic,new object[]{resolvedPrinter,1},null,null,new string[]{"Printer","DoNotSetAsSysDefault"});
    string active=Convert.ToString(Get(app,"ActivePrinter"));
    if(!String.Equals(active,resolvedPrinter,StringComparison.OrdinalIgnoreCase)&&!active.StartsWith(resolvedPrinter+" on ",StringComparison.OrdinalIgnoreCase))throw new IOException("Word did not select the requested printer: "+resolvedPrinter+". No print submitted.");
    docs=Get(app,"Documents");doc=Call(docs,"Open",file,false,true);
    // Word 2007 Document.PrintOut: Background=false, all pages, document content,
    // configured copies, no print-to-file, configured collation. Remaining args optional.
    Call(doc,"PrintOut",false,false,0,Type.Missing,Type.Missing,Type.Missing,0,options.Copies,Type.Missing,0,false,options.Collate);
   }finally{
    try{if(doc!=null)Call(doc,"Close",0);}finally{
     try{if(app!=null)Call(app,"Quit",0);}finally{Release(doc);Release(docs);Release(basic);Release(app);}
    }
   }
  }
 }
 public static class FormatPrintService {
  public static string Prepare(Store store,Record record){Record r=store.Current[record.Id].Clone();string file=Ops.GenerateFormat(store,r);Attachment next=store.Attach(file,"Format");r.Attachments.RemoveAll(a=>a.Category=="Format");r.Attachments.Add(next);store.Save(r,"Generate examination format");return file;}
  public static void Dispatch(IFormatPrintBackend backend,string file,PrintPreferences options,bool direct,string printer){if(direct)backend.Submit(file,options,printer);else if(backend is WordFormatPrintBackend)((WordFormatPrintBackend)backend).Preview(file,printer);else backend.Preview(file);}
 }
 public partial class MainForm {
  bool PrintingInProgress;
  ToolStripButton printTool;
  void InstallPrintToolbar(){printTool=new ToolStripButton();printTool.DisplayStyle=ToolStripItemDisplayStyle.Text;printTool.Click+=delegate{Guard(Print);};toolbar.Items.Add(printTool);RefreshPrintCaption();}
  void RefreshPrintCaption(){if(printTool!=null)printTool.Text=s.Config.Printing.Direct?"Print Format (Direct)":"Print Format";}
  readonly IFormatPrintBackend printBackend=new WordFormatPrintBackend();
  void ConfigurePrinting(){using(PrintOptionsDialog d=new PrintOptionsDialog(s.Config.Printing)){if(d.ShowDialog(this)!=DialogResult.OK)return;s.Config.Printing=d.Result;s.SaveSettings();RefreshPrintCaption();RefreshPrinterSelector();}}
  void PrintRecords(List<Record> records,bool? overrideDirect){
   if(records.Count==0){MessageBox.Show("Select at least one examination to print.");return;}
   PrintPreferences options=s.Config.Printing.Clone();bool direct=overrideDirect.HasValue?overrideDirect.Value:options.Direct;string printer=null;
   try{printer=options.ResolvePrinter();}catch(Exception e){s.Log(e);MessageBox.Show(e.Message,"Printing");return;}
   PrintingInProgress=true;
   List<string> failures=new List<string>();List<KeyValuePair<string,string>> jobs=new List<KeyValuePair<string,string>>();int sent=0;
   try{
    foreach(Record r in records){string caption=r.Name+" — "+r.ExamType;try{jobs.Add(new KeyValuePair<string,string>(caption,FormatPrintService.Prepare(s,r)));}catch(Exception e){s.Log(e);failures.Add(caption+": "+e.Message);}}
    Reload();
    if(direct&&jobs.Count>0){
     // Word automation on its own STA; no printer dialog from RadRecord and no UI-thread blocking while jobs are submitted.
     using(Form progress=new Form{Text="Printing formats",Size=new Size(440,145),StartPosition=FormStartPosition.CenterParent,ControlBox=false,MinimizeBox=false,MaximizeBox=false}){
      Label text=new Label{Text="Submitting formats to printer…",TextAlign=ContentAlignment.MiddleCenter};ProgressBar bar=new ProgressBar{Minimum=0,Maximum=jobs.Count,Height=22};progress.Controls.Add(Ui.Stack(0,text,bar));
      bool finished=false;progress.FormClosing+=delegate(object sender,FormClosingEventArgs e){if(!finished)e.Cancel=true;};
      progress.Shown+=delegate{
       Thread worker=new Thread(delegate(){
        try{int completed=0;foreach(KeyValuePair<string,string> job in jobs){try{FormatPrintService.Dispatch(printBackend,job.Value,options,true,printer);sent++;}catch(Exception e){s.Log(e);failures.Add(job.Key+": "+e.Message+(direct?" (check the print queue before retrying)":""));}int done=++completed;progress.BeginInvoke((MethodInvoker)delegate{bar.Value=Math.Min(jobs.Count,done);});}}
        finally{progress.BeginInvoke((MethodInvoker)delegate{finished=true;progress.Close();});}
       });worker.SetApartmentState(ApartmentState.STA);worker.IsBackground=true;worker.Start();
      };
      progress.ShowDialog(this);
     }
    }else if(!direct){foreach(KeyValuePair<string,string> job in jobs)try{FormatPrintService.Dispatch(printBackend,job.Value,options,false,printer);sent++;}catch(Exception e){s.Log(e);failures.Add(job.Key+": "+e.Message+(direct?" (check the print queue before retrying)":""));}}
    AuditHistory.Activity(s,direct?"Print submission batch":"Print preview batch",sent+" successful submission(s) / preview request(s); "+failures.Count+" failure(s). Physical output not verified. "+String.Join("; ",jobs.Select(j=>j.Key).ToArray()));
    Status();status.Text+="  |  "+sent+(direct?" sent to printer":" Word preview(s) requested; check Word if not visible")+(failures.Count==0?"":"; "+failures.Count+" failed");
    if(failures.Count>0)MessageBox.Show(String.Join("\r\n",failures.ToArray()),"Printing — review failed or uncertain formats",MessageBoxButtons.OK,MessageBoxIcon.Warning);
   }finally{PrintingInProgress=false;}
  }
 }
}
