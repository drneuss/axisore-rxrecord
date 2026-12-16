using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace Axisore.RadRecord {
 // A document export, not a patient-record interchange package. Original bytes and page order are retained.
 internal static class PrescriptionExport {
  static string Csv(string value){value=value??"";if(value.Length>0&&"=+-@\t\r\n".IndexOf(value[0])>=0)value="'"+value;return "\""+value.Replace("\"","\"\"")+"\"";}
  internal static string Write(Store store,IList<PrescriptionDayRow> rows,string destination,bool archive){return Write(store,rows,destination,archive,"7z");}
  internal static string Write(Store store,IList<PrescriptionDayRow> rows,string destination,bool archive,string format){
   if(rows==null||rows.Count==0)throw new IOException("Select at least one prescription.");
   string label="Prescriptions_"+DateTime.Now.ToString("yyyyMMdd_HHmmss",CultureInfo.InvariantCulture)+"_"+Store.NewId().Substring(0,12);
   string output=Path.Combine(destination,label+(archive?ArchiveBackend.Extension(format):""));
   List<ZipEntry> entries=new List<ZipEntry>();List<string> manifest=new List<string>{"Prescription,Accepted local time,Page,Original filename,Rotation degrees,Exported path"};
   int rowNumber=0;
   foreach(PrescriptionDayRow row in rows){
    rowNumber++;if(row.Pages==null||row.Pages.Count==0)throw new IOException("Selected prescription has no pages.");int pageNumber=0;
    foreach(Attachment a in row.Pages){
     pageNumber++;string source=store.PathOf(a.RelativePath);if(!File.Exists(source))throw new IOException("Prescription file is missing: "+a.OriginalName);
     string name=Path.GetFileName(a.OriginalName);if(String.IsNullOrEmpty(name))name=Path.GetFileName(source);
     // Short, numbered paths keep same-name scans distinct and page order stable.
     string ext=Path.GetExtension(name);if(ext.Length>12)ext="";
     string stem=Path.GetFileNameWithoutExtension(name);foreach(char ch in Path.GetInvalidFileNameChars())stem=stem.Replace(ch,'_');
     if(stem.Length>60)stem=stem.Substring(0,60);stem=stem.TrimEnd(' ','.');if(stem.Length==0)stem="scan";
     string rel=rowNumber.ToString("D6",CultureInfo.InvariantCulture)+"/"+pageNumber.ToString("D4",CultureInfo.InvariantCulture)+"_"+stem+ext;
     entries.Add(new ZipEntry{Name=rel,File=source});manifest.Add(String.Join(",",new[]{Csv(row.Key),Csv(row.Accepted.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture)),pageNumber.ToString(CultureInfo.InvariantCulture),Csv(name),a.Rotation.ToString(CultureInfo.InvariantCulture),Csv(rel)}));
    }
   }
   byte[] csv=new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes(String.Join("\r\n",manifest.ToArray())+"\r\n")).ToArray();
   if(archive){
    string index=store.PathOf("exports/"+Store.NewId()+".csv");Store.WriteNew(index,csv);
    entries.Add(new ZipEntry{Name="Prescription_index.csv",File=index});ArchiveBackend.Create(store,output,entries,format);
   }else{
    if(Directory.Exists(output)||File.Exists(output))throw new IOException("Export destination already exists.");
    Directory.CreateDirectory(output);
    foreach(ZipEntry entry in entries)Store.CopyNew(entry.File,Path.Combine(output,entry.Name.Replace('/',Path.DirectorySeparatorChar)));
    Store.WriteNew(Path.Combine(output,"Prescription_index.csv"),csv);
   }
   return output;
  }
 }
 public partial class MainForm {
  Button rxSelectAllButton,rxClearButton,rxZipButton,rxFolderButton,rxEditButton,rxPagesButton,rxCopiesButton;
  bool rxSelectionQueued;
  List<PrescriptionDayRow> RxSelection(){return rxList.Items.Cast<ListViewItem>().Where(i=>i.Selected).Select(i=>(PrescriptionDayRow)i.Tag).ToList();}
  Control RxSelectionBar(){
   FlowLayoutPanel bar=new FlowLayoutPanel{AutoSize=true,WrapContents=true,Name="RxSelectionBar"};
   rxSelectAllButton=Ui.Button("Select all",delegate{RxSetSelection(true);});rxSelectAllButton.Name="RxSelectAll";
   rxClearButton=Ui.Button("Clear selection",delegate{RxSetSelection(false);});rxClearButton.Name="RxClearSelection";
   rxZipButton=Ui.Button("Export 7z",delegate{Guard(delegate{RxExport(true);});});rxZipButton.Name="RxExportZip";
   rxFolderButton=Ui.Button("Export files",delegate{Guard(delegate{RxExport(false);});});rxFolderButton.Name="RxExportFiles";
   bar.Controls.AddRange(new Control[]{rxSelectAllButton,rxClearButton,rxZipButton,rxFolderButton});
   ContextMenuStrip context=new ContextMenuStrip();context.Items.Add("Select all",null,delegate{RxSetSelection(true);});context.Items.Add("Clear selection",null,delegate{RxSetSelection(false);});
   ToolStripItem copy=context.Items.Add("Copy selected rows",null,delegate{Guard(delegate{ListShortcuts.Copy(ListShortcuts.RowsText(rxList));});});
   ToolStripItem zip=context.Items.Add("Export selected to 7z…",null,delegate{Guard(delegate{RxExport(true);});});
   ToolStripItem legacyZip=context.Items.Add("Export selected to ZIP…",null,delegate{Guard(delegate{RxExport(true,"zip");});});
   ToolStripItem files=context.Items.Add("Export selected files…",null,delegate{Guard(delegate{RxExport(false);});});
   context.Opening+=delegate{copy.Enabled=zip.Enabled=legacyZip.Enabled=files.Enabled=rxList.SelectedItems.Count>0;};rxList.ContextMenuStrip=context;
   rxList.Disposed+=delegate{context.Dispose();};
   rxList.KeyDown+=delegate(object sender,KeyEventArgs e){if(!e.Control||e.Alt)return;if(e.KeyCode==Keys.A){e.SuppressKeyPress=true;RxSetSelection(true);}else if(e.KeyCode==Keys.C){e.SuppressKeyPress=true;Guard(delegate{ListShortcuts.Copy(ListShortcuts.RowsText(rxList));});}};
   rxList.MouseDown+=delegate(object sender,MouseEventArgs e){if(e.Button!=MouseButtons.Right)return;ListViewItem hit=rxList.GetItemAt(e.X,e.Y);if(hit==null)return;if(!hit.Selected){rxRefreshing=true;try{foreach(ListViewItem item in rxList.Items)item.Selected=false;hit.Selected=true;}finally{rxRefreshing=false;}}hit.Focused=true;RxSelectionChanged();};
   return bar;
  }
  void RxSetSelection(bool value){
   if(rxList==null)return;rxRefreshing=true;rxList.BeginUpdate();try{foreach(ListViewItem item in rxList.Items)item.Selected=value;if(value&&rxList.Items.Count>0&&(rxList.FocusedItem==null||!rxList.FocusedItem.Selected))rxList.Items[0].Focused=true;}finally{rxList.EndUpdate();rxRefreshing=false;}
   RxSelectionChanged();
  }
  void RxSelectionChanged(){
   if(rxRefreshing||rxList==null)return;
   // Native Ctrl/Shift selection may emit one event per row. Render once per message-loop turn.
   if(rxList.IsHandleCreated){if(rxSelectionQueued)return;rxSelectionQueued=true;rxList.BeginInvoke((MethodInvoker)delegate{rxSelectionQueued=false;if(!rxList.IsDisposed){RxUpdateSelection();}});}else RxUpdateSelection();
  }
  string rxPreviewKey;
  void RxUpdateSelection(){
   if(rxCount==null||rxList==null)return;int n=rxList.SelectedItems.Count;
   rxCount.Text=(rxDay==DateTime.Today?"Today's prescriptions":rxDay.ToString("dd MMM yyyy")+" prescriptions")+" — "+rxList.Items.Count+" / "+rxRows.Count+" | "+n+" selected";
   if(rxSelectAllButton!=null){rxSelectAllButton.Enabled=rxList.Items.Count>n;rxClearButton.Enabled=rxZipButton.Enabled=rxFolderButton.Enabled=n>0;}
   if(rxEditButton!=null){rxEditButton.Enabled=rxPagesButton.Enabled=n==1;rxCopiesButton.Enabled=n>0;}
   PrescriptionDayRow row=RxSelected();string key=row==null?null:row.Key;if(key!=rxPreviewKey){rxPageIndex=0;rxRotation=0;}rxPreviewKey=key;DrawRxPreview();
  }
  void RxExport(bool archive){RxExport(archive,"7z");}
  void RxExport(bool archive,string format){
   List<PrescriptionDayRow> rows=RxSelection();if(rows.Count==0)return;
   string destination=Folder(archive?"Export selected prescriptions as "+format.ToUpperInvariant():"Export selected prescription files");if(destination==null)return;
   Work("Exporting prescriptions",delegate{return PrescriptionExport.Write(s,rows,destination,archive,format);},delegate(string output){AuditHistory.Activity(s,archive?"Export prescriptions ("+format.ToUpperInvariant()+")":"Export prescription files",rows.Count+" prescription(s) | "+output);MessageBox.Show(this,"Exported "+rows.Count+" prescription(s).\r\n"+output,"Prescription export");});
  }
 }
}
