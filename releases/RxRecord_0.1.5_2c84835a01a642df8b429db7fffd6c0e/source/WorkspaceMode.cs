using System;
using System.Drawing;
using System.Windows.Forms;

namespace Axisore.RadRecord {
 public partial class MainForm {
  bool prescriptionModeActive,fullWorkspaceDirty,updatingWorkspace;
  Control fullWorkspace,prescriptionWorkspace;
  ComboBox workspaceMode;
  CheckBox earlierScansCheck, monitoringCheck;
  Label prescriptionStatus;
  // Standalone entry point: no full workspace or mode selector is constructed.
  void BuildStandalonePrescription(){
   if(!Master)throw new InvalidOperationException("RxRecord requires its own independent repository.");
   prescriptionModeActive=true;
   FlowLayoutPanel bar=new FlowLayoutPanel{Name="RxRecordToolbar",AutoSize=true,WrapContents=true,Padding=new Padding(6,3,6,3)};
   monitoringCheck=new CheckBox{Name="ScanMonitoringEnabled",Text="Enable monitoring",AutoSize=true,Checked=s.Config.ScanMonitoringEnabled,Margin=new Padding(6,7,8,3)};
   monitoringCheck.CheckedChanged+=delegate{if(!updatingWorkspace)Guard(delegate{SetMonitoring(monitoringCheck.Checked);});};bar.Controls.Add(monitoringCheck);
   AddPrinterSelector(bar);
   CheckBox tips=new CheckBox{Name="RxShowTooltips",Text="Show tooltips",Checked=s.Config.ShowTooltips,AutoSize=true,Margin=new Padding(8,7,6,3)};
   tips.CheckedChanged+=delegate{if(updatingWorkspace)return;Guard(delegate{bool prior=s.Config.ShowTooltips;s.Config.ShowTooltips=tips.Checked;try{s.SaveSettings();}catch{s.Config.ShowTooltips=prior;updatingWorkspace=true;try{tips.Checked=prior;}finally{updatingWorkspace=false;}throw;}InterfaceTips.SetEnabled(s.Config.ShowTooltips);});};bar.Controls.Add(tips);
   Button password=Ui.Button("Startup password…",delegate{Guard(Password);});bar.Controls.Add(password);
   prescriptionWorkspace=BuildPrescriptionWorkspace();Controls.Add(Ui.Stack(1,bar,prescriptionWorkspace));
   MainMenuStrip=null;UpdatePrescriptionStatus();
  }
  void InstallWorkspace(Control full){
   fullWorkspace=full;
   if(!Master){FlowLayoutPanel printBar=new FlowLayoutPanel{AutoSize=true,WrapContents=true,Padding=new Padding(6,3,6,3)};AddPrinterSelector(printBar);Controls.Add(Ui.Stack(1,printBar,full));return;}
   FlowLayoutPanel modeBar=new FlowLayoutPanel{Name="WorkspaceModeBar",AutoSize=true,WrapContents=true,Padding=new Padding(6,3,6,3)};
   modeBar.Controls.Add(new Label{Text="Mode:",AutoSize=true,Margin=new Padding(3,7,5,0)});
   workspaceMode=new ComboBox{Name="WorkspaceMode",DropDownStyle=ComboBoxStyle.DropDownList,Width=185,Margin=new Padding(0,3,6,3)};
   workspaceMode.Items.AddRange(new object[]{"Full RadRecord","Prescription Only"});workspaceMode.SelectedIndex=0;
   modeBar.Controls.Add(workspaceMode);
   monitoringCheck=new CheckBox{Name="ScanMonitoringEnabled",Text="Enable monitoring",AutoSize=true,Checked=s.Config.ScanMonitoringEnabled,Margin=new Padding(6,7,8,3)};
   monitoringCheck.CheckedChanged+=delegate{if(!updatingWorkspace)Guard(delegate{SetMonitoring(monitoringCheck.Checked);});};modeBar.Controls.Add(monitoringCheck);AddPrinterSelector(modeBar);
   Panel host=new Panel{Name="WorkspaceHost",Dock=DockStyle.Fill};full.Dock=DockStyle.Fill;host.Controls.Add(full);
   prescriptionWorkspace=BuildPrescriptionWorkspace();prescriptionWorkspace.Dock=DockStyle.Fill;prescriptionWorkspace.Visible=false;host.Controls.Add(prescriptionWorkspace);
   Controls.Add(Ui.Stack(1,modeBar,host));
   workspaceMode.SelectedIndexChanged+=delegate{if(updatingWorkspace)return;if(busy||PrintingInProgress){updatingWorkspace=true;try{workspaceMode.SelectedIndex=prescriptionModeActive?1:0;}finally{updatingWorkspace=false;}return;}Guard(delegate{ChangeWorkspaceMode(workspaceMode.SelectedIndex==1);});};
  }
  Control BuildPrescriptionWorkspace(){
   TableLayoutPanel content=new TableLayoutPanel{Name="PrescriptionWorkspace",Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,Padding=new Padding(8),BackColor=SystemColors.Window};
   content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   content.RowStyles.Add(new RowStyle(SizeType.AutoSize));content.RowStyles.Add(new RowStyle(SizeType.AutoSize));content.RowStyles.Add(new RowStyle(SizeType.AutoSize));content.RowStyles.Add(new RowStyle(SizeType.AutoSize));content.RowStyles.Add(new RowStyle(SizeType.Percent,100));
   Label heading=new Label{Text="Prescription intake",AutoSize=true,Font=new Font(Font,FontStyle.Bold),Padding=new Padding(0,0,0,8)};content.Controls.Add(heading,0,0);
   FlowLayoutPanel commands=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,WrapContents=true};
   Button now=new Button{Name="ScanNow",Text="SCAN NOW",Font=new Font("Segoe UI",15,FontStyle.Bold),Size=new Size(185,62),Margin=new Padding(4),BackColor=Color.FromArgb(18,83,137),ForeColor=Color.White,UseVisualStyleBackColor=false};now.Click+=delegate{Guard(ScanNow);};commands.Controls.Add(now);
   Button manual=Ui.Button("Import prescription…",delegate{Guard(delegate{ImportPrescriptions(PickFiles("Import prescriptions","Prescription images / PDF|*.jpg;*.jpeg;*.png;*.bmp;*.tif;*.tiff;*.gif;*.pdf"));});});manual.Name="ImportPrescription";commands.Controls.Add(manual);
   commands.Controls.Add(Ui.Button("Scanner folder…",delegate{Guard(ChooseScannerFolder);}));AddScannerSetup(commands);

   content.Controls.Add(commands,0,1);
   earlierScansCheck=new CheckBox{Name="EarlierScans",Text="Include scans from between sessions",AutoSize=true,Margin=new Padding(4,8,4,8)};
   earlierScansCheck.CheckedChanged+=delegate{if(!updatingWorkspace)Guard(delegate{SetEarlierScans(earlierScansCheck.Checked);});};content.Controls.Add(earlierScansCheck,0,2);
   prescriptionStatus=new Label{Name="PrescriptionIntakeStatus",Dock=DockStyle.Fill,AutoSize=true,TextAlign=ContentAlignment.MiddleLeft,BorderStyle=BorderStyle.FixedSingle,Padding=new Padding(4),ForeColor=SystemColors.ControlText};content.Controls.Add(prescriptionStatus,0,3);content.Controls.Add(BuildDailyPrescriptions(),0,4);
   content.AllowDrop=true;prescriptionStatus.AllowDrop=true;
   DragEventHandler enter=delegate(object sender,DragEventArgs e){e.Effect=e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;};
   DragEventHandler drop=delegate(object sender,DragEventArgs e){if(e.Data.GetDataPresent(DataFormats.FileDrop))Guard(delegate{ImportPrescriptions((string[])e.Data.GetData(DataFormats.FileDrop));});};
   content.DragEnter+=enter;content.DragDrop+=drop;prescriptionStatus.DragEnter+=enter;prescriptionStatus.DragDrop+=drop;rxList.AllowDrop=true;rxList.DragEnter+=enter;rxList.DragDrop+=drop;rxPreview.AllowDrop=true;rxPreview.DragEnter+=enter;rxPreview.DragDrop+=drop;
   return content;
  }
  void InitializeWorkspaceMode(){if(Master)ApplyWorkspaceMode(s.Config.PrescriptionOnly);}
  void ChangeWorkspaceMode(bool value){
   if(!Master)return;bool prior=s.Config.PrescriptionOnly;
   if(value!=prior){s.Config.PrescriptionOnly=value;try{s.SaveSettings();}catch{s.Config.PrescriptionOnly=prior;ApplyWorkspaceMode(prior);throw;}}
   ApplyWorkspaceMode(value);
  }
  void ApplyWorkspaceMode(bool value){
   updatingWorkspace=true;SuspendLayout();try{
    prescriptionModeActive=value;workspaceMode.SelectedIndex=value?1:0;
    fullWorkspace.Visible=!value;fullWorkspace.Enabled=!value;prescriptionWorkspace.Visible=value;prescriptionWorkspace.Enabled=value;
    MainMenuStrip=value?null:menu;
    if(value)prescriptionWorkspace.BringToFront();else fullWorkspace.BringToFront();
   }finally{ResumeLayout(true);updatingWorkspace=false;}
   if(!value&&fullWorkspaceDirty){fullWorkspaceDirty=false;Reload();}
   if(value)rxGeneration=-1;
   UpdatePrescriptionStatus();
  }
  void UpdatePrescriptionStatus(){
   if(earlierScansSetting!=null)earlierScansSetting.Checked=s.Config.IncludeEarlierScans;
   if(monitorSetting!=null)monitorSetting.Checked=s.Config.ScanMonitoringEnabled;
   if(earlierScansCheck==null)return;
   bool prior=updatingWorkspace;updatingWorkspace=true;try{earlierScansCheck.Checked=s.Config.IncludeEarlierScans;monitoringCheck.Checked=s.Config.ScanMonitoringEnabled;}finally{updatingWorkspace=prior;}
   string folder=s.Config.Scanner??"";
   string state=!s.Config.ScanMonitoringEnabled?"Monitoring disabled. Saved folder: "+(folder.Length==0?"(none)":folder):folder.Length==0?"Monitoring enabled; choose a scanner folder to begin.":!scanSession.Available?"Scanner folder is unavailable. Waiting for it to become accessible.\r\n"+folder:"Waiting for prescriptions in:\r\n"+folder;
   string policy=s.Config.IncludeEarlierScans?"New and previously unprocessed scans are included.":"Only new arrivals or changed files during this monitoring session are suggested.";
   string text=state+"  |  "+policy+"  |  Drop a prescription image or PDF here.";
   if(prescriptionStatus.Text!=text)prescriptionStatus.Text=text;RefreshRxDay(false);
  }
 }
}
