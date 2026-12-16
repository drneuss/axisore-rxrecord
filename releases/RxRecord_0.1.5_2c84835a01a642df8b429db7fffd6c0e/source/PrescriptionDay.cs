using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.Globalization;

namespace Axisore.RadRecord {
 [Serializable] public sealed class PrescriptionCapture {
  public string Id, AcceptedUtc, Name, Registration, Age, Gender, Lmp, ReferringDoctor, Radiologist, Comments;
  public List<Attachment> Pages=new List<Attachment>();
 }
 // Unregistered prescription intake is not a patient or an examination. All revisions
 // and original attachments live under data/, including for complete database backup.
 internal static class PrescriptionDayStore {
  static string DayFolder(DateTime day){return "data/rx/"+day.ToString("yyyyMMdd",CultureInfo.InvariantCulture);}
  internal static List<PrescriptionCapture> ReadDay(Store s,DateTime day){
   string dir=s.PathOf(DayFolder(day));Dictionary<string,PrescriptionCapture> current=new Dictionary<string,PrescriptionCapture>();
   if(Directory.Exists(dir)){
    string[] paths=Directory.GetFiles(dir,"*.xml");Array.Sort(paths,StringComparer.Ordinal);
    foreach(string path in paths){PrescriptionCapture item=Store.Deserialize<PrescriptionCapture>(File.ReadAllBytes(path));if(String.IsNullOrEmpty(item.Id)||item.Pages==null)throw new IOException("Invalid prescription intake record: "+path);current[item.Id]=item;Store.ObserveStamp(path);}
   }
   return current.Values.OrderByDescending(x=>Store.Utc(x.AcceptedUtc)).ToList();
  }
  internal static void Save(Store s,PrescriptionCapture item){
   DateTime utc=Store.Utc(item.AcceptedUtc);if(utc==DateTime.MinValue||String.IsNullOrEmpty(item.Id))throw new IOException("Missing prescription identity or intake date.");
   DateTime day=utc.ToLocalTime().Date;string dir=s.PathOf(DayFolder(day));
   // Observe existing versions before allocating an ordered name, including after restart.
   if(Directory.Exists(dir)){string[] paths=Directory.GetFiles(dir,"*.xml");Array.Sort(paths,StringComparer.Ordinal);if(paths.Length>0)Store.ObserveStamp(paths[paths.Length-1]);}
   Store.WriteNew(Path.Combine(dir,Store.Stamp()+".xml"),Store.Serialize(item));
  }
  internal static PrescriptionCapture Accept(Store s,string path,int rotation){
   PrescriptionCapture item=new PrescriptionCapture{Id=Store.NewId(),AcceptedUtc=DateTime.UtcNow.ToString("o")};
   Attachment a=s.Attach(path,"Prescription");a.Rotation=rotation;item.Pages.Add(a);Save(s,item);return item;
  }
 }
 internal sealed class PrescriptionDayRow {
  internal PrescriptionCapture Capture;internal Record Record;internal List<Attachment> Pages;internal DateTime Accepted;
  internal string Key{get{return Capture!=null?"c:"+Capture.Id:"r:"+Record.Id;}}
  internal string Name{get{return (Capture!=null?Capture.Name:Record.Name)??"";}}
  internal string Registration{get{return (Capture!=null?Capture.Registration:Record.Registration)??"";}}
  internal string Filename{get{return Pages.Count==0?"":Pages[0].OriginalName;}}
 }
 public partial class MainForm {
  CheckBox rxDetailsCheck;FlowLayoutPanel rxExtra;TextBox rxSearch;DateTimePicker rxDate;ListView rxList;Panel rxPreview;Label rxCount,rxPage;Button rxPrev,rxNext,rxOpen;
  List<PrescriptionDayRow> rxRows=new List<PrescriptionDayRow>();DateTime rxDay=DateTime.MinValue;long rxGeneration=-1;int rxPageIndex,rxRotation;bool rxRefreshing;
  bool RxExtras{get{return prescriptionModeActive&&rxDetailsCheck!=null&&rxDetailsCheck.Checked;}}
  Control BuildDailyPrescriptions(){
   rxDetailsCheck=new CheckBox{Name="RxOptionalDetails",Text="Enable patient details and additional prescription controls",AutoSize=true,Checked=false,Margin=new Padding(4,5,4,5)};
   rxExtra=new FlowLayoutPanel{Name="RxOptionalControls",AutoSize=true,WrapContents=true,Visible=false};
   rxSearch=new TextBox{Name="RxSearch",Width=185,Margin=new Padding(4,7,4,4)};
   rxExtra.Controls.Add(new Label{Text="Search:",AutoSize=true,Margin=new Padding(4,10,0,0)});rxExtra.Controls.Add(rxSearch);
   rxDate=new DateTimePicker{Name="RxDate",Width=120,Format=DateTimePickerFormat.Custom,CustomFormat="dd MMM yyyy",Value=DateTime.Today,ShowCheckBox=true,Checked=false,Margin=new Padding(4,7,4,4)};rxExtra.Controls.Add(rxDate);rxDate.ValueChanged+=delegate{if(RxExtras)Guard(delegate{RefreshRxDay(true);});};
   rxEditButton=Ui.Button("Patient details…",delegate{Guard(RxEditSelected);});rxExtra.Controls.Add(rxEditButton);
   rxPagesButton=Ui.Button("Add pages…",delegate{Guard(RxAddPages);});rxExtra.Controls.Add(rxPagesButton);
   rxCopiesButton=Ui.Button("Save copies…",delegate{Guard(RxSaveCopies);});rxExtra.Controls.Add(rxCopiesButton);
   rxDetailsCheck.CheckedChanged+=delegate{rxExtra.Visible=rxDetailsCheck.Checked;rxExtra.Enabled=rxDetailsCheck.Checked;Guard(delegate{RefreshRxDay(true);});};
   rxSearch.TextChanged+=delegate{if(RxExtras)DrawRxRows(null);};
   rxList=new ListView{Name="DailyPrescriptions",View=View.Details,FullRowSelect=true,HideSelection=false,MultiSelect=true,Dock=DockStyle.Fill};
   rxList.Columns.Add("Accepted",75);rxList.Columns.Add("Prescription",195);rxList.Columns.Add("Patient",120);rxList.Columns.Add("Reg. no.",90);
   rxList.SelectedIndexChanged+=delegate{RxSelectionChanged();};
   rxCount=new Label{AutoSize=true,Padding=new Padding(4,5,4,5)};
   rxPreview=new Panel{Name="DailyPrescriptionPreview",Dock=DockStyle.Fill,BackColor=SystemColors.ControlLight};
   rxPage=new Label{AutoSize=true,Margin=new Padding(4,10,4,4)};
   FlowLayoutPanel navigation=new FlowLayoutPanel{AutoSize=true,WrapContents=true};
   rxPrev=Ui.Button("Previous page",delegate{if(rxPageIndex>0){rxPageIndex--;rxRotation=0;DrawRxPreview();}});rxNext=Ui.Button("Next page",delegate{PrescriptionDayRow row=RxSelected();if(row!=null&&rxPageIndex+1<row.Pages.Count){rxPageIndex++;rxRotation=0;DrawRxPreview();}});
   navigation.Controls.Add(rxPrev);navigation.Controls.Add(rxNext);navigation.Controls.Add(rxPage);
   navigation.Controls.Add(Ui.Button("Rotate left",delegate{rxRotation=(rxRotation+270)%360;DrawRxPreview();}));navigation.Controls.Add(Ui.Button("Rotate right",delegate{rxRotation=(rxRotation+90)%360;DrawRxPreview();}));
   rxOpen=Ui.Button("Open preview",delegate{Guard(delegate{PrescriptionDayRow row=RxSelected();if(row==null||row.Pages.Count==0)return;string path=s.PathOf(row.Pages[rxPageIndex].RelativePath);if(!ScanArrivalSession.Supported(path))throw new IOException("Unsupported prescription preview type.");System.Diagnostics.Process.Start(path);});});navigation.Controls.Add(rxOpen);
   SplitContainer split=new SplitContainer{Name="DailyPrescriptionSplit",Dock=DockStyle.Fill,Size=new Size(1000,450),SplitterDistance=420,Panel1MinSize=250,Panel2MinSize=250};
   split.Panel1.Controls.Add(Ui.Stack(2,RxSelectionBar(),rxCount,rxList));split.Panel2.Controls.Add(Ui.Stack(1,navigation,rxPreview));
   rxExtra.Enabled=false;RxUpdateSelection();return Ui.Stack(2,rxDetailsCheck,rxExtra,split);
  }
  PrescriptionDayRow RxSelected(){if(rxList==null||rxList.SelectedItems.Count==0)return null;ListViewItem focus=rxList.FocusedItem;return (focus!=null&&focus.Selected?focus:rxList.SelectedItems[0]).Tag as PrescriptionDayRow;}
  void RefreshRxDay(bool force){
   if(!prescriptionModeActive||rxList==null)return;DateTime day=RxExtras&&rxDate.Checked?rxDate.Value.Date:DateTime.Today;
   if(!force&&rxDay==day&&rxGeneration==s.Generation)return;
   List<PrescriptionDayRow> rows=new List<PrescriptionDayRow>();
   foreach(PrescriptionCapture item in PrescriptionDayStore.ReadDay(s,day))rows.Add(new PrescriptionDayRow{Capture=item,Pages=item.Pages,Accepted=Store.Utc(item.AcceptedUtc).ToLocalTime()});
   foreach(Record record in s.Current.Values.Where(x=>!x.Retired)){
    List<Attachment> pages=record.Attachments.Where(x=>x.Category=="Prescription").ToList();if(pages.Count==0)continue;
    List<DateTime> dates=pages.Select(x=>s.PrescriptionAccepted(x)).Where(x=>x!=DateTime.MinValue).Select(x=>x.ToLocalTime()).Where(x=>x.Date==day).ToList();
    if(dates.Count>0)rows.Add(new PrescriptionDayRow{Record=record,Pages=pages,Accepted=dates.Min()});
   }
   rxRows=rows.OrderByDescending(x=>x.Accepted).ThenBy(x=>x.Key,StringComparer.Ordinal).ToList();rxDay=day;rxGeneration=s.Generation;DrawRxRows(null);
  }
  void DrawRxRows(string selectKey){
   if(rxList==null)return;PrescriptionDayRow old=RxSelected();string key=selectKey??(old==null?null:old.Key);string searchText=RxExtras?rxSearch.Text.Trim():"";
   HashSet<string> keep=new HashSet<string>(RxSelection().Select(x=>x.Key),StringComparer.Ordinal);bool hadItems=rxList.Items.Count>0;
   string topKey=rxList.IsHandleCreated&&rxList.TopItem!=null?((PrescriptionDayRow)rxList.TopItem.Tag).Key:null;
   if(selectKey!=null){keep.Clear();keep.Add(selectKey);}
   rxRefreshing=true;rxList.BeginUpdate();try{
    rxList.Items.Clear();ListViewItem focused=null,firstSelected=null,top=null;
    foreach(PrescriptionDayRow row in rxRows){if(searchText.Length>0&&(row.Name+" "+row.Registration+" "+String.Join(" ",row.Pages.Select(x=>x.OriginalName).ToArray())).IndexOf(searchText,StringComparison.OrdinalIgnoreCase)<0)continue;
     ListViewItem item=new ListViewItem(new[]{row.Accepted.ToString("HH:mm:ss"),row.Filename,row.Name,row.Registration}){Tag=row};rxList.Items.Add(item);
     if(keep.Contains(row.Key)){item.Selected=true;if(firstSelected==null)firstSelected=item;if(row.Key==key)focused=item;}if(row.Key==topKey)top=item;
    }
    if(firstSelected==null&&rxList.Items.Count>0&&(!hadItems||keep.Count>0)){firstSelected=rxList.Items[0];firstSelected.Selected=true;}
    if(focused==null)focused=firstSelected;if(focused!=null)focused.Focused=true;
    if(top!=null&&rxList.IsHandleCreated)rxList.TopItem=top;else if(focused!=null)focused.EnsureVisible();
   }finally{rxList.EndUpdate();rxRefreshing=false;}
   RxUpdateSelection();
  }
  void DrawRxPreview(){
   if(rxPreview==null)return;while(rxPreview.Controls.Count>0)rxPreview.Controls[0].Dispose();PrescriptionDayRow row=RxSelected();int count=row==null?0:row.Pages.Count;
   rxPageIndex=Math.Min(Math.Max(0,rxPageIndex),Math.Max(0,count-1));rxPrev.Enabled=count>0&&rxPageIndex>0;rxNext.Enabled=count>0&&rxPageIndex+1<count;rxOpen.Enabled=count>0;rxPage.Text=count==0?"No selection":(rxPageIndex+1)+" / "+count;
   if(count==0){rxPreview.Controls.Add(new Label{Text="Select a prescription to preview.\r\nNewly accepted prescriptions appear here.",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter});return;}
   Attachment a=row.Pages[rxPageIndex];Control image=Ui.Preview(s.PathOf(a.RelativePath),(a.Rotation+rxRotation)%360);image.AllowDrop=true;
   image.DragEnter+=delegate(object sender,DragEventArgs e){e.Effect=e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;};
   image.DragDrop+=delegate(object sender,DragEventArgs e){if(e.Data.GetDataPresent(DataFormats.FileDrop))Guard(delegate{ImportPrescriptions((string[])e.Data.GetData(DataFormats.FileDrop));});};
   rxPreview.Controls.Add(image);
  }
  PrescriptionCapture AcceptSimplePrescription(string path,int rotation){
   PrescriptionCapture capture=PrescriptionDayStore.Accept(s,path,rotation);AuditHistory.Activity(s,"Accept prescription (without examination)",capture.Id+" | "+Path.GetFileName(path));
   return capture;
  }
  void RxEditSelected(){
   if(!RxExtras||rxList.SelectedItems.Count!=1)return;PrescriptionDayRow row=RxSelected();if(row!=null)RxEditRow(row);
  }
  void RxEditRow(PrescriptionDayRow row){
   if(!RxExtras||row==null)return;PrescriptionCapture c=row.Capture;Record r=row.Record;
   string[] fields={"Patient name","Registration no.","Age","Gender","LMP","Referring doctor","Radiologist / sonologist","Comments"};
   string[] values=c!=null?new[]{c.Name,c.Registration,c.Age,c.Gender,c.Lmp,c.ReferringDoctor,c.Radiologist,c.Comments}:new[]{r.Name,r.Registration,r.Age,r.Gender,r.Lmp,r.ReferringDoctor,r.Radiologist,r.Comments};
   using(Form form=new Form{Text="Optional patient details",Width=720,Height=540,MinimumSize=new Size(500,450),StartPosition=FormStartPosition.CenterParent}){
    TableLayoutPanel table=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,AutoScroll=true,Padding=new Padding(10)};table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,145));table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));Control[] boxes=new Control[fields.Length];
    for(int i=0;i<fields.Length;i++){table.RowStyles.Add(new RowStyle(i==fields.Length-1?SizeType.Percent:SizeType.Absolute,i==fields.Length-1?100:36));table.Controls.Add(new Label{Text=fields[i],AutoSize=true,Margin=new Padding(3,8,3,0)},0,i);if(i==6){ComboBox doctor=new ComboBox{Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDown};ClinicianDirectory.Fill(doctor,s.Config,values[i]);boxes[i]=doctor;}else boxes[i]=new TextBox{Text=values[i]??"",Dock=DockStyle.Fill,Multiline=i==fields.Length-1};table.Controls.Add(boxes[i],1,i);}
    FlowLayoutPanel buttons=new FlowLayoutPanel{AutoSize=true};buttons.Controls.Add(Ui.Button("Save details",delegate{form.DialogResult=DialogResult.OK;}));buttons.Controls.Add(Ui.Button("Cancel",delegate{form.DialogResult=DialogResult.Cancel;}));form.Controls.Add(Ui.Stack(0,table,buttons));if(form.ShowDialog(this)!=DialogResult.OK)return;
    string[] v=boxes.Select(x=>x.Text).ToArray();
    if(c!=null){c.Name=v[0];c.Registration=v[1];c.Age=v[2];c.Gender=v[3];c.Lmp=v[4];c.ReferringDoctor=v[5];c.Radiologist=v[6];c.Comments=v[7];PrescriptionDayStore.Save(s,c);AuditHistory.Activity(s,"Edit prescription details",c.Id);}
    else{r=s.Current[r.Id].Clone();r.Name=v[0];r.Registration=v[1];r.Age=v[2];r.Gender=v[3];r.Lmp=v[4];r.ReferringDoctor=v[5];r.Radiologist=v[6];r.Comments=v[7];s.Save(r,"Edit prescription patient details");fullWorkspaceDirty=true;}
   }
   RefreshRxDay(true);
  }
  void RxAddPages(){
   if(!RxExtras||rxList.SelectedItems.Count!=1)return;PrescriptionDayRow row=RxSelected();if(row==null)return;string[] paths=PickFiles("Add prescription pages","Prescription images / PDF|*.jpg;*.jpeg;*.png;*.bmp;*.tif;*.tiff;*.gif;*.pdf");
   foreach(string path in paths){if(!ScanArrivalSession.Supported(path))continue;Attachment page=s.Attach(path,"Prescription");if(row.Capture!=null){row.Capture.Pages.Add(page);PrescriptionDayStore.Save(s,row.Capture);AuditHistory.Activity(s,"Add prescription page",row.Capture.Id+" | "+page.OriginalName);}else{Record r=s.Current[row.Record.Id].Clone();r.Attachments.Add(page);s.Save(r,"Add prescription page");fullWorkspaceDirty=true;}}
   RefreshRxDay(true);
  }
  void RxSaveCopies(){if(RxExtras)RxExport(false);}
 }
}
