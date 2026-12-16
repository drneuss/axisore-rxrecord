using System;
using System.IO;
using System.Xml;
using System.Xml.Serialization;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Security.Cryptography;

namespace Axisore.RadRecord {
 [Serializable] public class Attachment { public string Id, Category, OriginalName, RelativePath; public int Rotation; }
 [Serializable] public class Record {
  public string Id, PatientId, Revision, PreviousRevision, Origin, ModifiedUtc, Name, Age, Gender, Lmp, Comments, Registration, ExamType, ExamDate;
  public string ReferringDoctor, Radiologist;
  public string AuditAction; public bool Retired; public List<Attachment> Attachments = new List<Attachment>();
  public Record Clone() { Record r=(Record)MemberwiseClone();r.Attachments=Attachments.Select(a=>new Attachment{Id=a.Id,Category=a.Category,OriginalName=a.OriginalName,RelativePath=a.RelativePath,Rotation=a.Rotation}).ToList();return r; }
 }
 [Serializable] public class Settings { public string Centre="", Scanner="", Role="Master", Terminal="", PasswordSalt="", PasswordHash=""; public int PageSize=50; public bool ShowTooltips=true; public bool IncludeEarlierScans=false, PrescriptionOnly=false; public bool ScanMonitoringEnabled=true; public ScannerProfile Acquisition=new ScannerProfile(); public PrintPreferences Printing=new PrintPreferences(); public List<Template> Templates=new List<Template>(); public List<string> Radiologists=new List<string>(); }
 [Serializable] public class Template { public string Name, Path; }
 [Serializable] public class Transfer { public string Id, Terminal, Centre; public List<Record> Records=new List<Record>(); public List<string> CurrentRevisions=new List<string>(); }
 public class Store {
  public readonly string Root; public Settings Config; public Dictionary<string,Record> Current=new Dictionary<string,Record>();
  public Dictionary<string,DateTime> FirstRecorded=new Dictionary<string,DateTime>();
  public long Generation{get;private set;}
  readonly Dictionary<string,DateTime> prescriptionDates=new Dictionary<string,DateTime>(StringComparer.OrdinalIgnoreCase);
  readonly Dictionary<string,List<string>> historyPaths=new Dictionary<string,List<string>>();
  public HashSet<string> Revisions=new HashSet<string>(); public List<string> LoadErrors=new List<string>();
  public static string NewId(){return Guid.NewGuid().ToString("N");}
  // A GUID gives uniqueness, not ordering. Windows UTC clock readings can repeat or go backwards.
  // Keep the existing sortable filename format, but advance its logical timestamp on every allocation.
  // The application already holds its repository mutex; this lock also serializes in-process writers.
  static readonly object stampGate=new object();
  static DateTime lastStamp=DateTime.MinValue;
  const string StampFormat="yyyyMMdd_HHmmss_fffffff";
  internal static DateTime NextStampTime(DateTime now,DateTime previous){return now>previous?now:previous.AddTicks(1);}
  internal static void ObserveStamp(string path){
   string name=Path.GetFileNameWithoutExtension(path);DateTime saved;
   if(name.Length<24||name[23]!='_'||!DateTime.TryParseExact(name.Substring(0,23),StampFormat,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out saved))return;
   lock(stampGate){if(saved>lastStamp)lastStamp=saved;}
  }
  public static string Stamp(){lock(stampGate){lastStamp=NextStampTime(DateTime.UtcNow,lastStamp);return lastStamp.ToString(StampFormat,CultureInfo.InvariantCulture)+"_"+NewId();}}
  static class SerializerCache<T>{internal static readonly XmlSerializer Instance=new XmlSerializer(typeof(T));}
  public static byte[] Serialize<T>(T v){ using(MemoryStream m=new MemoryStream()){SerializerCache<T>.Instance.Serialize(m,v); return m.ToArray();}}
  public static T Deserialize<T>(byte[] b){using(MemoryStream m=new MemoryStream(b)) using(XmlReader r=XmlReader.Create(m,new XmlReaderSettings{ProhibitDtd=true, XmlResolver=null})){return (T)SerializerCache<T>.Instance.Deserialize(r);}}
  // Keep staging filenames independent of the destination basename to avoid unnecessary MAX_PATH expansion.
  // Files stay in the same directory for no-clobber publication and failed stages remain recoverable.
  public static string PartialPath(string destination){return Path.Combine(Path.GetDirectoryName(Path.GetFullPath(destination)),".rr_"+NewId()+".partial");}
  public static void WriteNew(string path,byte[] data){Directory.CreateDirectory(Path.GetDirectoryName(path)); string part=PartialPath(path); using(FileStream f=new FileStream(part,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(data,0,data.Length); f.Flush();} File.Move(part,path);}
  public static void CopyNew(string src,string dst){Directory.CreateDirectory(Path.GetDirectoryName(dst)); string part=PartialPath(dst); File.Copy(src,part,false); if(!EqualFiles(src,part))throw new IOException("Copy verification failed: "+src); File.Move(part,dst);}
  public static bool EqualFiles(string a,string b){if(new FileInfo(a).Length!=new FileInfo(b).Length)return false; byte[] x=new byte[65536],y=new byte[65536]; using(FileStream f=File.OpenRead(a))using(FileStream g=File.OpenRead(b)){int n;while((n=f.Read(x,0,x.Length))>0){int off=0;while(off<n){int k=g.Read(y,off,n-off);if(k==0)return false;off+=k;}for(int i=0;i<n;i++)if(x[i]!=y[i])return false;}return g.ReadByte()==-1;}}
  public string PathOf(string relative){if(String.IsNullOrEmpty(relative)||Path.IsPathRooted(relative))throw new IOException("Invalid repository path"); string p=Path.GetFullPath(Path.Combine(Root,relative.Replace('/',Path.DirectorySeparatorChar))); if(!p.StartsWith(Root.TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new IOException("Path outside repository");return p;}
  public Store(string root){Root=Path.GetFullPath(root);Directory.CreateDirectory(PathOf("data/revisions"));Directory.CreateDirectory(PathOf("data/settings"));Directory.CreateDirectory(PathOf("data/files"));Directory.CreateDirectory(PathOf("logs")); string[] c=Directory.GetFiles(PathOf("data/settings"),"*.xml");Array.Sort(c,StringComparer.Ordinal); if(c.Length>0){ObserveStamp(c[c.Length-1]);Config=Deserialize<Settings>(File.ReadAllBytes(c[c.Length-1]));}else{Config=new Settings();Config.Terminal=NewId();SaveSettings();} if(Config.Acquisition==null)Config.Acquisition=new ScannerProfile(); if(Config.Printing==null)Config.Printing=new PrintPreferences(); if(Config.Radiologists==null)Config.Radiologists=new List<string>(); Load();}
  public void SaveSettings(){WriteNew(PathOf("data/settings/"+Stamp()+".xml"),Serialize(Config));}
  public void Load(){Generation++;Current.Clear();FirstRecorded.Clear();prescriptionDates.Clear();Revisions.Clear();historyPaths.Clear();LoadErrors.Clear();string[] f=Directory.GetFiles(PathOf("data/revisions"),"*.xml");Array.Sort(f,StringComparer.Ordinal);if(f.Length>0)ObserveStamp(f[f.Length-1]);foreach(string p in f){try{Record r=Deserialize<Record>(File.ReadAllBytes(p)); if(r.Id==null||r.Revision==null)throw new IOException("Missing identity");Revisions.Add(r.Revision);RememberFirst(r);RememberPrescriptions(r);RememberPath(r.Id,p);Current[r.Id]=r;}catch(Exception e){LoadErrors.Add(p+": "+e.Message);}}}
  public static DateTime Utc(string value){DateTime d;return DateTime.TryParse(value,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out d)?d:DateTime.MinValue;}
  void RememberFirst(Record r){DateTime d=Utc(r.ModifiedUtc);DateTime old;if(d!=DateTime.MinValue&&(!FirstRecorded.TryGetValue(r.Id,out old)||d<old))FirstRecorded[r.Id]=d;}
  void RememberPrescriptions(Record r){DateTime d=Utc(r.ModifiedUtc);if(d==DateTime.MinValue)return;foreach(Attachment a in r.Attachments){if(a.Category!="Prescription"||String.IsNullOrEmpty(a.RelativePath))continue;DateTime prior;if(!prescriptionDates.TryGetValue(a.RelativePath,out prior)||d<prior)prescriptionDates[a.RelativePath]=d;}}
  public DateTime PrescriptionAccepted(Attachment a){DateTime d;return a!=null&&a.RelativePath!=null&&prescriptionDates.TryGetValue(a.RelativePath,out d)?d:DateTime.MinValue;}
  public DateTime Created(Record r){DateTime d;return FirstRecorded.TryGetValue(r.Id,out d)?d:DateTime.MinValue;}
  public void Save(Record r){Save(r,null);}
  public void Save(Record r,string action){r.AuditAction=action;r.PreviousRevision=r.Revision;r.Revision=NewId();r.Origin=Config.Terminal;r.ModifiedUtc=DateTime.UtcNow.ToString("o");string p=PathOf("data/revisions/"+Stamp()+".xml");WriteNew(p,Serialize(r));Current[r.Id]=r.Clone();RememberFirst(r);RememberPrescriptions(r);RememberPath(r.Id,p);Revisions.Add(r.Revision);Generation++;}
  public void PreserveIncoming(Record r){if(String.IsNullOrEmpty(r.Revision)||Revisions.Contains(r.Revision))return;WriteNew(PathOf("data/incoming-history/"+Stamp()+".xml"),Serialize(r));}
  public Attachment Attach(string file,string category){string id=NewId();string rel="data/files/"+id+"/"+Path.GetFileName(file);CopyNew(file,PathOf(rel));return new Attachment{Id=id,Category=category,OriginalName=Path.GetFileName(file),RelativePath=rel};}
  void RememberPath(string id,string path){List<string> paths;if(!historyPaths.TryGetValue(id,out paths)){paths=new List<string>();historyPaths.Add(id,paths);}paths.Add(path);}
  public string[] HistoryFiles(string id){List<string> paths;if(id!=null&&historyPaths.TryGetValue(id,out paths))return paths.OrderBy(x=>x,StringComparer.Ordinal).ToArray();return new string[0];}
  public List<Record> History(string id){List<Record> a=new List<Record>();foreach(string p in HistoryFiles(id)){Record r=Deserialize<Record>(File.ReadAllBytes(p));if(r.Id!=id)throw new IOException("History index mismatch: "+p);a.Add(r);}return a;}
  public void Log(Exception e){try{WriteNew(PathOf("logs/"+Stamp()+".txt"),System.Text.Encoding.UTF8.GetBytes(e.ToString()));}catch{}}
  public static string PasswordHash(string salt,string password){using(SHA256 h=SHA256.Create())return Convert.ToBase64String(h.ComputeHash(System.Text.Encoding.UTF8.GetBytes(salt+password)));}
 }
}
