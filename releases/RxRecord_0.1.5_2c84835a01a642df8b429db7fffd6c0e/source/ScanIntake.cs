using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

namespace Axisore.RadRecord {
 // Pure arrival/stability policy. Existing files are never marked accepted merely because
 // they were present at startup. Enabling catch-up can therefore still present them.
 internal sealed class ScanArrivalPolicy {
  readonly Dictionary<string,string> baseline=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  readonly Dictionary<string,string> previous=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  internal bool Initialized{get;private set;}
  internal void Reset(){baseline.Clear();previous.Clear();Initialized=false;}
  internal List<KeyValuePair<string,string>> Observe(IDictionary<string,string> snapshot,bool includeEarlier){
   if(!Initialized){foreach(KeyValuePair<string,string> item in snapshot)baseline[item.Key]=item.Value;Initialized=true;}
   foreach(string path in baseline.Keys.ToArray()){string value;if(!snapshot.TryGetValue(path,out value)||value!=baseline[path])baseline.Remove(path);}
   foreach(string path in previous.Keys.ToArray())if(!snapshot.ContainsKey(path))previous.Remove(path);
   List<KeyValuePair<string,string>> ready=new List<KeyValuePair<string,string>>();
   foreach(KeyValuePair<string,string> item in snapshot){
    string prior;bool stable=previous.TryGetValue(item.Key,out prior)&&prior==item.Value;
    previous[item.Key]=item.Value;
    if(stable&&(includeEarlier||!baseline.ContainsKey(item.Key)))ready.Add(item);
   }
   return ready;
  }
 }
 internal sealed class ScanArrivalSession {
  readonly ScanArrivalPolicy policy=new ScanArrivalPolicy();
  string folder="";
  internal bool Available{get;private set;}
  internal string FolderPath{get{return folder;}}
  internal static bool Supported(string path){return new[]{".jpg",".jpeg",".png",".bmp",".tif",".tiff",".gif",".pdf"}.Contains(Path.GetExtension(path).ToLowerInvariant());}
  internal static string Signature(string path){FileInfo fi=new FileInfo(path);return path+"|"+fi.Length+"|"+fi.LastWriteTimeUtc.Ticks;}
  internal void Prime(string path){folder=path??"";policy.Reset();Available=false;Poll(false);}
  internal List<KeyValuePair<string,string>> Poll(bool includeEarlier){
   List<KeyValuePair<string,string>> empty=new List<KeyValuePair<string,string>>();
   if(String.IsNullOrEmpty(folder)){Available=false;return empty;}
   try{
    Dictionary<string,string> snapshot=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    foreach(string path in Directory.GetFiles(folder))if(Supported(path))snapshot[path]=Signature(path);
    Available=true;return policy.Observe(snapshot,includeEarlier);
   }catch(IOException){Available=false;return empty;}
    catch(UnauthorizedAccessException){Available=false;return empty;}
    catch(System.Security.SecurityException){Available=false;return empty;}
    catch(ArgumentException){Available=false;return empty;}
    catch(NotSupportedException){Available=false;return empty;}
  }
 }
 public partial class MainForm {
  ScanArrivalSession scanSession;
  ToolStripMenuItem earlierScansSetting, monitorSetting;
  ToolStripMenuItem CreateMonitorSetting(){monitorSetting=new ToolStripMenuItem("Enable scanner monitoring"){Checked=s.Config.ScanMonitoringEnabled};monitorSetting.Click+=delegate{Guard(delegate{SetMonitoring(!s.Config.ScanMonitoringEnabled);});};return monitorSetting;}
  void SetMonitoring(bool enabled){
   if(!Master)return;bool prior=s.Config.ScanMonitoringEnabled;if(prior==enabled)return;
   s.Config.ScanMonitoringEnabled=enabled;try{s.SaveSettings();}catch{s.Config.ScanMonitoringEnabled=prior;UpdatePrescriptionStatus();throw;}
   // Re-enabling establishes a new live baseline. Catch-up remains independently optional.
   if(enabled)scanSession.Prime(s.Config.Scanner);UpdatePrescriptionStatus();
  }
  void ChooseScannerFolder(){if(!Master)return;string folder=Folder("Scanner output folder");if(folder!=null)SetScannerFolder(folder);}
  void SetScannerFolder(string folder){
   if(!Master)return;string prior=s.Config.Scanner;
   if(String.Equals(prior,folder,StringComparison.OrdinalIgnoreCase))return;
   s.Config.Scanner=folder;try{s.SaveSettings();}catch{s.Config.Scanner=prior;throw;}
   if(s.Config.ScanMonitoringEnabled)scanSession.Prime(folder);UpdatePrescriptionStatus();
  }
  ToolStripMenuItem CreateEarlierScansSetting(){
   earlierScansSetting=new ToolStripMenuItem("Include scans from between sessions"){Checked=s.Config.IncludeEarlierScans};
   earlierScansSetting.Click+=delegate{Guard(delegate{SetEarlierScans(!s.Config.IncludeEarlierScans);});};return earlierScansSetting;
  }
  void SetEarlierScans(bool value){
   if(!Master)return;bool prior=s.Config.IncludeEarlierScans;
   if(value!=prior){s.Config.IncludeEarlierScans=value;try{s.SaveSettings();}catch{s.Config.IncludeEarlierScans=prior;UpdatePrescriptionStatus();throw;}}
   UpdatePrescriptionStatus();
  }
  void ScanTick(){
   if(!Master||scanDialog||PatientMenuOpen||PrintingInProgress||filterDelay.Enabled)return;
   if(!s.Config.ScanMonitoringEnabled){UpdatePrescriptionStatus();return;}
   if(!String.Equals(scanSession.FolderPath,s.Config.Scanner??"",StringComparison.OrdinalIgnoreCase))scanSession.Prime(s.Config.Scanner);
   List<KeyValuePair<string,string>> ready=scanSession.Poll(s.Config.IncludeEarlierScans);UpdatePrescriptionStatus();
   foreach(KeyValuePair<string,string> item in ready){
    if(scanSeen.Contains(item.Value))continue;
    string marker=ScanMarker(item.Value);if(File.Exists(marker)){scanSeen.Add(item.Value);continue;}
    if(!ScanReady(item.Key,item.Value))continue;
    AcceptPrescription(item.Key,item.Value);break;
   }
  }
  static bool ScanReady(string path,string signature){try{using(FileStream f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.None)){return ScanArrivalSession.Signature(path)==signature;}}catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}}
  string ScanMarker(string signature){return s.PathOf("data/scans/"+Store.PasswordHash("scan",signature).Replace('/','_').Replace('+','-').Replace('=','_')+".txt");}
  // Same acceptance and registration workflow for live, catch-up and explicitly selected files.
  // Cancelled registration remains pending, as in the previous full workflow.
  bool AcceptPrescription(string path,string signature){
   if(!Master||scanDialog)return false;scanDialog=true;
   try{using(ScanDialog dialog=new ScanDialog(path,prescriptionModeActive)){
    if(dialog.ShowDialog(this)!=DialogResult.OK)return false;
    PrescriptionCapture captured=null;
    if(dialog.Choice=="ACCEPT"&&prescriptionModeActive){captured=AcceptSimplePrescription(path,dialog.Rotation);}
    else if(dialog.Choice=="NEW PATIENT"){if(!Register(null,false,path,dialog.Rotation))return false;}
    else if(dialog.Choice=="EXISTING PATIENT"){Record record=Ui.Pick(s.Current.Values,"Existing patient");if(record==null||!Register(record,false,path,dialog.Rotation))return false;}
    else if(dialog.Choice!="REJECT")return false;
    string marker=ScanMarker(signature);
    if(!File.Exists(marker))Store.WriteNew(marker,System.Text.Encoding.UTF8.GetBytes(dialog.Choice+"\r\n"+signature));
    scanSeen.Add(signature);if(prescriptionModeActive){RefreshRxDay(true);if(captured!=null){DrawRxRows("c:"+captured.Id);if(RxExtras)RxEditRow(new PrescriptionDayRow{Capture=captured,Pages=captured.Pages,Accepted=Store.Utc(captured.AcceptedUtc).ToLocalTime()});}}return true;
   }}finally{scanDialog=false;}
  }
  void ImportPrescriptions(string[] paths){
   if(!Master)return;
   foreach(string path in paths){
    if(!File.Exists(path)||!ScanArrivalSession.Supported(path)){MessageBox.Show(this,"Select prescription images or PDFs. Unsupported item: "+Path.GetFileName(path),"Import prescription");continue;}
    string signature=ScanArrivalSession.Signature(path);
    if(!ScanReady(path,signature)){MessageBox.Show(this,"File is not ready or is in use: "+Path.GetFileName(path),"Import prescription");continue;}
    if(File.Exists(ScanMarker(signature))&&MessageBox.Show(this,"This file has already been processed. Open it again?\r\n"+Path.GetFileName(path),"Import prescription",MessageBoxButtons.YesNo)!=DialogResult.Yes)continue;
    if(!AcceptPrescription(path,signature))break;
   }
  }
 }
}
