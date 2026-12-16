using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Reflection;
using Axisore.RadRecord;
class AuditSmoke {
 static void Need(bool ok,string why){if(!ok)throw new Exception(why);}
 static Record NewRecord(string name){return new Record{Id=Store.NewId(),PatientId=Store.NewId(),Name=name,Registration=name,Age="31",Gender="Male",ExamType="KUB",ExamDate="2026-12-10"};}
 [STAThread] static int Main(string[] args){try{
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  string root=Path.Combine(Path.GetFullPath(args[0]),"audit_"+Store.NewId());Store s=new Store(root);s.Config.PageSize=10;s.SaveSettings();Record r=NewRecord("First");string doc=s.PathOf("fixture.txt");Store.WriteNew(doc,new byte[]{1,2,3});r.Attachments.Add(s.Attach(doc,"Prescription"));s.Save(r);DateTime first=s.Created(r);string original=r.Revision;
  System.Threading.Thread.Sleep(20);Record later=NewRecord("Later");s.Save(later,"Register examination");r.Age="32";r.Attachments.Add(s.Attach(doc,"Report"));s.Save(r,"Attach documents");Need(s.Created(r)==first&&s.Created(later)>first,"Edit changed registration recency");
  int errors;List<AuditRow> rows=AuditHistory.Read(s,r.Id,out errors);Need(errors==0&&rows.Count==2,"Revision count");Need(rows[0].Action=="Attach documents"&&rows[0].Details.Contains("31 → 32")&&rows[0].Details.Contains("Added — Report: fixture.txt"),"Changed fields and named attachments");Need(rows[1].Source.StartsWith("Reconstructed")&&rows[1].After.Revision==original,"Legacy revision evidence");Need(rows[0].Before.Attachments.Count==1&&rows[0].After.Attachments.Count==2,"Historic document retrieval");Need(File.Exists(s.PathOf(rows[0].Before.Attachments[0].RelativePath)),"Prior file missing");
  AuditHistory.Activity(s,"Test activity","fictional data");rows=AuditHistory.Read(s,null,out errors);Need(rows.Any(x=>x.Action=="Test activity")&&rows.Any(x=>x.Action=="Settings saved"),"Global audit events and settings");Need(AuditHistory.Escape("=1").StartsWith("\"'="),"CSV formula protection");
  for(int i=0;i<11;i++)s.Save(NewRecord("Other "+i));s=new Store(root);Need(s.Created(r)==first,"Earliest time not retained on reload");
  using(MainForm f=new MainForm(s)){f.Show();Application.DoEvents();PatientGridControl g=(PatientGridControl)f.Controls.Find("PatientGrid",true)[0];Need(g.Rows.Count==10,"Pagination");g.Focus();MethodInfo key=g.GetType().GetMethod("ProcessCmdKey",BindingFlags.Instance|BindingFlags.NonPublic);object[] input={new Message(),Keys.Control|Keys.A};Need((bool)key.Invoke(g,input),"Ctrl+A not handled");Need(g.SelectedRows.Count==10,"Current page not fully selected");Label status=(Label)f.Controls.Find("StatusLine",true)[0];Need(status.Text.Contains("13 selected"),"Ctrl+A failed to select across pages");Need(g.Rows[0].Cells[0].Value.ToString()!="First","Edited old record incorrectly sorted first");f.Close();}
  Console.WriteLine("PASS audit snapshots, attachment diffs, recency, activity and cross-page Ctrl+A.");return 0;
 }catch(Exception e){Console.Error.WriteLine(e);return 1;}}
}
