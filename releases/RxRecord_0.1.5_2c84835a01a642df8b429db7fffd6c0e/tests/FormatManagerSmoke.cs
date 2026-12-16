using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Windows.Forms;
using Axisore.RadRecord;
class FormatManagerSmoke {
 static void Need(bool b,string why){if(!b)throw new Exception(why);}
 static string Fixture(string root,string caption){string folder=Path.Combine(root,Store.NewId());Directory.CreateDirectory(folder);string body=Path.Combine(folder,"body.xml"),types=Path.Combine(folder,"types.xml"),doc=Path.Combine(folder,"Original.docx");Store.WriteNew(body,Encoding.UTF8.GetBytes("<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:body><w:p><w:r><w:t>"+caption+"</w:t></w:r></w:p></w:body></w:document>"));Store.WriteNew(types,Encoding.UTF8.GetBytes("<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"/>"));Zip.Create(doc,new List<ZipEntry>{new ZipEntry{Name="word/document.xml",File=body},new ZipEntry{Name="[Content_Types].xml",File=types}});return doc;}
 static bool Has(MainForm f,string label){DataGridView g=(DataGridView)f.Controls.Find("PatientGrid",true)[0];return g.ContextMenuStrip.Items.Cast<ToolStripItem>().Any(x=>x.Text.StartsWith(label,StringComparison.Ordinal));}
 [STAThread] static int Main(string[] args){try{
 Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
 string root=Path.Combine(Path.GetFullPath(args[0]),"formats_"+Store.NewId());Directory.CreateDirectory(root);Store s=new Store(root);
 string a=Fixture(root,"first"),b=Fixture(root,"second");FormatCatalogue.Import(s,"KUB",a);Template first=s.Config.Templates.Single();string firstPath=s.PathOf(first.Path);Record r=new Record{Id=Store.NewId(),PatientId=Store.NewId(),Name="Fictitious",ExamType="KUB",ExamDate="2026-12-10"};s.Save(r);string generated=FormatPrintService.Prepare(s,r);string revision=s.Current[r.Id].Revision;
 FormatCatalogue.Import(s,"kub",b);Need(s.Config.Templates.Count==1,"Case-insensitive replacement");Template second=s.Config.Templates.Single();Need(Store.EqualFiles(a,firstPath),"Old template altered");
 FormatCatalogue.Remove(s,new[]{second});Need(s.Config.Templates.Count==0,"Removal failed");Need(File.Exists(generated)&&s.Current[r.Id].Revision==revision,"Patient worksheet or record changed");int bad;Need(FormatCatalogue.Versions(s,out bad).Count==2&&bad==0,"Prior formats unavailable");
 FormatCatalogue.Restore(s,new[]{first});Need(s.Config.Templates.Count==1&&s.Config.Templates[0].Path==first.Path,"Restore failed");FormatCatalogue.Reassign(s,first,"Renal scan");Need(s.Config.Templates.Single().Name=="Renal scan"&&s.Current[r.Id].ExamType=="KUB","Reassign changed clinical history");
 Store loaded=new Store(root);Need(loaded.Config.Templates.Single().Name=="Renal scan","Settings not persisted");
 string invalid=Path.Combine(root,"invalid.docx");Store.WriteNew(invalid,new byte[]{1,2,3});bool rejected=false;try{FormatCatalogue.Import(s,"Bad",invalid);}catch(IOException){rejected=true;}Need(rejected&&!FormatCatalogue.HasName(s,"Bad"),"Bad format accepted");
 using(FormatManagerDialog d=new FormatManagerDialog(s)){d.Show();Application.DoEvents();ListView l=(ListView)d.Controls.Find("FormatList",true)[0];Need(l.Items.Count==1,"Active catalogue not displayed");d.Close();}
 using(MainForm f=new MainForm(s)){f.Show();Application.DoEvents();Need(Has(f,"Add report")&&Has(f,"Add prescription")&&Has(f,"Add DICOM")&&Has(f,"Add extra documents"),"Master direct commands absent");f.Close();}
 s.Config.Role="Satellite";s.SaveSettings();using(MainForm f=new MainForm(s)){f.Show();Application.DoEvents();Need(!Has(f,"Add report")&&!Has(f,"Add DICOM"),"Satellite exposes clinical attachments");f.Close();}
 Console.WriteLine("PASS: synthetic template catalogue, persistence, preservation, invalid input and menu tests. Does not exercise actual Word, print, or attachment file picker.");return 0;
 }catch(Exception e){Console.Error.WriteLine(e);return 1;}}
}
