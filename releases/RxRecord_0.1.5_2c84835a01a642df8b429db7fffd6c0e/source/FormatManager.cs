using System;
using System.IO;
using System.Linq;
using System.Xml;
using System.Drawing;
using System.Collections.Generic;
using System.Collections;
using System.Windows.Forms;
namespace Axisore.RadRecord {
 // Active catalogue is Settings.Templates. Older settings snapshots and template files
 // are never changed. Removing a mapping does not change any clinical record.
 public sealed class FormatVersion {public Template Template;public bool Active;public string Snapshot;}
 public static class FormatCatalogue {
  public static bool SameName(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
  static string Name(string name){name=(name??"").Trim();if(name.Length==0)throw new ArgumentException("Enter an examination type.");return name;}
  public static bool Same(Template a,Template b){return SameName(a.Name,b.Name)&&String.Equals(a.Path,b.Path,StringComparison.OrdinalIgnoreCase);}
  public static bool HasName(Store s,string name){return s.Config.Templates.Any(t=>SameName(t.Name,name));}
  static void Save(Store s,List<Template> templates){Settings original=s.Config;Settings next=Store.Deserialize<Settings>(Store.Serialize(original));next.Templates=templates.Select(t=>new Template{Name=t.Name,Path=t.Path}).ToList();s.Config=next;try{s.SaveSettings();}catch{s.Config=original;throw;}}
  public static void ValidateDocx(string path){
   Zip.Verify(path);using(FileStream f=File.OpenRead(path)){
    List<ZipEntry> entries=Zip.ReadIndex(f);ZipEntry main=entries.FirstOrDefault(x=>x.Name=="word/document.xml");
    if(main==null||!entries.Any(x=>x.Name=="[Content_Types].xml"))throw new IOException("Not a supported DOCX document.");
    using(MemoryStream m=new MemoryStream()){Zip.ExtractEntry(f,main,m);m.Position=0;XmlDocument doc=new XmlDocument();doc.XmlResolver=null;using(XmlReader reader=XmlReader.Create(m,new XmlReaderSettings{ProhibitDtd=true,XmlResolver=null}))doc.Load(reader);XmlNamespaceManager ns=new XmlNamespaceManager(doc.NameTable);ns.AddNamespace("w","http://schemas.openxmlformats.org/wordprocessingml/2006/main");if(doc.SelectSingleNode("/w:document/w:body",ns)==null)throw new IOException("No supported Word document body.");}
   }
  }
  public static void Import(Store s,string name,string path){name=Name(name);ValidateDocx(path);Attachment a=s.Attach(path,"Template");List<Template> next=s.Config.Templates.Where(t=>!SameName(t.Name,name)).ToList();next.Add(new Template{Name=name,Path=a.RelativePath});Save(s,next);}
  public static void Remove(Store s,IEnumerable<Template> templates){List<Template> targets=templates.ToList();Save(s,s.Config.Templates.Where(t=>!targets.Any(x=>Same(t,x))).ToList());}
  public static void Reassign(Store s,Template t,string name){name=Name(name);if(!s.Config.Templates.Any(x=>Same(x,t)))throw new IOException("Select an active format.");List<Template> next=s.Config.Templates.Where(x=>!Same(x,t)&&!SameName(x.Name,name)).ToList();next.Add(new Template{Name=name,Path=t.Path});Save(s,next);}
  public static void Restore(Store s,IEnumerable<Template> templates){List<Template> list=templates.ToList();if(list.GroupBy(t=>t.Name,StringComparer.OrdinalIgnoreCase).Any(g=>g.Count()>1))throw new IOException("Select only one version for each examination type.");foreach(Template t in list)ValidateDocx(s.PathOf(t.Path));List<Template> next=s.Config.Templates.Where(t=>!list.Any(x=>SameName(x.Name,t.Name))).ToList();next.AddRange(list);Save(s,next);}
  public static List<FormatVersion> Versions(Store s,out int unreadable){
   unreadable=0;List<FormatVersion> versions=new List<FormatVersion>();
   foreach(Template t in s.Config.Templates)versions.Add(new FormatVersion{Template=t,Active=true,Snapshot="Current"});
   foreach(string file in Directory.GetFiles(s.PathOf("data/settings"),"*.xml").OrderByDescending(p=>p,StringComparer.Ordinal)){
    try{Settings old=Store.Deserialize<Settings>(File.ReadAllBytes(file));foreach(Template t in old.Templates)if(!versions.Any(x=>Same(x.Template,t)))versions.Add(new FormatVersion{Template=t,Active=false,Snapshot=Path.GetFileNameWithoutExtension(file)});}
    catch(Exception e){unreadable++;s.Log(e);}
   }return versions;
  }
 }
 public sealed class FormatManagerDialog:Form {
  readonly Store store;readonly ListView list=new ListView();readonly TextBox search=new TextBox();readonly CheckBox retired=new CheckBox();readonly Label summary=new Label();readonly ToolStrip bar=new ToolStrip();
  ToolStripButton open,preview,save,replace,rename,remove,restore;List<FormatVersion> versions;int unreadable;int sortColumn=0;bool reverse=false;
  public FormatManagerDialog(Store s){store=s;Text="Manage examination formats";Font=new Font("Segoe UI",9);Size=new Size(880,520);MinimumSize=new Size(660,370);StartPosition=FormStartPosition.CenterParent;
   bar.GripStyle=ToolStripGripStyle.Hidden;bar.CanOverflow=true;Button("Import DOCX…",Import);open=Button("Open externally",Open);preview=Button("Print preview",Preview);save=Button("Save copy…",SaveCopy);bar.Items.Add(new ToolStripSeparator());replace=Button("Replace…",Replace);rename=Button("Change USG type…",Rename);remove=Button("Remove",Remove);restore=Button("Restore",Restore);
   FlowLayoutPanel filter=new FlowLayoutPanel{AutoSize=true,WrapContents=true,Padding=new Padding(6)};filter.Controls.Add(new Label{Text="Search:",AutoSize=true,Margin=new Padding(0,7,5,0)});search.Name="FormatSearch";search.Width=230;filter.Controls.Add(search);retired.Text="Show previous / removed formats";retired.AutoSize=true;retired.Margin=new Padding(12,6,0,0);filter.Controls.Add(retired);
   list.Name="FormatList";list.View=View.Details;list.FullRowSelect=true;list.MultiSelect=true;list.HideSelection=false;list.Columns.Add("USG type",220);list.Columns.Add("Original filename",270);list.Columns.Add("Status",110);list.Columns.Add("Last saved version (UTC)",230);
   list.SelectedIndexChanged+=delegate{Buttons();};list.DoubleClick+=delegate{Run(Open);};list.ColumnClick+=delegate(object sender,ColumnClickEventArgs e){reverse=sortColumn==e.Column?!reverse:false;sortColumn=e.Column;Draw();};search.TextChanged+=delegate{Draw();};retired.CheckedChanged+=delegate{Draw();};
   ContextMenuStrip menu=new ContextMenuStrip();foreach(ToolStripButton b in new[]{open,preview,save,replace,rename,remove,restore}){ToolStripButton command=b;ToolStripMenuItem item=new ToolStripMenuItem(b.Text);item.Click+=delegate{command.PerformClick();};menu.Items.Add(item);}menu.Opening+=delegate{Buttons();int i=0;foreach(ToolStripItem item in menu.Items)item.Enabled=new[]{open,preview,save,replace,rename,remove,restore}[i++].Enabled;};list.ContextMenuStrip=menu;ListShortcuts.Install(list);
   list.AllowDrop=true;list.DragEnter+=delegate(object sender,DragEventArgs e){e.Effect=e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;};list.DragDrop+=delegate(object sender,DragEventArgs e){Run(delegate{ImportFiles(this,store,((string[])e.Data.GetData(DataFormats.FileDrop)).SelectMany(p=>Ops.Files(p)).Where(p=>String.Equals(Path.GetExtension(p),".docx",StringComparison.OrdinalIgnoreCase)).ToArray());});};
   FlowLayoutPanel bottom=new FlowLayoutPanel{AutoSize=true,FlowDirection=FlowDirection.RightToLeft,Padding=new Padding(5)};bottom.Controls.Add(Ui.Button("Close",delegate{Close();}));summary.AutoSize=true;summary.Padding=new Padding(8,5,8,5);Controls.Add(Ui.Stack(2,bar,filter,list,summary,bottom));RefreshVersions();
  }
  ToolStripButton Button(string caption,Action a){ToolStripButton b=new ToolStripButton(caption);b.DisplayStyle=ToolStripItemDisplayStyle.Text;b.Click+=delegate{Run(a);};bar.Items.Add(b);return b;}
  void Run(Action a){Settings before=store.Config;try{a();}catch(Exception e){store.Log(e);MessageBox.Show(this,e.Message,"Manage formats",MessageBoxButtons.OK,MessageBoxIcon.Warning);}finally{if(!Object.ReferenceEquals(before,store.Config))RefreshVersions();}}
  List<FormatVersion> Selected(){return list.SelectedItems.Cast<ListViewItem>().Select(x=>(FormatVersion)x.Tag).ToList();}
  void RefreshVersions(){versions=FormatCatalogue.Versions(store,out unreadable);Draw();}
  void Draw(){if(versions==null)return;List<FormatVersion> keep=Selected();int top=list.Items.Count==0||!list.IsHandleCreated||list.TopItem==null?0:list.TopItem.Index;string q=search.Text.Trim();IEnumerable<FormatVersion> rows=versions.Where(v=>(retired.Checked||v.Active)&&((v.Template.Name??"")+" "+Path.GetFileName(v.Template.Path)).IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0);Func<FormatVersion,string> key=delegate(FormatVersion v){switch(sortColumn){case 1:return Path.GetFileName(v.Template.Path);case 2:return v.Active?"Active":"Previous";case 3:return v.Snapshot;default:return v.Template.Name;}};rows=reverse?rows.OrderByDescending(key,StringComparer.CurrentCultureIgnoreCase):rows.OrderBy(key,StringComparer.CurrentCultureIgnoreCase);list.BeginUpdate();try{list.Items.Clear();foreach(FormatVersion v in rows){ListViewItem item=new ListViewItem(v.Template.Name);item.SubItems.Add(Path.GetFileName(v.Template.Path));item.SubItems.Add(v.Active?"Active":"Previous / removed");item.SubItems.Add(v.Snapshot=="Current"?"Current":v.Snapshot.Substring(0,Math.Min(25,v.Snapshot.Length)));item.Tag=v;list.Items.Add(item);item.Selected=keep.Any(x=>FormatCatalogue.Same(x.Template,v.Template));}if(list.Items.Count>0&&list.IsHandleCreated)list.TopItem=list.Items[Math.Min(top,list.Items.Count-1)];}finally{list.EndUpdate();}summary.Text=versions.Count(x=>x.Active)+" active format(s)  |  "+list.Items.Count+" shown"+(unreadable>0?"  |  "+unreadable+" unreadable settings snapshots (see logs)":"");Buttons();}
  void Buttons(){List<FormatVersion> a=Selected();bool one=a.Count==1;open.Enabled=preview.Enabled=save.Enabled=one;replace.Enabled=rename.Enabled=one&&a[0].Active;remove.Enabled=a.Count>0&&a.All(x=>x.Active);restore.Enabled=a.Count>0&&a.All(x=>!x.Active);}
  public static void ImportFiles(IWin32Window owner,Store s,string[] files){foreach(string path in files){try{string name=Ui.Ask("Examination type","Enter existing or new USG type",Path.GetFileNameWithoutExtension(path),false);if(String.IsNullOrEmpty(name)||name.Trim().Length==0)continue;name=name.Trim();if(FormatCatalogue.HasName(s,name)&&MessageBox.Show(owner,"Replace the active format for "+name+"? The previous version is retained.","Import format",MessageBoxButtons.YesNo)!=DialogResult.Yes)continue;FormatCatalogue.Import(s,name,path);}catch(Exception e){s.Log(e);MessageBox.Show(owner,Path.GetFileName(path)+": "+e.Message,"Import format",MessageBoxButtons.OK,MessageBoxIcon.Warning);}}}
  void Import(){using(OpenFileDialog d=new OpenFileDialog{Title="Import DOCX formats",Filter="Word documents|*.docx",Multiselect=true})if(d.ShowDialog(this)==DialogResult.OK)ImportFiles(this,store,d.FileNames);}
  string WorkingCopy(Template t){string path=store.PathOf("data/opened/"+Store.NewId()+"/"+Path.GetFileName(t.Path));Store.CopyNew(store.PathOf(t.Path),path);return path;}
  void Open(){List<FormatVersion> a=Selected();if(a.Count==1)System.Diagnostics.Process.Start(WorkingCopy(a[0].Template));}
  void Preview(){List<FormatVersion> a=Selected();if(a.Count==1)Ops.PrintPreview(WorkingCopy(a[0].Template));}
  void SaveCopy(){List<FormatVersion> a=Selected();if(a.Count!=1)return;using(FolderBrowserDialog d=new FolderBrowserDialog{Description="Save a copy of the selected format"})if(d.ShowDialog(this)==DialogResult.OK)Store.CopyNew(store.PathOf(a[0].Template.Path),Path.Combine(d.SelectedPath,Store.NewId().Substring(0,8)+"_"+Path.GetFileName(a[0].Template.Path)));}
  void Replace(){List<FormatVersion> a=Selected();if(a.Count!=1||!a[0].Active)return;using(OpenFileDialog d=new OpenFileDialog{Title="Replace format for "+a[0].Template.Name,Filter="Word documents|*.docx"})if(d.ShowDialog(this)==DialogResult.OK)FormatCatalogue.Import(store,a[0].Template.Name,d.FileName);}
  void Rename(){List<FormatVersion> a=Selected();if(a.Count!=1||!a[0].Active)return;Template t=a[0].Template;string name=Ui.Ask("Change USG type","New examination type (existing records retain their recorded type)",t.Name,false);if(name==null||name.Trim().Length==0)return;name=name.Trim();if(!FormatCatalogue.SameName(t.Name,name)&&FormatCatalogue.HasName(store,name)&&MessageBox.Show(this,"Replace the existing assignment for "+name+"?","Change USG type",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;FormatCatalogue.Reassign(store,t,name);}
  void Remove(){List<FormatVersion> a=Selected();if(a.Count==0||!a.All(x=>x.Active))return;if(MessageBox.Show(this,"Remove "+a.Count+" format(s) from active use? Existing patient worksheets and all previous formats are retained.","Remove formats",MessageBoxButtons.YesNo)==DialogResult.Yes)FormatCatalogue.Remove(store,a.Select(x=>x.Template));}
  void Restore(){List<FormatVersion> a=Selected();if(a.Count==0||a.Any(x=>x.Active))return;if(a.Any(x=>FormatCatalogue.HasName(store,x.Template.Name))&&MessageBox.Show(this,"Restore selected versions as the active formats, replacing current assignments where necessary?","Restore formats",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;FormatCatalogue.Restore(store,a.Select(x=>x.Template));}
 }
 public partial class MainForm {
  void ManageFormats(){if(!Master)return;WithScannerPaused(delegate{using(FormatManagerDialog d=new FormatManagerDialog(s))d.ShowDialog(this);});}
 }
}
