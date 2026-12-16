using System;
using System.Collections.Generic;
using System.Linq;
namespace Axisore.RadRecord {
 public static class ExamPlanning {
  // When editing, keep the selected original examination identity. New types get new examination IDs.
  // A deliberate replacement type is required if the original type was unchecked.
  public static List<Record> Build(Record old,bool editing,IEnumerable<string> types,string replacement,string name,string reg,string age,string gender,string lmp,string comments,string date){
   List<string> selected=types.Distinct(StringComparer.OrdinalIgnoreCase).ToList();if(selected.Count==0)throw new ArgumentException("Select at least one examination type.");
   if(editing&&old==null)throw new ArgumentException("An existing examination is required.");
   string primary=editing?selected.FirstOrDefault(t=>String.Equals(t,old.ExamType,StringComparison.OrdinalIgnoreCase)):null;
   if(editing&&primary==null){primary=selected.FirstOrDefault(t=>String.Equals(t,replacement,StringComparison.OrdinalIgnoreCase));if(primary==null)throw new ArgumentException("Choose which examination replaces the existing one.");}
   string pid=old==null?Store.NewId():old.PatientId;
   if(String.IsNullOrEmpty(pid))pid=Store.NewId();
   if(String.IsNullOrEmpty((reg??"").Trim()))reg=old!=null&&!String.IsNullOrEmpty(old.Registration)?old.Registration:"RR-"+Store.NewId().Substring(0,12).ToUpperInvariant();
   List<Record> result=new List<Record>();
   foreach(string type in selected){
    bool existing=editing&&String.Equals(type,primary,StringComparison.OrdinalIgnoreCase);
    Record r=existing?old.Clone():new Record{Id=Store.NewId(),PatientId=pid};
    // A shared prescription may cover multiple requested examinations. Give each association its own ID.
    // Do not share unrelated clinical attachments or previously generated worksheets.
    if(editing&&!existing)foreach(Attachment a in old.Attachments.Where(x=>x.Category=="Prescription"))r.Attachments.Add(new Attachment{Id=Store.NewId(),Category=a.Category,OriginalName=a.OriginalName,RelativePath=a.RelativePath,Rotation=a.Rotation});
    r.PatientId=pid;r.Name=name;r.Registration=reg;r.Age=age;r.Gender=gender;r.Lmp=lmp;r.Comments=comments;r.ExamDate=date;r.ExamType=type;
    result.Add(r);
   }
   return result;
  }
 }
}
