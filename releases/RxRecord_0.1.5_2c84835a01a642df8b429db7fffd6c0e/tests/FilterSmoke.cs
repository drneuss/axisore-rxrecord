using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Axisore.RadRecord;
class FilterSmoke {
 static void Need(bool ok,string why){if(!ok)throw new Exception(why);}
 static Record R(string name,string reg,string exam,string gender,string date){return new Record{Id=Store.NewId(),PatientId=Store.NewId(),Name=name,Registration=reg,ExamType=exam,Gender=gender,Age="31",ExamDate=date};}
 static T Find<T>(Form f,string key) where T:Control{return (T)f.Controls.Find(key,true)[0];}
 [STAThread] static int Main(string[] args){try{
  Record a=R("John Doe","K234","KUB","Male","2026-12-09"), b=R("Jane Doe","K235","Whole abdomen","Female","2026-12-10"), c=R("John Smith","K236","KUB","Male","2026-12-11");DateTime day=new DateTime(2026,12,10);
  Need(RecordFilter.Matches(b,"jane","235","whole","31","Female",day,day),"Same-day inclusive range");
  Need(!RecordFilter.Matches(a,"","","","","",day,day),"Earlier day excluded");
  Need(!RecordFilter.Matches(c,"","","","","",day,day),"Later day excluded");
  Need(!RecordFilter.Matches(b,"","","","","Male",null,null),"Male must not match Female");
  Need(RecordFilter.Matches(c,"john","","kub","","Male",day,null),"Open-ended start");
  Need(RecordFilter.Matches(a,"","","","","",null,day),"Open-ended end");
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  string root=Path.Combine(Path.GetFullPath(args[0]),"filters_"+Store.NewId());Store s=new Store(root);foreach(Record r in new[]{a,b,c})s.Save(r);
  using(MainForm f=new MainForm(s)){f.Show();Application.DoEvents();DataGridView g=Find<DataGridView>(f,"PatientGrid");Need(g.Rows.Count==3,"Initial filter should be unrestricted");
   DateTimePicker from=Find<DateTimePicker>(f,"FilterDateFrom"),to=Find<DateTimePicker>(f,"FilterDateTo");from.Value=day;to.Value=day;from.Checked=true;to.Checked=true;Application.DoEvents();Need(g.Rows.Count==1&&g.Rows[0].Cells[0].Value.ToString()=="Jane Doe","Date filter controls not applied");
   Find<Button>(f,"ClearFilters").PerformClick();Application.DoEvents();Need(g.Rows.Count==3,"Clear filters failed");
   Find<TextBox>(f,"FilterName").Text="John";Find<TextBox>(f,"FilterRegistration").Text="234";DateTime until=DateTime.Now.AddMilliseconds(500);while(DateTime.Now<until){Application.DoEvents();System.Threading.Thread.Sleep(10);}Need(g.Rows.Count==1&&g.Rows[0].Cells[0].Value.ToString()=="John Doe","Combined filters failed");f.Close();}
  Console.WriteLine("PASS record predicates and interactive filter controls");return 0;
 }catch(Exception e){Console.Error.WriteLine(e);return 1;}}
}
