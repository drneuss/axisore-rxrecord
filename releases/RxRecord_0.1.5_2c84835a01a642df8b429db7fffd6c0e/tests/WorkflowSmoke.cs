using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
using Axisore.RadRecord;
class WorkflowSmoke {
 static void Need(bool condition,string label){if(!condition)throw new Exception(label);}
 class FakePrinter:IFormatPrintBackend {
  public int Previews,Submissions;public string Printer;public int Copies;public bool Collate;
  public void Preview(string file){Previews++;}
  public void Submit(string file,PrintPreferences options,string printer){Submissions++;Printer=printer;Copies=options.Copies;Collate=options.Collate;}
 }
 static Record RecordFor(string name){return new Record{Id=Store.NewId(),PatientId=Store.NewId(),Name=name,ExamType="Whole abdomen",ExamDate="2026-12-10"};}
 static DataGridView Grid(MainForm f){return (DataGridView)f.Controls.Find("PatientGrid",true)[0];}
 static bool MenuHas(DataGridView g,string caption){return g.ContextMenuStrip.Items.Cast<ToolStripItem>().Any(x=>x.Text.StartsWith(caption,StringComparison.Ordinal));}
 [STAThread] static int Main(string[] args){try{
 Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
 string root=Path.Combine(Path.GetFullPath(args[0]),"workflow_"+Store.NewId());Directory.CreateDirectory(root);Store s=new Store(root);
 // Old settings without printing fields retain preview as the default.
 string xml="<Settings><Centre>Old centre</Centre></Settings>";
 Settings legacy=Store.Deserialize<Settings>(System.Text.Encoding.UTF8.GetBytes(xml));Need(legacy.Printing!=null&&!legacy.Printing.Direct&&legacy.Printing.Copies==1&&legacy.Printing.Collate,"Legacy settings defaults");
 s.Config.Printing=new PrintPreferences{Direct=true,Printer="Test printer",Copies=2,Collate=false};s.SaveSettings();Store reloaded=new Store(root);Need(reloaded.Config.Printing.Direct&&reloaded.Config.Printing.Printer=="Test printer"&&reloaded.Config.Printing.Copies==2&&!reloaded.Config.Printing.Collate,"Saved print preferences");
 FakePrinter backend=new FakePrinter();FormatPrintService.Dispatch(backend,"sample.docx",reloaded.Config.Printing,true,"Test printer");FormatPrintService.Dispatch(backend,"sample.docx",reloaded.Config.Printing,false,null);Need(backend.Previews==1&&backend.Submissions==1&&backend.Printer=="Test printer"&&backend.Copies==2&&!backend.Collate,"Preview/direct routing and options");
 bool invalid=false;try{new PrintPreferences{Copies=0}.Validate();}catch(ArgumentOutOfRangeException){invalid=true;}Need(invalid,"Invalid copy count accepted");
 foreach(string name in new[]{"Alpha","Beta","Gamma"})s.Save(RecordFor(name));
 using(MainForm f=new MainForm(s)){f.Show();Application.DoEvents();DataGridView g=Grid(f);Need(g.Rows.Count==3,"Missing records");Need(g.ContextMenuStrip!=null&&MenuHas(g,"Edit patient")&&MenuHas(g,"Print directly")&&MenuHas(g,"Attach files")&&MenuHas(g,"Merge selected"),"Master actions missing");
 g.ClearSelection();g.Rows[0].Selected=true;g.Rows[1].Selected=true;f.SelectPatientForContext(1);Need(g.CurrentRow.Index==1&&g.SelectedRows.Count==2,"Right click on selected row lost multi-selection");f.SelectPatientForContext(2);Need(g.CurrentRow.Index==2&&g.SelectedRows.Count==1&&g.Rows[2].Selected,"Right click on unselected row did not target only that row");f.Close();}
 s.Config.Role="Satellite";s.SaveSettings();using(MainForm f=new MainForm(s)){f.Show();Application.DoEvents();DataGridView g=Grid(f);Need(MenuHas(g,"Edit patient")&&MenuHas(g,"Print directly")&&MenuHas(g,"Export selected")&&!MenuHas(g,"Attach files")&&!MenuHas(g,"Merge selected")&&!MenuHas(g,"View record history")&&!MenuHas(g,"Export selected table"),"Satellite action restrictions");f.Close();}
 Console.WriteLine("PASS: settings compatibility/persistence, fake printer routing, record context targeting, multi-selection and role menu restrictions. No actual Word or printer invoked.");return 0;
 }catch(Exception e){Console.Error.WriteLine(e);return 1;}}
}
