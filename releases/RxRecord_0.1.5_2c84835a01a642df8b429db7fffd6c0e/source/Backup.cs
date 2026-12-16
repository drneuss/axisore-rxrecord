using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;
namespace Axisore.RadRecord {
 [Serializable] public class BackupFile {public string Path,Hash;public long Size;}
 [Serializable] public class BackupSnapshot {public string Id,CreatedUtc,Terminal,Kind,Executable;public List<BackupFile> Files=new List<BackupFile>();}
 // Snapshot manifests are published only after every listed file is verified.
 // Database backups use content-addressed objects. Runnable copies keep ordinary paths.
 public static class BackupService {
  const string Meta=".radrecord-backup";
  const string Marker="BACKUP_COPY.txt";
  static string Full(string p){return Path.GetFullPath(p).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);}
  static bool Inside(string child,string parent){return child.Equals(parent,StringComparison.OrdinalIgnoreCase)||child.StartsWith(parent+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);}
  static void Separate(string a,string b){a=Full(a);b=Full(b);if(Inside(a,b)||Inside(b,a))throw new IOException("Source and destination must be separate directories, not inside one another.");}
  static void NoLinks(string path){string p=Path.GetFullPath(path);while(!String.IsNullOrEmpty(p)){if((Directory.Exists(p)||File.Exists(p))&&(File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)throw new IOException("Linked or redirected path is not supported for backup: "+p);string parent=Path.GetDirectoryName(p);if(parent==p)break;p=parent;}}
  static string Safe(string root,string rel){if(String.IsNullOrEmpty(rel)||Path.IsPathRooted(rel)||rel.Contains(":"))throw new IOException("Invalid backup path.");string[] components=rel.Replace('\\','/').Split('/');if(components.Any(x=>x.Length==0||x=="."||x==".."||x.EndsWith(".")||x.EndsWith(" ")))throw new IOException("Invalid backup path: "+rel);string p=Path.GetFullPath(Path.Combine(root,rel.Replace('/',Path.DirectorySeparatorChar)));if(!Inside(p,Full(root))||p==Full(root))throw new IOException("Invalid backup path.");NoLinks(p);return p;}
  static bool IsMetadata(string rel){return rel.Equals(Marker,StringComparison.OrdinalIgnoreCase)||rel.Equals(Meta,StringComparison.OrdinalIgnoreCase)||rel.StartsWith(Meta+"/",StringComparison.OrdinalIgnoreCase);}
  static bool IsData(string rel){return rel.StartsWith("data/",StringComparison.OrdinalIgnoreCase)||rel.StartsWith("logs/",StringComparison.OrdinalIgnoreCase);}
  static IEnumerable<string> Tree(string root){return Walk(root,true);}
  static IEnumerable<string> Walk(string root,bool top){NoLinks(root);foreach(string f in Directory.GetFiles(root)){if(top&&String.Equals(Path.GetFileName(f),Marker,StringComparison.OrdinalIgnoreCase))continue;NoLinks(f);yield return f;}foreach(string d in Directory.GetDirectories(root)){if(top&&String.Equals(Path.GetFileName(d),Meta,StringComparison.OrdinalIgnoreCase))continue;NoLinks(d);foreach(string f in Walk(d,false))yield return f;}}
  static string Relative(string root,string file){return file.Substring(Full(root).Length+1).Replace('\\','/');}
  public static string Hash(string path){using(FileStream f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))using(SHA256 sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","").ToLowerInvariant();}
  static bool Matches(string file,BackupFile entry){return File.Exists(file)&&new FileInfo(file).Length==entry.Size&&Hash(file)==entry.Hash;}
  static void Check(string file,BackupFile e){if(!Matches(file,e))throw new IOException("Backup verification failed: "+e.Path);}
  static BackupSnapshot Collect(Store s,string kind,string exe){
   BackupSnapshot snap=new BackupSnapshot{Id=Store.Stamp(),CreatedUtc=DateTime.UtcNow.ToString("o"),Terminal=s.Config.Terminal,Kind=kind,Executable=Path.GetFileName(exe)};
   IEnumerable<string> files=kind=="Database"?Walk(s.PathOf("data"),false).Concat(Walk(s.PathOf("logs"),false)):Tree(s.Root);
   foreach(string f in files){string rel=Relative(s.Root,f);if(IsMetadata(rel)||(kind=="Database"&&!IsData(rel)))continue;BackupFile e=new BackupFile{Path=rel,Size=new FileInfo(f).Length,Hash=Hash(f)};snap.Files.Add(e);}
   snap.Files=snap.Files.OrderBy(e=>e.Path,StringComparer.OrdinalIgnoreCase).ToList();return snap;
  }
  static string ManifestDir(string root){return Safe(root,Meta+"/snapshots");}
  static string ObjectPath(string root,BackupFile e){return Safe(root,Meta+"/objects/"+e.Hash.Substring(0,2)+"/"+e.Hash);}
  static string Physical(string root,string kind,BackupFile e){return kind=="Database"?ObjectPath(root,e):Safe(root,e.Path);}
  static void Validate(BackupSnapshot snap){
   if(snap==null||String.IsNullOrEmpty(snap.Terminal)||String.IsNullOrEmpty(snap.Id)||(snap.Kind!="Database"&&snap.Kind!="Application"))throw new IOException("Invalid RadRecord backup manifest.");
   HashSet<string> paths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   foreach(BackupFile e in snap.Files){if(e.Path==null||e.Hash==null||!System.Text.RegularExpressions.Regex.IsMatch(e.Hash,"^[0-9a-f]{64}$")||e.Size<0||!paths.Add(e.Path)||IsMetadata(e.Path)||(snap.Kind=="Database"&&!IsData(e.Path)))throw new IOException("Invalid backup manifest entry.");}
  }
  public static BackupSnapshot ReadSnapshot(string file){BackupSnapshot snap=Store.Deserialize<BackupSnapshot>(File.ReadAllBytes(file));Validate(snap);return snap;}
  public static string[] Snapshots(string root){string d=ManifestDir(root);return Directory.Exists(d)?Directory.GetFiles(d,"*.xml").OrderByDescending(x=>x,StringComparer.Ordinal).ToArray():new string[0];}
  static string IdentityPath(string root){return Safe(root,Meta+"/identity.xml");}
  static void CheckIdentity(string root,Store s,string kind,bool create){
   string p=IdentityPath(root);if(!File.Exists(p)){if(!create)throw new IOException("Select a backup created by this version of RadRecord, or create a new backup first.");Store.WriteNew(p,Store.Serialize(new BackupSnapshot{Id=Store.NewId(),Terminal=s.Config.Terminal,Kind=kind,CreatedUtc=DateTime.UtcNow.ToString("o")}));}
   BackupSnapshot id=ReadSnapshot(p);if(id.Terminal!=s.Config.Terminal||id.Kind!=kind)throw new IOException("This backup belongs to a different master or backup type.");
  }
  static FileStream Lock(string root){string path=Safe(root,Meta+"/operation.lock");Directory.CreateDirectory(Path.GetDirectoryName(path));return new FileStream(path,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
  static Mutex AppMutex(string root){return new Mutex(false,"Local\\AxisoreRadRecord_"+Store.PasswordHash("root",(Full(root)+Path.DirectorySeparatorChar).ToUpperInvariant()).Replace('/','_').Replace('\\','_'));}
  static bool Own(Mutex m){try{return m.WaitOne(0,false);}catch(AbandonedMutexException){return true;}}
  static void CopyVerified(string source,string destination,BackupFile e,string stagingRoot){
   if(File.Exists(destination)){Check(destination,e);return;}
   Check(source,e);string part=Safe(stagingRoot,Meta+"/staging/"+Store.NewId()+".partial");Store.CopyNew(source,part);Check(part,e);Directory.CreateDirectory(Path.GetDirectoryName(destination));File.Move(part,destination);Check(destination,e);
  }
  public static string Create(Store s,string parent,string kind,string exe){
   string root=Path.Combine(parent,(kind=="Application"?"RadRecord_Copy_":"RadRecord_Database_")+Store.Stamp());Separate(s.Root,root);NoLinks(root);Directory.CreateDirectory(root);try{return Run(s,root,kind,exe,true);}catch(Exception e){throw new IOException("Backup incomplete at: "+root+"\r\n"+e.Message+"\r\nUse the corresponding append/sync operation to retry if the identity was saved.",e);}
  }
  public static string Append(Store s,string root,string kind,string exe){return Run(s,root,kind,exe,false);}
  static string Run(Store s,string root,string kind,string exe,bool create){
   if(kind!="Application"&&kind!="Database")throw new IOException("Unknown backup type.");if(s.Config.Role!="Master")throw new IOException("Backup is a master operation.");Separate(s.Root,root);NoLinks(root);if(!Directory.Exists(root))throw new IOException("Backup folder does not exist.");
   using(Mutex m=AppMutex(root)){if(!Own(m))throw new IOException("Close the destination RadRecord application before synchronising it.");try{using(FileStream gate=Lock(root)){
    CheckIdentity(root,s,kind,create);string[] earlier=Snapshots(root);if(earlier.Length>0)Store.ObserveStamp(earlier[0]);BackupSnapshot snap=Collect(s,kind,exe);Validate(snap);
    // Validate earlier complete snapshots, not only this day's new material.
    Dictionary<string,BackupFile> oldPaths=new Dictionary<string,BackupFile>(StringComparer.OrdinalIgnoreCase);
    foreach(string mf in Snapshots(root)){BackupSnapshot old=ReadSnapshot(mf);if(old.Terminal!=s.Config.Terminal||old.Kind!=kind)throw new IOException("Unexpected backup identity.");foreach(BackupFile e in old.Files){string physical=Physical(root,kind,e);BackupFile prior;if(oldPaths.TryGetValue(physical,out prior)){if(prior.Hash!=e.Hash||prior.Size!=e.Size)throw new IOException("Conflicting backup history: "+e.Path);}else oldPaths.Add(physical,e);}}
    foreach(KeyValuePair<string,BackupFile> p in oldPaths)Check(p.Key,p.Value);
    if(kind=="Application"){
     // A live runnable copy cannot expose two different versions under one name.
     // Refuse divergence, rather than overwrite either master or copy.
     Dictionary<string,BackupFile> intended=snap.Files.ToDictionary(e=>e.Path,StringComparer.OrdinalIgnoreCase);
     foreach(string f in Tree(root)){string rel=Relative(root,f);if(IsMetadata(rel))continue;BackupFile e;if(!intended.TryGetValue(rel,out e))throw new IOException("The backup copy has independent or incomplete files: "+rel+". Create a new whole-program copy; no existing file will be overwritten.");if(!Matches(f,e))throw new IOException("The same path contains different data: "+rel+". Create a new whole-program copy; both versions are retained.");}
    }
    foreach(BackupFile e in snap.Files){string dst=Physical(root,kind,e);CopyVerified(Safe(s.Root,e.Path),dst,e,root);}
    foreach(BackupFile e in snap.Files)Check(Physical(root,kind,e),e);
    if(kind=="Application"&&!File.Exists(Safe(root,Marker)))Store.WriteNew(Safe(root,Marker),Encoding.UTF8.GetBytes("Verified independent backup copy. Do not use it as a second active master."));
    Store.WriteNew(Safe(root,Meta+"/snapshots/"+snap.Id+".xml"),Store.Serialize(snap));return root;
   }}finally{m.ReleaseMutex();}}
  }
  public static string Restore(Store s,string backupRoot,string manifest,string parent,string executable){
   if(s.Config.Role!="Master")throw new IOException("Restore is a master operation.");Separate(s.Root,backupRoot);NoLinks(backupRoot);
   BackupSnapshot snap=ReadSnapshot(manifest);if(snap.Kind!="Database")throw new IOException("Select a database backup snapshot.");
   string root=Path.Combine(parent,"RadRecord_Restored_"+Store.Stamp());Separate(s.Root,root);Separate(backupRoot,root);NoLinks(root);
   using(FileStream gate=Lock(backupRoot)){
    if(!Snapshots(backupRoot).Contains(manifest,StringComparer.OrdinalIgnoreCase))throw new IOException("Snapshot is not part of this backup.");
    BackupSnapshot identity=ReadSnapshot(IdentityPath(backupRoot));if(identity.Kind!=snap.Kind||identity.Terminal!=snap.Terminal)throw new IOException("Backup identity mismatch.");
    foreach(BackupFile e in snap.Files)Check(ObjectPath(backupRoot,e),e);
    Directory.CreateDirectory(root);
    BackupSnapshot program=Collect(s,"Application",executable);foreach(BackupFile e in program.Files.Where(e=>!IsData(e.Path)))CopyVerified(Safe(s.Root,e.Path),Safe(root,e.Path),e,root);
    foreach(BackupFile e in snap.Files)CopyVerified(ObjectPath(backupRoot,e),Safe(root,e.Path),e,root);
    foreach(BackupFile e in snap.Files)Check(Safe(root,e.Path),e);
    string exe=Safe(root,Path.GetFileName(executable));if(!File.Exists(exe))throw new IOException("Restored application executable missing.");
    Store.WriteNew(Safe(root,"RadRecord_Launch_Restored_"+Store.NewId()+".bat"),Encoding.ASCII.GetBytes("@echo off\r\ncd /d \"%~dp0\"\r\nstart \"Axisore RadRecord\" \"%~dp0"+Path.GetFileName(exe)+"\"\r\n"));
    Store.WriteNew(Safe(root,Marker),Encoding.UTF8.GetBytes("Restored backup; verify before putting into service."));
    Store.WriteNew(Safe(root,Meta+"/restored-snapshot.xml"),Store.Serialize(snap));return root;
   }
  }
 }
 public partial class MainForm {
  ToolStripMenuItem BuildBackupMenu(){ToolStripMenuItem menu=new ToolStripMenuItem("Backup and restore");menu.DropDownItems.Add(Item("Copy whole RadRecord…",delegate{BackupJob("Application",true);}));menu.DropDownItems.Add(Item("Sync existing RadRecord copy…",delegate{BackupJob("Application",false);}));menu.DropDownItems.Add(new ToolStripSeparator());menu.DropDownItems.Add(Item("Create database backup…",delegate{BackupJob("Database",true);}));menu.DropDownItems.Add(Item("Append to database backup…",delegate{BackupJob("Database",false);}));menu.DropDownItems.Add(new ToolStripSeparator());menu.DropDownItems.Add(Item("Restore database backup…",RestoreBackup));return menu;}
  void BackupJob(string kind,bool create){if(!Master)return;string dir=Folder(create?"Select destination for a new backup":"Select the existing RadRecord backup folder");if(dir==null)return;string exe=Application.ExecutablePath;Work(create?"Creating backup":"Updating backup",delegate{return create?BackupService.Create(s,dir,kind,exe):BackupService.Append(s,dir,kind,exe);},delegate(string result){AuditHistory.Activity(s,create?"Create backup":"Append / sync backup",kind+" | "+result);MessageBox.Show("Backup verified and completed:\r\n"+result,"RadRecord backup");});}
  void RestoreBackup(){if(!Master)return;string source=Folder("Select the database backup folder");if(source==null)return;string[] snapshots=BackupService.Snapshots(source);if(snapshots.Length==0)throw new IOException("No completed backup snapshots found.");string manifest=null;
   using(Form dlg=new Form{Text="Restore database backup",Width=620,Height=390,StartPosition=FormStartPosition.CenterParent}){ListBox list=new ListBox{Dock=DockStyle.Fill};foreach(string x in snapshots){BackupSnapshot snap=BackupService.ReadSnapshot(x);list.Items.Add(snap.CreatedUtc+"  —  "+snap.Files.Count+" files");}list.SelectedIndex=0;Button b=Ui.Button("Restore selected backup",delegate{if(list.SelectedIndex>=0){manifest=snapshots[list.SelectedIndex];dlg.DialogResult=DialogResult.OK;}});dlg.Controls.Add(Ui.Stack(0,list,b));if(dlg.ShowDialog(this)!=DialogResult.OK)return;}
   string parent=Folder("Select destination for a NEW restored RadRecord folder");if(parent==null)return;string exe=Application.ExecutablePath;Work("Restoring backup",delegate{return BackupService.Restore(s,source,manifest,parent,exe);},delegate(string p){AuditHistory.Activity(s,"Restore backup",p);MessageBox.Show("Restored and verified in a new folder:\r\n"+p+"\r\nYour current installation is unchanged. Use the restored launcher after closing the current master.","RadRecord restore");});
  }
 }
}
