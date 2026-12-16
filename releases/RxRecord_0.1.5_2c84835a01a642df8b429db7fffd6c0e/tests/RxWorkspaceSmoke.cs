using System;
using System.IO;
using System.Windows.Forms;
using Axisore.RadRecord;
class RxWorkspaceSmoke {
 static Control Find(Control c,string name){if(c.Name==name)return c;foreach(Control child in c.Controls){Control hit=Find(child,name);if(hit!=null)return hit;}return null;}
 static void Need(bool ok,string why){if(!ok)throw new Exception(why);}
 [STAThread] static int Main(string[] args){try{
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  Store store=new Store(Path.Combine(args[0],"ui"));
  using(MainForm form=new MainForm(store)){
   Need(Find(form,"ScanNow") is Button,"Missing Scan Now");Need(Find(form,"ScannerSetup") is Button,"Missing Scanner settings");Need(Find(form,"SavedScanner") is Label,"Missing saved scanner label");Need(Find(form,"ScanMonitoringEnabled") is CheckBox,"Missing monitor toggle");
   Need(Find(form,"CurrentPrinter") is ComboBox,"Missing printer selector");Need(Find(form,"DailyPrescriptions") is ListView,"Missing daily list");
   Need(((ListView)Find(form,"DailyPrescriptions")).MultiSelect,"Prescription list must support multiple selection");Need(Find(form,"RxSelectAll") is Button&&Find(form,"RxClearSelection") is Button&&Find(form,"RxExportZip") is Button&&Find(form,"RxExportFiles") is Button,"Default selection/export controls missing");
   Need(Find(form,"DailyPrescriptionPreview")!=null,"Missing preview");Need(Find(form,"PatientGrid")==null&&Find(form,"WorkspaceMode")==null&&Find(form,"MainMenu")==null,"Full mode exposed");
   CheckBox extra=Find(form,"RxOptionalDetails") as CheckBox;Need(extra!=null&&!extra.Checked,"Optional controls enabled by default");
   Need(!Find(form,"RxOptionalControls").Enabled,"Optional controls not disabled");
   extra.Checked=true;Need(Find(form,"RxOptionalControls").Enabled,"Optional controls not enabled by checkbox");extra.Checked=false;
  }Console.WriteLine("PASS: standalone workspace construction and checkbox behavior. No physical device used.");return 0;
 }catch(Exception e){Console.Error.WriteLine(e);return 1;}}
}
