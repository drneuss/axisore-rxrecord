using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Axisore.RadRecord;
class LayoutSmoke {
 static void Need(bool value,string message){if(!value)throw new Exception(message);}
 static IEnumerable<Control> AllControls(Control parent){foreach(Control child in parent.Controls){yield return child;foreach(Control sub in AllControls(child))yield return sub;}}
 static Control Find(Form form,string name){Control[] c=form.Controls.Find(name,true);Need(c.Length==1,"Missing or duplicate control: "+name);return c[0];}
 static Rectangle Bounds(Control c){return c.RectangleToScreen(c.ClientRectangle);}
 static void Check(Form f,string name){Control c=Find(f,name);Need(c.Visible&&c.Width>0&&c.Height>0,"Invisible or empty: "+name);Need(Bounds(f).Contains(Bounds(c)),"Outside form: "+name);for(Control parent=c.Parent;parent!=null&&parent!=f;parent=parent.Parent)Need(Bounds(parent).Contains(Bounds(c)),"Clipped by parent: "+name);}
 static void Ordered(Form f,string a,string b){Need(Bounds(Find(f,a)).Bottom<=Bounds(Find(f,b)).Top,"Overlap or incorrect order: "+a+" / "+b);}
 [STAThread] static int Main(string[] args){try{
 Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
 string root=Path.Combine(Path.GetFullPath(args[0]),"layout_"+Store.NewId());Directory.CreateDirectory(root);Store s=new Store(root);
 using(MainForm f=new MainForm(s)){f.WindowState=FormWindowState.Normal;f.Show();
 foreach(Size size in new[]{new Size(850,520),new Size(1024,700),new Size(1280,800)}){f.Size=size;Application.DoEvents();f.PerformLayout();Application.DoEvents();
 foreach(string name in new[]{"MainMenu","MainToolbar","SearchBar","PatientFilters","DateFilters","DoctorFilters","MainSplit","PatientGrid","PageBar","StatusLine","DocumentList","DocumentPreview","DocumentActions","DocumentEditActions"})Check(f,name);
 Ordered(f,"MainMenu","MainToolbar");Ordered(f,"MainToolbar","SearchBar");Ordered(f,"SearchBar","PatientFilters");Ordered(f,"PatientFilters","DateFilters");Ordered(f,"DateFilters","DoctorFilters");Ordered(f,"DoctorFilters","MainSplit");Ordered(f,"PatientGrid","PageBar");Ordered(f,"MainSplit","StatusLine");Ordered(f,"DocumentList","DocumentPreview");Ordered(f,"DocumentPreview","DocumentActions");Ordered(f,"DocumentActions","DocumentEditActions");
 DataGridView grid=(DataGridView)Find(f,"PatientGrid");Need(grid.ColumnHeadersVisible&&grid.ColumnHeadersHeight>0&&grid.Columns.Count==13&&grid.Columns["ReferringDoctor"].DisplayIndex==2&&grid.Columns["Radiologist"].DisplayIndex==3&&grid.Columns["ReferringDoctor"].Visible&&grid.Columns["Radiologist"].Visible,"Grid header missing");Need(Find(f,"FilterReferringDoctor") is TextBox&&((ComboBox)Find(f,"FilterRadiologist")).DropDownStyle==ComboBoxStyle.DropDown,"Incorrect doctor filter control types");Console.WriteLine("PASS layout bounds: "+f.Size);}
 f.Size=new Size(1280,800);Application.DoEvents();f.PerformLayout();Application.DoEvents();
 DataGridView visibleGrid=(DataGridView)Find(f,"PatientGrid");Need(visibleGrid.Columns["ReferringDoctor"].Displayed&&visibleGrid.Columns["Radiologist"].Displayed,"Doctor columns not displayed at standard resolution");
 ToolStripMenuItem settings=(ToolStripMenuItem)((MenuStrip)Find(f,"MainMenu")).Items[1];ToolStripMenuItem tips=null;foreach(ToolStripItem item in settings.DropDownItems)if(item.Text=="Show tooltips")tips=(ToolStripMenuItem)item;Need(tips!=null&&tips.Checked,"Tooltip option missing or disabled by default");
 Need(InterfaceTips.ActiveFor(f)&&InterfaceTips.TextFor(f,Find(f,"FilterDateFrom")).Contains("Tick"),"Main window help missing");tips.PerformClick();Need(!tips.Checked&&!InterfaceTips.ActiveFor(f)&&!visibleGrid.ShowCellToolTips&&!new Store(root).Config.ShowTooltips,"Disable toggle failed");
 using(EntryDialog disabledEntry=new EntryDialog(s,null,false,null,0)){Need(!InterfaceTips.ActiveFor(disabledEntry),"New dialogue ignored disabled setting");}
 tips.PerformClick();Need(tips.Checked&&InterfaceTips.ActiveFor(f)&&visibleGrid.ShowCellToolTips&&new Store(root).Config.ShowTooltips,"Enable toggle failed");
 ComboBox mode=(ComboBox)Find(f,"WorkspaceMode");Need(mode.SelectedIndex==0&&mode.Visible,"Full workspace is not default");
 TextBox retainedSearch=(TextBox)Find(f,"GeneralSearch");retainedSearch.Text="Synthetic query";Application.DoEvents();
 mode.SelectedIndex=1;Application.DoEvents();f.PerformLayout();Application.DoEvents();
 Check(f,"WorkspaceMode");Check(f,"PrescriptionWorkspace");Check(f,"EarlierScans");Check(f,"ImportPrescription");Check(f,"PrescriptionIntakeStatus");
 foreach(string hidden in new[]{"MainMenu","MainToolbar","SearchBar","PatientFilters","DateFilters","DoctorFilters","MainSplit","PatientGrid","PageBar","StatusLine","DocumentList","DocumentPreview"})Need(!Find(f,hidden).Visible&&!Find(f,hidden).Enabled,"Full workspace exposed in prescription mode: "+hidden);
 Need(f.MainMenuStrip==null&&new Store(root).Config.PrescriptionOnly,"Mode preference not persisted or hidden menu still active");
 Check(f,"DailyPrescriptions");Check(f,"DailyPrescriptionPreview");Check(f,"RxOptionalDetails");
 CheckBox optional=(CheckBox)Find(f,"RxOptionalDetails");Need(!optional.Checked&&!Find(f,"RxOptionalControls").Visible&&!Find(f,"RxOptionalControls").Enabled,"Optional controls not disabled by default");
 optional.Checked=true;Application.DoEvents();Need(Find(f,"RxOptionalControls").Visible&&Find(f,"RxOptionalControls").Enabled,"Optional controls failed to enable");
 optional.Checked=false;Application.DoEvents();Need(!Find(f,"RxOptionalControls").Visible&&!Find(f,"RxOptionalControls").Enabled,"Optional controls failed to hide");
 string testScan=s.PathOf("data/layout-scan.jpg");Store.WriteNew(testScan,new byte[]{1,2,3});PrescriptionCapture scan=PrescriptionDayStore.Accept(s,testScan,0);
 using(ScanDialog simple=new ScanDialog(testScan,true)){Need(AllControls(simple).Any(c=>c is Button&&c.Text=="ACCEPT")&&AllControls(simple).Any(c=>c is Button&&c.Text=="REJECT")&&!AllControls(simple).Any(c=>c is Button&&c.Text=="NEW PATIENT"),"Basic acceptance requires patient details");}
 mode.SelectedIndex=0;mode.SelectedIndex=1;Application.DoEvents();optional.Checked=true;Application.DoEvents();optional.Checked=false;Application.DoEvents();
 Need(((ListView)Find(f,"DailyPrescriptions")).Items.Count==1&&s.Current.Count==0,"Saved independent prescription not visible or created phantom patient");
 CheckBox catchup=(CheckBox)Find(f,"EarlierScans");Need(!catchup.Checked,"Catch-up enabled by default");catchup.Checked=true;Need(new Store(root).Config.IncludeEarlierScans,"Catch-up UI did not save");catchup.Checked=false;Need(!new Store(root).Config.IncludeEarlierScans,"Catch-up UI did not reset");
 using(EntryDialog intake=new EntryDialog(s,null,false,null,0,true)){
  Need(intake.Controls.Find("ManageRadiologists",true).Length==0,"Management button exposed in prescription entry");
  Need(!AllControls(intake).Any(c=>c is Button&&c.Text=="PRINT FORMAT"),"Print command exposed in prescription entry");
 }
 mode.SelectedIndex=0;Application.DoEvents();Need(visibleGrid.Visible&&visibleGrid.Enabled&&f.MainMenuStrip!=null&&retainedSearch.Text=="Synthetic query"&&!new Store(root).Config.PrescriptionOnly,"Full workspace or retained filter not restored");
 Need(!Find(f,"PrescriptionWorkspace").Visible,"Prescription workspace still visible in full mode");
 f.Close();}
 Need(ClinicianDirectory.Change(s,null,"Dr. Listed"),"Could not add listed doctor");
 using(EntryDialog entry=new EntryDialog(s,null,false,null,0)){
  entry.Show();Application.DoEvents();TextBox referring=(TextBox)Find(entry,"EntryReferringDoctor");ComboBox performing=(ComboBox)Find(entry,"EntryRadiologistSonologist");
  Need(InterfaceTips.ActiveFor(entry)&&InterfaceTips.TextFor(entry,performing).Contains("type"),"Registration tooltip missing");
  Need(performing.DropDownStyle==ComboBoxStyle.DropDown&&Find(entry,"ManageRadiologists") is Button,"Doctor write-in unavailable");
  Need(performing.Items.Contains("Dr. Listed"),"Listed clinician missing");performing.SelectedItem="Dr. Listed";Need(performing.Text=="Dr. Listed","Selection failed");referring.Text="Unlisted referring doctor";performing.Text="Unlisted sonologist";
  Need(referring.Text=="Unlisted referring doctor"&&performing.Text=="Unlisted sonologist","Write-in name not retained");Need(!ClinicianDirectory.Names(s.Config).Contains("Unlisted sonologist"),"Write-in silently changed directory");entry.Close();
 }return 0;}catch(Exception e){Console.Error.WriteLine(e);return 1;}}
}
