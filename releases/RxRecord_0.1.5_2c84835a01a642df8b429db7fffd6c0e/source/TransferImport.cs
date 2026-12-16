using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
namespace Axisore.RadRecord {
 public sealed class TransferResult {
  public int NewRecords,Updated,Unchanged,Deferred,AlreadyProcessed,Attachments;
  public List<string> Details=new List<string>();
  public string Summary(){return "New examinations: "+NewRecords+"\r\nUpdated examinations: "+Updated+"\r\nUnchanged: "+Unchanged+"\r\nPreviously processed: "+AlreadyProcessed+"\r\nDeferred: "+Deferred+"\r\nDocuments added: "+Attachments+"\r\n\r\n"+String.Join("\r\n",Details.Take(20).ToArray())+(Details.Count>20?"\r\nAdditional details retained in the import result log.":"");}
 }
 public static class TransferImport {
  // Explicit field-level reconciliation; no ordering by remote clock or manifest insertion order.
  sealed class Field {public string Name;public Func<Record,string> Get;public Action<Record,string> Set;public Field(string n,Func<Record,string> g,Action<Record,string> s){Name=n;Get=g;Set=s;}}
  static readonly Field[] Fields={new Field("Name",r=>r.Name,(r,v)=>r.Name=v),new Field("Age",r=>r.Age,(r,v)=>r.Age=v),new Field("Gender",r=>r.Gender,(r,v)=>r.Gender=v),new Field("Registration",r=>r.Registration,(r,v)=>r.Registration=v),new Field("LMP",r=>r.Lmp,(r,v)=>r.Lmp=v),new Field("Comments",r=>r.Comments,(r,v)=>r.Comments=v),new Field("Examination type",r=>r.ExamType,(r,v)=>r.ExamType=v),new Field("Examination date",r=>r.ExamDate,(r,v)=>r.ExamDate=v),new Field("Referring doctor",r=>r.ReferringDoctor,(r,v)=>r.ReferringDoctor=v),new Field("Radiologist / sonologist",r=>r.Radiologist,(r,v)=>r.Radiologist=v)};
  static bool Same(string a,string b){return String.Equals(a??"",b??"",StringComparison.Ordinal);}
  static bool ValidRevision(string x){return x!=null&&System.Text.RegularExpressions.Regex.IsMatch(x,"^[0-9a-fA-F]{32}$");}
  static string Receipt(Store s,string rev){if(!ValidRevision(rev))throw new IOException("Invalid revision identity");return s.PathOf("data/imported-revisions/"+rev+".txt");}
  static string RecordedTarget(Store s,string rev){if(!ValidRevision(rev))return null;string p=Receipt(s,rev);return File.Exists(p)?File.ReadAllText(p).Trim():null;}
  // Stable links are independent of names, registration numbers and optional export history.
  static string LinkPath(Store s,string source){if(!ValidRevision(source))throw new IOException("Invalid examination identity");return s.PathOf("data/imported-links/"+source+".txt");}
  static string LinkedTarget(Store s,string source){string p=LinkPath(s,source);return File.Exists(p)?File.ReadAllText(p).Trim():null;}
  static string SnapshotPath(Store s,string revision){if(!ValidRevision(revision))throw new IOException("Invalid revision identity");return s.PathOf("data/imported-heads/"+revision+".xml");}
  static void Remember(Store s,Record incoming,string target){
   string link=LinkPath(s,incoming.Id),existing=LinkedTarget(s,incoming.Id);if(existing!=null&&!Same(existing,target))throw new IOException("Conflicting prior examination association");
   if(existing==null)Store.WriteNew(link,Encoding.UTF8.GetBytes(target));
   string snapshot=SnapshotPath(s,incoming.Revision);if(!File.Exists(snapshot))Store.WriteNew(snapshot,Store.Serialize(incoming));
   string receipt=Receipt(s,incoming.Revision);if(!File.Exists(receipt))Store.WriteNew(receipt,Encoding.UTF8.GetBytes(target));
  }
  static string Label(Record r){return (r.Name??"")+" | "+(r.Registration??"")+" | "+(r.ExamType??"");}
  public static List<Record> Heads(Transfer t){
   if(t==null||String.IsNullOrEmpty(t.Id)||t.Records==null)throw new IOException("Invalid RadRecord manifest");
   HashSet<string> all=new HashSet<string>();foreach(Record r in t.Records)if(r==null||!ValidRevision(r.Id)||!ValidRevision(r.PatientId)||!ValidRevision(r.Revision)||!all.Add(r.Revision))throw new IOException("Invalid or duplicate record revision in package");
   List<Record> heads=new List<Record>();HashSet<string> explicitHeads=new HashSet<string>(t.CurrentRevisions??new List<string>());
   if(explicitHeads.Any(x=>!all.Contains(x)))throw new IOException("Current revision missing from package");
   foreach(var group in t.Records.GroupBy(x=>x.Id)){
    List<Record> candidates;if(explicitHeads.Count>0)candidates=group.Where(x=>explicitHeads.Contains(x.Revision)).ToList();
    else{HashSet<string> parents=new HashSet<string>(group.Select(x=>x.PreviousRevision));candidates=group.Where(x=>!parents.Contains(x.Revision)).ToList();}
    if(candidates.Count!=1)throw new IOException("Cannot establish a unique current revision for "+Label(group.First())+". Original package retained; re-export current records or resolve the source history.");
    heads.Add(candidates[0]);
   }return heads;
  }
  static List<Record> Ancestors(Record head,Dictionary<string,Record> chain){List<Record> list=new List<Record>();HashSet<string> seen=new HashSet<string>{head.Revision};Record p=head;while(!String.IsNullOrEmpty(p.PreviousRevision)&&chain.ContainsKey(p.PreviousRevision)){if(!seen.Add(p.PreviousRevision))throw new IOException("Cyclic record revision history");p=chain[p.PreviousRevision];if(p.Id!=head.Id)throw new IOException("Cross-record revision chain");list.Add(p);}return list;}
  static Record BaseRecord(Store s,Record dest,Record head,List<Record> ancestors){Dictionary<string,Record> local=s.History(dest.Id).ToDictionary(r=>r.Revision);foreach(Record node in (new[]{head}).Concat(ancestors)){
   Record b;if(!String.IsNullOrEmpty(node.PreviousRevision)&&local.TryGetValue(node.PreviousRevision,out b))return b;
   if(node!=head&&Same(RecordedTarget(s,node.Revision),dest.Id))return node;
   if(!String.IsNullOrEmpty(node.PreviousRevision)&&Same(RecordedTarget(s,node.PreviousRevision),dest.Id)){
    string p=SnapshotPath(s,node.PreviousRevision);if(File.Exists(p)){Record prior=Store.Deserialize<Record>(File.ReadAllBytes(p));if(Same(prior.Id,head.Id)&&Same(prior.Revision,node.PreviousRevision))return prior;}
   }
  }return null;}
  static string SafeAttachment(string root,string rel){if(String.IsNullOrEmpty(rel)||Path.IsPathRooted(rel))throw new IOException("Invalid attachment path");string p=Path.GetFullPath(Path.Combine(root,rel.Replace('/',Path.DirectorySeparatorChar)));if(!p.StartsWith(Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new IOException("Unsafe attachment path");return p;}
  public static TransferResult ImportPackage(Store s,string path,Func<Record,string> match,Func<Record,string,string,string,string> conflict){
   string folder=s.PathOf("data/imports/"+Store.NewId());Directory.CreateDirectory(folder);string copy=Path.Combine(folder,Path.GetFileName(path));Store.CopyNew(path,copy);string extracted=Path.Combine(folder,"x");ArchiveBackend.Extract(copy,extracted);string[] manifests=Directory.GetFiles(extracted,"manifest.xml",SearchOption.AllDirectories);if(manifests.Length!=1)throw new IOException("Expected one RadRecord manifest");Transfer t=Store.Deserialize<Transfer>(File.ReadAllBytes(manifests[0]));TransferResult result=Apply(s,t,Path.GetDirectoryName(manifests[0]),match,conflict);Store.WriteNew(Path.Combine(folder,"result.txt"),Encoding.UTF8.GetBytes(result.Summary()+"\r\n\r\nComplete details:\r\n"+String.Join("\r\n",result.Details.ToArray())));return result;
  }
  public static TransferResult Apply(Store s,Transfer t,string attachmentRoot,Func<Record,string> match,Func<Record,string,string,string,string> conflict){
   if(s.Config.Role!="Master")throw new IOException("Only the master imports clinical packages");
   List<Record> heads=Heads(t);Dictionary<string,Record> chain=t.Records.ToDictionary(r=>r.Revision);TransferResult result=new TransferResult();
   foreach(Record incoming in heads){string label=Label(incoming);if(incoming.Retired){result.Deferred++;result.Details.Add(label+": retired source record, not applied");continue;}
    List<Record> ancestors=Ancestors(incoming,chain);string mapped=RecordedTarget(s,incoming.Revision);bool processed=mapped!=null||s.Revisions.Contains(incoming.Revision);string target=mapped;
    if(String.IsNullOrEmpty(target))target=RecordedTarget(s,incoming.PreviousRevision);
    if(String.IsNullOrEmpty(target))foreach(Record prior in ancestors){target=RecordedTarget(s,prior.Revision);if(!String.IsNullOrEmpty(target))break;}
    string linked=LinkedTarget(s,incoming.Id);
    if(!String.IsNullOrEmpty(target)&&!String.IsNullOrEmpty(linked)&&!Same(target,linked)){result.Deferred++;result.Details.Add(label+": conflicting previous associations; not applied");continue;}
    if(String.IsNullOrEmpty(target))target=linked;
    if(String.IsNullOrEmpty(target)&&s.Current.ContainsKey(incoming.Id))target=incoming.Id;
    Record dest=null;if(!String.IsNullOrEmpty(target))s.Current.TryGetValue(target,out dest);
    if(dest==null&&!String.IsNullOrEmpty(target)){result.Deferred++;result.Details.Add(label+": previously linked examination is missing; not applied");continue;}
    Record existingPatient=null;
    if(dest==null){List<Record> candidates=s.Current.Values.Where(x=>!x.Retired&&!String.IsNullOrEmpty(Ops.Norm(incoming.Name))&&Ops.Norm(x.Name)==Ops.Norm(incoming.Name)&&!String.IsNullOrEmpty(incoming.Registration)&&String.Equals(x.Registration,incoming.Registration,StringComparison.OrdinalIgnoreCase)&&Same(x.ExamDate,incoming.ExamDate)&&Same(x.ExamType,incoming.ExamType)).ToList();
     if(candidates.Count==1)dest=candidates[0];else{
      target=match(incoming);if(target==null){result.Deferred++;result.Details.Add(label+": match deferred");continue;}
      if(target.StartsWith("patient:",StringComparison.Ordinal)){
       string id=target.Substring(8);if(!s.Current.TryGetValue(id,out existingPatient)||existingPatient.Retired)throw new IOException("Selected patient no longer exists");
      }else if(target!=incoming.Id){if(!s.Current.TryGetValue(target,out dest))throw new IOException("Selected examination no longer exists");}
     }
    }
    if(dest!=null&&dest.Retired){result.Deferred++;result.Details.Add(label+": target is retired; reconciliation required");continue;}
    bool isNew=dest==null;Record next=isNew?incoming.Clone():dest.Clone();if(isNew){next.Attachments.Clear();next.Revision=null;if(existingPatient!=null)next.PatientId=existingPatient.PatientId;}
    List<string> changes=new List<string>();bool defer=false;Record basis=isNew?null:BaseRecord(s,dest,incoming,ancestors);
    if(!isNew&&!processed)foreach(Field field in Fields){string old=field.Get(dest),value=field.Get(incoming);if(value==null&&(field.Name=="Referring doctor"||field.Name=="Radiologist / sonologist"))continue; // older packages lack these fields; absence is not a correction
     if(Same(old,value))continue;
     if(basis!=null&&Same(value,field.Get(basis)))continue; // source did not change this field
     bool safe=!processed&&basis!=null&&Same(old,field.Get(basis));
     if(!safe){string choice=conflict(dest,field.Name,old??"",value??"");if(choice=="Skip"||choice==null){defer=true;break;}if(choice.StartsWith("Value:",StringComparison.Ordinal))value=choice.Substring(6);else if(choice!="Use incoming")continue;}
     if(Same(old,value))continue;field.Set(next,value);changes.Add(field.Name+": "+(old??"")+" -> "+(value??""));
    }
    if(defer){result.Deferred++;result.Details.Add(label+": conflicting changes deferred");continue;}
    // Check all new files before copying any of them. Existing clinical associations are never dropped.
    HashSet<string> knownAttachments=new HashSet<string>(next.Attachments.Select(a=>a.Id));
    if(!isNew)foreach(Record previous in s.History(dest.Id))foreach(Attachment a in previous.Attachments)knownAttachments.Add(a.Id);
    List<Attachment> additions=incoming.Attachments.Where(a=>!knownAttachments.Contains(a.Id)).ToList();
    foreach(Attachment a in additions){string file=SafeAttachment(attachmentRoot,a.RelativePath);if(!File.Exists(file))throw new IOException("Missing incoming attachment: "+a.OriginalName);}
    foreach(Attachment a in additions){Attachment local=s.Attach(SafeAttachment(attachmentRoot,a.RelativePath),a.Category);local.Id=a.Id;local.Rotation=a.Rotation;local.OriginalName=a.OriginalName;next.Attachments.Add(local);changes.Add("Added "+a.Category+": "+a.OriginalName);}
    if(!processed)s.PreserveIncoming(incoming);if(isNew||changes.Count>0){s.Save(next,isNew?"Import new satellite examination":"Import satellite changes");if(isNew)result.NewRecords++;else result.Updated++;result.Attachments+=additions.Count;result.Details.Add(label+": "+(isNew?(existingPatient==null?"registered new entry; ":"new examination for existing patient; "):"updated; ")+String.Join("; ",changes.ToArray()));}else if(processed){result.AlreadyProcessed++;result.Details.Add(label+": already processed; no changes applied");}else{result.Unchanged++;result.Details.Add(label+": no changes applied");}
    Remember(s,incoming,next.Id);
   }return result;
  }
 }
}
