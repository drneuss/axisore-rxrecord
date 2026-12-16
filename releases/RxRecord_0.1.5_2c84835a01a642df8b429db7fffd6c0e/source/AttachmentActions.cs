using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
namespace Axisore.RadRecord {
 public partial class MainForm {
  // Avoid scanner prompts interrupting a modal document or template operation.
  void WithScannerPaused(Action action){bool was= scanner.Enabled;scanner.Stop();try{action();}finally{if(was&&!IsDisposed&&!Disposing)scanner.Start();}}
  void AddCategory(Record target,string category,bool folder){
   if(!Master)return;
   if(target==null){MessageBox.Show(this,"Select a patient examination first.","Add documents");return;}
   WithScannerPaused(delegate{
    string label=category=="Extra"?"extra documents":category=="DICOM"?"DICOM":category.ToLowerInvariant();
    string[] paths;
    if(folder){string p=Folder("Select "+label+" folder for "+target.Name);if(p==null)return;paths=new[]{p};}
    else paths=PickFiles("Add "+label+" — "+target.Name+" / "+target.Registration+" / "+target.ExamType,"All files|*.*");
    AttachDocuments(target,paths,category);
   });
  }
  void AttachDocuments(Record target,string[] sources,string explicitCategory){
   if(!Master||target==null||!s.Current.ContainsKey(target.Id)||s.Current[target.Id].Retired)return;
   if(explicitCategory!=null&&!new[]{"Prescription","Report","DICOM","Extra"}.Contains(explicitCategory))throw new ArgumentException("Unknown category");
   WithScannerPaused(delegate{
    List<string> paths=sources.SelectMany(x=>Ops.Files(x)).ToList();if(paths.Count==0)return;
    List<KeyValuePair<string,bool>> classified=paths.Select(p=>new KeyValuePair<string,bool>(p,Ops.IsDicom(p))).ToList();
    string category=explicitCategory;
    if(category==null&&classified.Any(x=>!x.Value)){
     category=Ui.Choose("Attach as","Attach non-DICOM files as:","Prescription","Report","Extra","Cancel");
     if(category=="Cancel")category=null;
    }
    Record r=s.Current[target.Id].Clone();int added=0,skipped=0;
    List<string> errors=new List<string>();
    try{
     foreach(KeyValuePair<string,bool> item in classified){
      if(item.Value)continue;
      if(category=="DICOM"||category==null){skipped++;continue;}
      try{r.Attachments.Add(s.Attach(item.Key,category));added++;}
      catch(Exception e){s.Log(e);errors.Add(Path.GetFileName(item.Key)+": "+e.Message);}
     }
    }finally{if(added>0)s.Save(r,"Attach documents");}
    int dicomAdded,dicomSkipped;AttachDicomGroups(target,classified.Where(x=>x.Value).Select(x=>x.Key),out dicomAdded,out dicomSkipped,errors);added+=dicomAdded;skipped+=dicomSkipped;if(added>0)Reload();
    if(skipped>0||errors.Count>0)MessageBox.Show(this,added+" attached; "+skipped+" skipped; "+errors.Count+" failed.\r\n"+String.Join("\r\n",errors.ToArray()),"Attachment results");
    else if(added>0)status.Text+="  |  "+added+" file(s) attached";
   });
  }
 }
}
