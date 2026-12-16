using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Windows.Forms;
namespace Axisore.RadRecord {
 // Matching evidence is separate from UI and storage. Never change DICOM headers.
 internal sealed class DicomEvidence {
  public string HeaderName="",FolderName="";
  public List<Record> HeaderMatches=new List<Record>(),FolderMatches=new List<Record>();
  public Record Automatic;
  public IEnumerable<Record> Candidates { get { return HeaderMatches.Concat(FolderMatches).GroupBy(r=>r.Id).Select(g=>g.First()); } }
  public bool SafeFor(Record r){return Automatic!=null&&r!=null&&Automatic.Id==r.Id;}
 }
 internal sealed class DicomNameIndex {
  readonly Dictionary<string,List<Record>> records=new Dictionary<string,List<Record>>(StringComparer.Ordinal);
  public DicomNameIndex(IEnumerable<Record> source){foreach(Record r in source){if(r.Retired)continue;string key=Normalize(r.Name);if(key.Length==0)continue;List<Record> list;if(!records.TryGetValue(key,out list)){list=new List<Record>();records.Add(key,list);}list.Add(r);}}
  // Keep full names. Strip only common bounded administrative / demographic tokens.
  public static string Normalize(string name){
   string n=(name??"").ToUpperInvariant().Trim();n=Regex.Replace(n,@"[_^,.;()\[\]{}]+"," ");
   n=Regex.Replace(n,@"^\s*(?:(?:MR|MRS|MS|MISS|DR)\s+|(?:[A-Z]{0,3}[- ]?\d+[A-Z]?)\s*[-:/]?\s+)+","");
   n=Regex.Replace(n,@"\s+\d{1,3}\s*(?:Y(?:RS?|EARS?)?\s*[/ -]?\s*[MF]?|[MF])\s*$","");
   n=Regex.Replace(n,@"\s+(?:[A-Z]{0,3}\d+[A-Z]?)\s*$","");
   return Regex.Replace(n,@"[^\p{L}]+"," ").Trim();
  }
  List<Record> Find(string name){List<Record> list;return records.TryGetValue(Normalize(name),out list)?new List<Record>(list):new List<Record>();}
  // Nearest matching ancestor wins. Use up to 3 ancestors so nested machine folders work.
  public DicomEvidence Evaluate(string header,IEnumerable<string> folders){
   DicomEvidence e=new DicomEvidence{HeaderName=header??""};e.HeaderMatches=Find(header);
   foreach(string folder in folders.Take(3)){if(e.FolderName.Length==0)e.FolderName=folder;List<Record> list=Find(folder);if(list.Count>0){e.FolderName=folder;e.FolderMatches=list;break;}}
   // A folder alone is a suggestion; a unique header match is automatic only if folder evidence does not contradict it.
   if(e.HeaderMatches.Count==1&&(e.FolderMatches.Count==0||e.FolderMatches.Any(r=>r.Id==e.HeaderMatches[0].Id)))e.Automatic=e.HeaderMatches[0];
   return e;
  }
  public static IEnumerable<string> FolderNames(string file){DirectoryInfo d=new FileInfo(file).Directory;for(int i=0;d!=null&&i<3;i++,d=d.Parent)yield return d.Name;}
 }
 public partial class MainForm {
  void ChooseDicomImport(){if(!Master)return;string mode=Ui.Choose("Import DICOM","Choose DICOM source", "Files","Folder","Cancel");if(mode=="Files")ImportDicomSources(PickFiles("Select DICOM files","All files|*.*"));else if(mode=="Folder"){string p=Folder("Select DICOM folder or parent containing patient folders");if(p!=null)ImportDicomSources(new[]{p});}}
  void ImportDicomSources(string[] sources){if(!Master)return;WithScannerPaused(delegate{List<string> all=sources.SelectMany(x=>Ops.Files(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();List<string> dicom=all.Where(Ops.IsDicom).ToList();if(dicom.Count==0){if(all.Count>0)MessageBox.Show(this,"No DICOM files found. Drop ordinary documents onto a patient row.","Import DICOM");return;}int added,skipped;List<string> errors=new List<string>();AttachDicomGroups(null,dicom,out added,out skipped,errors);if(added>0)Reload();MessageBox.Show(this,added+" DICOM file(s) attached; "+skipped+" skipped; "+errors.Count+" failed; "+(all.Count-dicom.Count)+" non-DICOM ignored.\r\n"+String.Join("\r\n",errors.ToArray()),"DICOM import results");});}
  // Group by containing folder AND header name; different names in one folder are never implicitly combined.
  void AttachDicomGroups(Record explicitTarget,IEnumerable<string> files,out int added,out int skipped,List<string> errors){
   added=0;skipped=0;DicomNameIndex index=new DicomNameIndex(s.Current.Values);
   var groups=files.Distinct(StringComparer.OrdinalIgnoreCase).Select(p=>new{Path=p,Header=Ops.DicomName(p)}).GroupBy(x=>new{Folder=Path.GetDirectoryName(x.Path).ToUpperInvariant(),Header=(x.Header??"").Trim().ToUpperInvariant()});
   foreach(var group in groups){
    var items=group.ToList();DicomEvidence evidence=index.Evaluate(items[0].Header,DicomNameIndex.FolderNames(items[0].Path));Record target=explicitTarget;
    if(target==null)target=evidence.Automatic;
    if(!evidence.SafeFor(target))target=ConfirmDicomGroup(evidence,target,items.Count,Path.GetDirectoryName(items[0].Path));
    if(target==null||!s.Current.ContainsKey(target.Id)||s.Current[target.Id].Retired){skipped+=items.Count;continue;}
    Record r=s.Current[target.Id].Clone();int copied=0;
    foreach(var item in items){try{r.Attachments.Add(s.Attach(item.Path,"DICOM"));copied++;}catch(Exception ex){s.Log(ex);errors.Add(Path.GetFileName(item.Path)+": "+ex.Message);}}
    if(copied>0){s.Save(r,"Attach DICOM — folder: "+evidence.FolderName+"; DICOM name: "+evidence.HeaderName);added+=copied;}
   }
  }
  Record ConfirmDicomGroup(DicomEvidence evidence,Record target,int count,string folder){
   List<Record> matches=evidence.Candidates.ToList();if(target==null&&matches.Count==1)target=matches[0];
   string text="DICOM files: "+count+"\r\nFolder: "+folder+"\r\nMatched folder name: "+(evidence.FolderMatches.Count==0?"(no matching name)":evidence.FolderName)+"\r\nDICOM patient name: "+(String.IsNullOrEmpty(evidence.HeaderName)?"(absent or unreadable)":evidence.HeaderName)+"\r\n\r\n";
   if(target!=null){text+="Proposed examination: "+target.Name+" | "+target.Registration+" | "+target.Age+" | "+target.Gender+" | "+target.ExamDate+" | "+target.ExamType+"\r\n\r\nConfirm this association? Yes = attach; No = choose another; Cancel = skip.";DialogResult answer=MessageBox.Show(this,text,"Confirm DICOM association",MessageBoxButtons.YesNoCancel,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button3);if(answer==DialogResult.Yes)return target;if(answer==DialogResult.Cancel)return null;}
   else {text+="No single examination can be identified safely. Choose an examination?";if(MessageBox.Show(this,text,"Identify DICOM patient",MessageBoxButtons.OKCancel,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return null;}
   if(matches.Count>0){Record pick=Ui.Pick(matches,"Select matching DICOM examination");if(pick!=null)return pick;if(MessageBox.Show(this,"Search all examinations instead?","DICOM association",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return null;}
   return Ui.Pick(s.Current.Values,"Select DICOM examination");
  }
 }
}
