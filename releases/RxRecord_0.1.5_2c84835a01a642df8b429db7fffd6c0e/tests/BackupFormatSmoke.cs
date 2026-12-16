using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Collections.Generic;
using Axisore.RadRecord;
class BackupFormatSmoke {
 static void Need(bool b,string why){if(!b)throw new Exception(why);}
 static string W="http://schemas.openxmlformats.org/wordprocessingml/2006/main";
 static XmlDocument Parse(byte[] bytes){XmlDocument d=new XmlDocument();d.XmlResolver=null;using(MemoryStream m=new MemoryStream(bytes))d.Load(m);return d;}
 static bool Rejected(Action a){try{a();return false;}catch(IOException){return true;}}
 static int Main(string[] args){try{
 string parent=Path.Combine(Path.GetFullPath(args[0]),"backup_format_"+Store.NewId());Directory.CreateDirectory(parent);
 string root=Path.Combine(parent,"master"),dest=Path.Combine(parent,"backups");Directory.CreateDirectory(root);Directory.CreateDirectory(dest);Store s=new Store(root);
 string exe=s.PathOf("RadRecord.exe");Store.WriteNew(exe,new byte[]{10,20,30});s.Config.Centre="Test centre";s.SaveSettings();
 Record r=new Record{Id=Store.NewId(),PatientId=Store.NewId(),Name="John & Jane",Registration="R-34",Age="31",Gender="Female",ExamDate="2026-12-10",ExamType="Whole abdomen",Comments="Test <notes>",Lmp="2026-11-01"};s.Save(r);
 string original="<w:document xmlns:w=\""+W+"\"><w:body><w:p><w:r><w:t>Original centre letterhead</w:t></w:r></w:p><w:tbl><w:tr><w:tc><w:p><w:r><w:t>Original table</w:t></w:r></w:p></w:tc></w:tr></w:tbl><w:sectPr/></w:body></w:document>";
 byte[] orig=Encoding.UTF8.GetBytes(original);XmlDocument before=Parse(orig),after=Parse(DocxFormats.InsertHeader(orig,r,s.Config.Centre));XmlNamespaceManager ns=new XmlNamespaceManager(after.NameTable);ns.AddNamespace("w",W);XmlNode body=after.SelectSingleNode("/w:document/w:body",ns);Need(body.ChildNodes.Count==6,"Header not inserted as three paragraphs");Need(body.ChildNodes[0].InnerText.Contains(r.Name)&&body.ChildNodes[1].InnerText.Contains(r.Lmp)&&body.ChildNodes[2].InnerText.Contains(r.Comments),"Patient fields");Need(body.ChildNodes[3].OuterXml==before.DocumentElement.FirstChild.ChildNodes[0].OuterXml&&body.ChildNodes[4].OuterXml==before.DocumentElement.FirstChild.ChildNodes[1].OuterXml,"Original body altered");Need(body.LastChild.LocalName=="sectPr","Section properties displaced");
 string template=s.PathOf("data/template/fixture.docx");string xml=s.PathOf("data/template/fixture.xml");Store.WriteNew(xml,orig);Zip.Create(template,new List<ZipEntry>{new ZipEntry{Name="word/document.xml",File=xml}});string templateHash=BackupService.Hash(template);s.Config.Templates.Add(new Template{Name=r.ExamType,Path="data/template/fixture.docx"});s.SaveSettings();string generated=DocxFormats.Generate(s,r);Zip.Verify(generated);Need(BackupService.Hash(template)==templateHash,"Original template changed");
 string sample=s.PathOf("data/fixtures/first.txt");Store.WriteNew(sample,new byte[]{1,2,3});r.Attachments.Add(s.Attach(sample,"Extra"));s.Save(r);
 string app=BackupService.Create(s,dest,"Application",exe),db=BackupService.Create(s,dest,"Database",exe);Need(File.Exists(Path.Combine(app,"RadRecord.exe"))&&!File.Exists(Path.Combine(db,"RadRecord.exe")),"App/database distinction");
 string oldManifest=BackupService.Snapshots(db)[0];int objects=Directory.GetFiles(Path.Combine(db,".radrecord-backup","objects"),"*",SearchOption.AllDirectories).Length;
 BackupService.Append(s,db,"Database",exe);Need(Directory.GetFiles(Path.Combine(db,".radrecord-backup","objects"),"*",SearchOption.AllDirectories).Length==objects,"Repeated backup duplicated objects");
 r.Age="32";s.Save(r);string extra=s.PathOf("data/fixtures/second.txt");Store.WriteNew(extra,new byte[]{5,6,7});BackupService.Append(s,app,"Application",exe);BackupService.Append(s,db,"Database",exe);Need(File.Exists(Path.Combine(app,"data","fixtures","second.txt")),"App copy not synced");Need(new Store(app).Current[r.Id].Age=="32","App copy latest record");
 string restored=BackupService.Restore(s,db,BackupService.Snapshots(db)[0],dest,exe);Store rs=new Store(restored);Need(rs.Current[r.Id].Age=="32"&&rs.History(r.Id).Count==s.History(r.Id).Count,"Restore lost revisions");Need(Store.EqualFiles(rs.PathOf(r.Attachments[0].RelativePath),s.PathOf(r.Attachments[0].RelativePath)),"Restore lost attachment");
 string prior=BackupService.Restore(s,db,oldManifest,dest,exe);Need(new Store(prior).Current[r.Id].Age=="31","Historical restore failed");
 Store.WriteNew(Path.Combine(app,"independent.txt"),new byte[]{9});int beforeCount=BackupService.Snapshots(app).Length;Need(Rejected(delegate{BackupService.Append(s,app,"Application",exe);}),"Divergent copy accepted");Need(BackupService.Snapshots(app).Length==beforeCount,"Failed copy published a snapshot");
 string corrupt=Path.Combine(db,".radrecord-backup","objects",BackupService.Hash(sample).Substring(0,2),BackupService.Hash(sample));File.SetAttributes(corrupt,FileAttributes.Normal);using(FileStream f=new FileStream(corrupt,FileMode.Open,FileAccess.Write)){f.WriteByte(99);} // deliberately corrupt isolated synthetic test fixture, never clinical data
 Need(Rejected(delegate{BackupService.Append(s,db,"Database",exe);}),"Corruption undetected");
 Console.WriteLine("PASS: DOCX header insertion and original preservation; app copy and sync; data snapshots, deduplication, restore, historical restore, divergence and corruption checks. No Word rendering or real printer test.");return 0;
 }catch(Exception e){Console.Error.WriteLine(e);return 1;}}
}
