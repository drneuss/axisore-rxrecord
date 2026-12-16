using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Diagnostics;
using System.Collections.Generic;
using Axisore.RadRecord;
class ConsolidatedSmoke {
 static void Need(bool ok,string why){if(!ok)throw new Exception(why);}
 static Record R(string name,string type,string date){return new Record{Id=Store.NewId(),PatientId=Store.NewId(),Name=name,Registration="T01",Age="31",Gender="Female",ExamType=type,ExamDate=date,Comments="Synthetic fixture"};}
 static void PrintFields(byte[] xml){XmlDocument d=new XmlDocument();d.XmlResolver=null;using(MemoryStream m=new MemoryStream(xml))d.Load(m);XmlNamespaceManager ns=new XmlNamespaceManager(d.NameTable);ns.AddNamespace("w","http://schemas.openxmlformats.org/wordprocessingml/2006/main");Need(d.SelectNodes("//w:sz[@w:val='24']",ns).Count>0,"Patient name is not 12 pt");Need(d.SelectNodes("//w:sz[@w:val='22']",ns).Count>0,"Patient fields are not 11 pt");Need(d.SelectNodes("//w:b[@w:val='1']",ns).Count>0,"Bold field labels missing");Need(d.InnerText.Contains("Original worksheet"),"Template text lost");}
 static int Main(string[] args){try{
  Need(args.Length>0,"Supply a fresh, dedicated preflight run directory.");
  string root=Path.Combine(Path.GetFullPath(args[0]),"s");Need(!Directory.Exists(root)&&!File.Exists(root),"Preflight fixture already exists. Use a fresh run directory; existing files have been retained.");
  Console.WriteLine("Synthetic repository: "+root);Store s=new Store(root);s.Config.Centre="Fictional centre";s.SaveSettings();
  Record old=R("Synthetic Patient","FPP","2026-12-10");string f=s.PathOf("data/fixture.txt");Store.WriteNew(f,new byte[]{1,2,3});old.Attachments.Add(s.Attach(f,"Prescription"));old.Attachments.Add(s.Attach(f,"Report"));old.Attachments.Add(s.Attach(f,"DICOM"));s.Save(old);string initial=old.Revision;
  List<Record> changed=ExamPlanning.Build(old,true,new[]{"FPP","KUB"},null,old.Name,old.Registration,"32",old.Gender,"",old.Comments,old.ExamDate);Need(changed.Count==2,"Multi-exam edit refused");Record existing=changed.Single(x=>x.Id==old.Id),additional=changed.Single(x=>x.Id!=old.Id);Need(existing.Attachments.Count==3,"Original clinical files lost");Need(additional.PatientId==old.PatientId&&additional.Attachments.Count==1&&additional.Attachments[0].Category=="Prescription","Wrong patient / unrelated report or DICOM copied");Need(additional.Attachments[0].Id!=old.Attachments[0].Id&&additional.Attachments[0].RelativePath==old.Attachments[0].RelativePath,"New prescription association not independent");Need(old.Age=="31"&&existing.Age=="32","Existing record mutated before commit");
  bool refused=false;try{ExamPlanning.Build(old,true,new[]{"KUB","Thyroid"},null,old.Name,old.Registration,old.Age,old.Gender,"","",old.ExamDate);}catch(ArgumentException){refused=true;}Need(refused,"Ambiguous replacement accepted");Need(ExamPlanning.Build(old,true,new[]{"KUB","Thyroid"},"KUB",old.Name,old.Registration,old.Age,old.Gender,"","",old.ExamDate).Single(x=>x.Id==old.Id).ExamType=="KUB","Explicit replacement ignored");
  s.Save(existing,"Edit examination");s.Save(additional,"Register examination");Need(s.HistoryFiles(old.Id).Length==2&&s.History(old.Id).Any(x=>x.Revision==initial&&x.Age=="31"),"Indexed history lost old revision");Need(s.HistoryFiles(additional.Id).Length==1,"Wrong exam history");
  byte[] xml=Encoding.UTF8.GetBytes("<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:body><w:p><w:r><w:t>Original worksheet</w:t></w:r></w:p><w:sectPr/></w:body></w:document>");PrintFields(DocxFormats.InsertHeader(xml,existing,s.Config.Centre));
  string template=s.PathOf("data/fixture.docx"),body=s.PathOf("data/document.xml");Store.WriteNew(body,xml);Zip.Create(template,new List<ZipEntry>{new ZipEntry{Name="word/document.xml",File=body}});s.Config.Templates.Add(new Template{Name="FPP",Path="data/fixture.docx"});s.SaveSettings();
  string first=FormatPrintService.Prepare(s,existing),second=FormatPrintService.Prepare(s,existing);Need(first!=second&&File.Exists(first)&&File.Exists(second),"Generated versions overwritten");Need(s.Current[old.Id].Attachments.Count(x=>x.Category=="Format")==1,"Duplicate active worksheets");Need(s.History(old.Id).SelectMany(x=>x.Attachments).Where(x=>x.Category=="Format").Select(x=>x.RelativePath).Distinct().Count()==2,"Historical worksheets missing");Zip.Verify(first);Zip.Verify(second);Need(Store.EqualFiles(body,s.PathOf("data/document.xml")),"Fixture changed");
  // Verify order cache refresh after a committed change; not a persistent database benchmark.
  RecordOrderIndex index=new RecordOrderIndex();IList<Record> before=index.Sorted(s,"ExamDate",true,x=>x.ExamDate);Need(Object.ReferenceEquals(before,index.Sorted(s,"ExamDate",true,x=>x.ExamDate)),"Repeated filter rebuilt sort cache");Record newer=R("Newer","KUB","2026-12-11");s.Save(newer);Need(index.Sorted(s,"ExamDate",true,x=>x.ExamDate)[0].Id==newer.Id,"Sort index did not refresh");
  Store reopened=new Store(root);Need(reopened.Current.Count==3&&reopened.HistoryFiles(old.Id).Length==4,"Reopened repository lost records or revision index");Need(reopened.Current[old.Id].Attachments.Count(x=>x.Category=="Format")==1,"Active format not persistent");
  PathBudget(s);
  TransferRegression(root);
  IndependentRegistration(root);
  ClinicianRegression(root,xml);
  TooltipPreference(root);
  DicomFolderRegression(root);
  SnapshotOrderRegression(root);
  ScanIntakeRegression(root);
  ScannerProfileRegression(root);
  PrescriptionDayRegression(root);
  PrescriptionExportRegression(root);
  ImagePreviewRegression(root);
  RxBranchRegression(root);
  Console.WriteLine("PASS: multiple-examination edit/replacement, independent prescription association, retained revisions, readable header XML, repeated format generation and restart, sorted cache invalidation. No Word, GUI, clinical data or printer used.");
  if(args.Length>1&&args[1]=="--scale")Scale(root);
  return 0;
 }catch(Exception e){Console.Error.WriteLine(e);return 1;}}
 static void RxBranchRegression(string root){
  string branch=Path.Combine(root,"branch");Directory.CreateDirectory(branch);
  bool refused=false;try{BranchIdentity.Repository(branch);}catch(IOException){refused=true;}Need(refused,"Branch accepted missing marker");
  Store.WriteNew(Path.Combine(branch,"RXRECORD_BRANCH.txt"),Encoding.UTF8.GetBytes("Test branch"));
  string dataRoot=BranchIdentity.Repository(branch);Need(dataRoot==Path.Combine(branch,"rx_repository"),"Branch repository is not isolated");
  Store store=new Store(dataRoot);Need(BranchIdentity.PrescriptionOnly&&!store.Config.IncludeEarlierScans,"Standalone/live-only defaults missing");
  Need(!Directory.Exists(Path.Combine(branch,"data")),"Branch used full application repository");
  Need(BranchIdentity.Title(store).Contains("Experimental - Not for Clinical Use"),"Experimental warning missing");
  Console.WriteLine("PASS: independent branch identity, repository isolation, live-only default and experimental title.");
 }
 static void TransferRegression(string root){
  Store master=new Store(Path.Combine(root,"m"));Store satellite=new Store(Path.Combine(root,"t"));satellite.Config.Role="Satellite";satellite.SaveSettings();
  Record r=R("Transfer Test","KUB","2026-12-10");string report=master.PathOf("data/r.txt");Store.WriteNew(report,new byte[]{3,4});r.Attachments.Add(master.Attach(report,"Report"));master.Save(r,"Registration");
  Record initial=r.Clone();initial.Attachments.Clear();satellite.Save(initial,"Satellite initial record");Record edited=initial.Clone();edited.Age="32";satellite.Save(edited,"Edit examination");
  Record local=master.Current[r.Id].Clone();local.Comments="Master note";master.Save(local,"Edit examination");
  string outDir=satellite.PathOf("data/out");Directory.CreateDirectory(outDir);HashSet<string> categories=new HashSet<string>{"Format"};
  Func<Record,string> unexpectedMatch=x=>{throw new Exception("Existing satellite ID was not recognized");};
  Func<Record,string,string,string,string> unexpectedConflict=(x,f,a,b)=>{throw new Exception("Unexpected conflict: "+f);};
  string archive=Ops.Export(satellite,new List<Record>{edited},outDir,categories,true);TransferResult first=TransferImport.ImportPackage(master,archive,unexpectedMatch,unexpectedConflict);Need(first.Updated==1&&master.Current[r.Id].Age=="32"&&master.Current[r.Id].Comments=="Master note"&&master.Current[r.Id].Attachments.Count==1,"Satellite age edit did not reach master or local information lost");
  int historyCount=master.History(r.Id).Count;
  // A repeat must not ask about unrelated master fields or create a revision.
  TransferResult repeated=TransferImport.ImportPackage(master,archive,unexpectedMatch,unexpectedConflict);Need(repeated.AlreadyProcessed==1&&master.History(r.Id).Count==historyCount,"Repeat import created duplicate master revision");
  Record second=edited.Clone();second.Age="33";satellite.Save(second,"Edit examination");Record masterEdit=master.Current[r.Id].Clone();masterEdit.Age="34";master.Save(masterEdit,"Edit examination");string secondArchive=Ops.Export(satellite,new List<Record>{second},outDir,categories,true,"zip");
  int conflicts=0;TransferResult deferred=TransferImport.ImportPackage(master,secondArchive,unexpectedMatch,(x,f,a,b)=>{Need(f=="Age"&&a=="34"&&b=="33","Wrong conflict values");conflicts++;return "Skip";});Need(conflicts==1&&deferred.Deferred==1&&master.Current[r.Id].Age=="34","Conflict skip changed master");
  TransferResult accepted=TransferImport.ImportPackage(master,secondArchive,unexpectedMatch,(x,f,a,b)=>"Use incoming");Need(accepted.Updated==1&&master.Current[r.Id].Age=="33"&&master.Current[r.Id].Attachments.Count==1,"Conflict resolution failed");
  // Legacy ZIP manifests did not identify the current snapshot. Order and remote timestamps must not choose it.
  Transfer legacy=new Transfer{Id=Store.NewId(),Records=new List<Record>{second,initial,edited}};Need(TransferImport.Heads(legacy).Single().Revision==second.Revision,"Legacy head incorrectly chosen by package order");legacy.CurrentRevisions.Add(second.Revision);Need(TransferImport.Heads(legacy).Single().Revision==second.Revision,"Explicit head ignored");
  Store reopened=new Store(master.Root);Need(reopened.Current[r.Id].Age=="33"&&reopened.Current[r.Id].Attachments.Count==1&&reopened.History(r.Id).Any(x=>x.Age=="31"),"Imported edit or history lost after reopen");
  Console.WriteLine("PASS: actual satellite ZIP export/import, age correction, preservation of independent master edits and documents, repeated import, conflict defer/retry, legacy revision selection and reopen.");
 }
 static void IndependentRegistration(string root){
  Store m=new Store(Path.Combine(root,"im"));Store sat=new Store(Path.Combine(root,"is"));sat.Config.Role="Satellite";sat.SaveSettings();
  Record local=R("Independent Patient","KUB","2026-12-10");local.Age="30";local.Gender="Male";local.Comments="Master comment";string report=m.PathOf("data/report.txt");Store.WriteNew(report,new byte[]{1,2});local.Attachments.Add(m.Attach(report,"Report"));m.Save(local,"Master registration");
  Record remote=R("Independent Patient","KUB","2026-12-10");remote.Age="31";remote.Gender="Female";remote.Comments="Satellite comment";sat.Save(remote,"Satellite registration");Need(remote.Id!=local.Id&&remote.PatientId!=local.PatientId,"Fixture must have independent identities");
  string output=sat.PathOf("data/out");Directory.CreateDirectory(output);HashSet<string> cats=new HashSet<string>{"Format"};
  Func<Record,string> noMatch=x=>{throw new Exception("Unexpected identity prompt");};Func<Record,string,string,string,string> noConflict=(r,f,a,b)=>{throw new Exception("Unexpected field prompt: "+f);};
  string archive=Ops.Export(sat,new List<Record>{remote},output,cats,false);HashSet<string> conflicts=new HashSet<string>();
  TransferResult first=TransferImport.ImportPackage(m,archive,noMatch,(r,f,a,b)=>{conflicts.Add(f);if(f=="Age")return "Value:32";if(f=="Gender")return "Keep existing";if(f=="Comments")return "Value:"+a+"\r\n"+b;throw new Exception("Unexpected conflict: "+f);});
  Need(first.Updated==1&&m.Current.Count==1&&conflicts.SetEquals(new[]{"Age","Gender","Comments"}),"Independent duplicate not reconciled");Need(m.Current[local.Id].Age=="32"&&m.Current[local.Id].Gender=="Male"&&m.Current[local.Id].Comments=="Master comment\r\nSatellite comment"&&m.Current[local.Id].Attachments.Count==1,"Custom conflict resolution or attachment preservation failed");
  int revisions=m.History(local.Id).Count;Need(TransferImport.ImportPackage(m,archive,noMatch,noConflict).AlreadyProcessed==1&&m.History(local.Id).Count==revisions,"Repeat of independent registration prompted or changed history");
  // Reopen and export only the changed head: persistent mapping, not name matching or included ancestry.
  m=new Store(m.Root);Record changed=remote.Clone();changed.Name="Corrected Name";changed.Registration="NEW-123";sat.Save(changed,"Satellite edit");string edit=Ops.Export(sat,new List<Record>{changed},output,cats,false);
  Need(TransferImport.ImportPackage(m,edit,noMatch,noConflict).Updated==1&&m.Current.Count==1&&m.Current[local.Id].Name=="Corrected Name"&&m.Current[local.Id].Registration=="NEW-123"&&m.Current[local.Id].Age=="32","Head-only rename/registration change lost durable mapping or unrelated correction");
  Record newExam=R("Corrected Name","FPP","2026-12-11");newExam.PatientId=remote.PatientId;newExam.Registration="NEW-123";sat.Save(newExam,"New examination");string examZip=Ops.Export(sat,new List<Record>{newExam},output,cats,false);
  Need(TransferImport.ImportPackage(m,examZip,x=>"patient:"+local.Id,noConflict).NewRecords==1&&m.Current[newExam.Id].PatientId==local.PatientId&&m.Current[newExam.Id].Attachments.Count==0&&m.Current[local.Id].Attachments.Count==1,"New exam linked to wrong patient or copied unrelated report");
  Need(TransferImport.ImportPackage(m,examZip,noMatch,noConflict).AlreadyProcessed==1&&m.Current.Count==2,"Repeat new exam duplicated");
  Record sameName=R("Corrected Name","KUB","2026-12-10");sameName.Registration="NEW-123";m.Save(sameName,"Second candidate");Record ambiguous=R("Corrected Name","KUB","2026-12-10");ambiguous.Registration="NEW-123";sat.Save(ambiguous);string amb=Ops.Export(sat,new List<Record>{ambiguous},output,cats,false);int prompts=0;Need(TransferImport.ImportPackage(m,amb,x=>{prompts++;return null;},noConflict).Deferred==1&&prompts==1&&m.Current.Count==3,"Ambiguous identity silently merged");
  Record unknown=R("New patient","Thyroid","2026-12-12");unknown.Registration="NEW-999";sat.Save(unknown);string unknownZip=Ops.Export(sat,new List<Record>{unknown},output,cats,false);Need(TransferImport.ImportPackage(m,unknownZip,x=>x.Id,noConflict).NewRecords==1&&m.Current[unknown.Id].PatientId==unknown.PatientId,"New patient not registered");
  Store final=new Store(m.Root);Need(final.Current.Count==4&&final.History(local.Id).Any(x=>x.Age=="30"&&x.Name=="Independent Patient")&&final.Current[local.Id].Attachments.Count==1,"History or master document lost after restart");
  Console.WriteLine("PASS: independent registration, manual field correction, repeat import, head-only changed identifiers, new exam for existing patient, ambiguous identity deferral, new patient and restart.");
 }
 static void ClinicianRegression(string root,byte[] xml){
  Store master=new Store(Path.Combine(root,"cm")),sat=new Store(Path.Combine(root,"cs"));sat.Config.Role="Satellite";sat.SaveSettings();
  Need(ClinicianDirectory.Names(master.Config).Count==0,"New directory not empty");
  Need(ClinicianDirectory.Change(master,null,"Dr. Alpha"),"Add clinician failed");
  Need(!ClinicianDirectory.Change(master,null,"dr. alpha"),"Duplicate clinician allowed");
  Record r=R("Clinician fixture","KUB","2026-12-10");r.ReferringDoctor="Dr. Referrer";r.Radiologist="Dr. Alpha";master.Save(r,"Registration");string initial=r.Revision;
  Need(ClinicianDirectory.Change(master,"Dr. Alpha","Dr. Beta"),"Rename clinician failed");
  Need(ClinicianDirectory.Change(master,"Dr. Beta",null),"Remove clinician failed");
  master=new Store(master.Root);Need(ClinicianDirectory.Names(master.Config).Count==0&&master.Current[r.Id].Radiologist=="Dr. Alpha","Removing directory name altered prior examination");
  Need(Directory.GetFiles(master.PathOf("data/settings"),"*.xml").Any(path=>ClinicianDirectory.Names(Store.Deserialize<Settings>(File.ReadAllBytes(path))).Contains("Dr. Alpha")),"Directory history lost");
  // Old satellites omit the newly added XML fields. Omission must never erase the master values.
  Record old=r.Clone();old.ReferringDoctor=null;old.Radiologist=null;sat.Save(old,"Legacy registration");
  string output=sat.PathOf("data/out");Directory.CreateDirectory(output);HashSet<string> cats=new HashSet<string>();
  Func<Record,string> noMatch=x=>{throw new Exception("Unexpected clinician identity prompt");};Func<Record,string,string,string,string> noConflict=(rec,field,a,b)=>{throw new Exception("Unexpected clinician conflict: "+field);};
  Record legacy=old.Clone();legacy.Age="33";sat.Save(legacy,"Legacy age edit");
  string legacyZip=Ops.Export(sat,new List<Record>{legacy},output,cats,true);
  Need(TransferImport.ImportPackage(master,legacyZip,noMatch,noConflict).Updated==1,"Legacy import failed");
  Need(master.Current[r.Id].Radiologist=="Dr. Alpha"&&master.Current[r.Id].ReferringDoctor=="Dr. Referrer","Legacy package erased fields");
  // A new satellite revision, based on a real master snapshot with both fields, can update both.
  Store updated=new Store(Path.Combine(root,"cu"));updated.Config.Role="Satellite";updated.SaveSettings();Record clinicianBaseline=master.Current[r.Id].Clone();updated.Save(clinicianBaseline,"Satellite initial record");Record edited=clinicianBaseline.Clone();edited.ReferringDoctor="Dr. New Referrer";edited.Radiologist="Dr. New Sonologist";updated.Save(edited,"Clinician edit");string out2=updated.PathOf("data/out");Directory.CreateDirectory(out2);
  string zip=Ops.Export(updated,new List<Record>{edited},out2,cats,true);
  Need(TransferImport.ImportPackage(master,zip,noMatch,noConflict).Updated==1,"Clinician transfer failed");Record actual=master.Current[r.Id];Need(actual.ReferringDoctor==edited.ReferringDoctor&&actual.Radiologist==edited.Radiologist,"Clinician transfer values missing");
  Need(master.History(r.Id).Any(x=>x.Revision==initial&&x.Radiologist=="Dr. Alpha"),"Historical clinician lost");
  string audit=AuditHistory.Compare(r,actual).Details;Need(audit.Contains("Dr. Alpha")&&audit.Contains("Dr. New Sonologist")&&audit.Contains("Dr. New Referrer"),"Clinician audit fields missing");
  XmlDocument doc=new XmlDocument();doc.LoadXml(Encoding.UTF8.GetString(DocxFormats.InsertHeader(xml,actual,"Centre")));Need(doc.InnerText.Contains(actual.ReferringDoctor)&&doc.InnerText.Contains(actual.Radiologist),"Worksheet clinician fields missing");
  Need(TransferImport.ImportPackage(master,zip,noMatch,noConflict).AlreadyProcessed==1,"Repeat clinician import failed");
  Record clear=edited.Clone();clear.Radiologist="";updated.Save(clear,"Clear clinician");string clearZip=Ops.Export(updated,new List<Record>{clear},out2,cats,false);Need(TransferImport.ImportPackage(master,clearZip,noMatch,noConflict).Updated==1&&master.Current[r.Id].Radiologist=="","Explicit clear not applied");
  Console.WriteLine("PASS: clinician directory persistence/history, non-destructive removal, legacy ZIP safety, both clinician fields transfer, audit, worksheet, repeat import and explicit clearing.");
 }
 static void ScannerProfileRegression(string root){
  Store scanStore=new Store(Path.Combine(root,"sc"));Need(scanStore.Config.Acquisition!=null&&!scanStore.Config.Acquisition.Configured,"Legacy/default profile incorrectly configured");
  scanStore.Config.Printing.Printer="Fictional printer";ScannerProfile profile=new ScannerProfile{DeviceId="fictional-wia-device",DeviceName="Synthetic scanner",SourceId="source-1",SourceName="Flatbed",Mode=2,Dpi=300,Width=ScannerProfileRules.Pixels(210,300),Height=ScannerProfileRules.Pixels(297,300),Format="PNG",SetBrightness=true,Brightness=100,SetContrast=true,Contrast=-50};profile.Validate();scanStore.Config.Acquisition=profile;scanStore.SaveSettings();
  Store again=new Store(scanStore.Root);ScannerProfile saved=again.Config.Acquisition;Need(saved.Configured&&saved.DeviceId==profile.DeviceId&&saved.DeviceName==profile.DeviceName&&saved.SourceId==profile.SourceId&&saved.SourceName==profile.SourceName&&saved.Mode==2&&saved.Dpi==300&&saved.Width==2480&&saved.Height==3507&&saved.Format=="PNG"&&saved.SetBrightness&&saved.Brightness==100&&saved.SetContrast&&saved.Contrast==-50,"Saved scanner profile did not round-trip");Need(again.Config.Printing.Printer=="Fictional printer","Scanner setup changed printer");
  ScannerProfile change=saved.Clone();change.Mode=4;Need(saved.Mode==2,"Profile clone mutated original");Need(ScannerProfileRules.SameFormat("jpeg","JPEG")&&ScannerProfileRules.SameFormat("tiff","TIFF")&&!ScannerProfileRules.SameFormat("bmp","PNG"),"Scan format mismatch logic wrong");Need(ScannerProfileRules.FormatGuid("PNG")=="{B96B3CAF-0728-11D3-9D7B-0000F81EF32E}","PNG format GUID incorrect");
  change.Width=100000;change.Height=100000;bool blocked=false;try{change.Validate();}catch(IOException){blocked=true;}Need(blocked,"Oversized scan region accepted");
  Console.WriteLine("PASS: saved scanner profile round-trip, independent printer, geometry, clone, format detection and resource validation. No physical WIA scanner used.");
 }
 static void ScanIntakeRegression(string root){
  Settings legacy=Store.Deserialize<Settings>(Encoding.UTF8.GetBytes("<Settings><Centre>Legacy</Centre></Settings>"));
  Need(legacy.ScanMonitoringEnabled,"Legacy scanner monitoring must remain enabled");
  Need(!legacy.IncludeEarlierScans&&!legacy.PrescriptionOnly,"Legacy defaults must be live-only and full workspace");
  Store prefs=new Store(Path.Combine(root,"rxp"));Need(!prefs.Config.IncludeEarlierScans&&!prefs.Config.PrescriptionOnly,"New installation defaults incorrect");
  prefs.Config.Scanner=Path.Combine(root,"rx");prefs.Config.ScanMonitoringEnabled=false;
  prefs.Config.IncludeEarlierScans=true;prefs.Config.PrescriptionOnly=true;prefs.SaveSettings();
  Store reopenedPrefs=new Store(prefs.Root);Need(reopenedPrefs.Config.IncludeEarlierScans&&reopenedPrefs.Config.PrescriptionOnly,"Intake preferences lost on restart");
  Need(!reopenedPrefs.Config.ScanMonitoringEnabled&&reopenedPrefs.Config.Scanner==prefs.Config.Scanner,"Disable monitoring lost the folder or toggle");reopenedPrefs.Config.ScanMonitoringEnabled=true;
  reopenedPrefs.Config.IncludeEarlierScans=false;reopenedPrefs.Config.PrescriptionOnly=false;reopenedPrefs.SaveSettings();
  Settings reset=new Store(prefs.Root).Config;Need(reset.ScanMonitoringEnabled&&reset.Scanner==prefs.Config.Scanner,"Re-enable monitoring not persisted with saved folder");Need(!reset.IncludeEarlierScans&&!reset.PrescriptionOnly,"Disabled preferences not retained");
  ScanArrivalPolicy policy=new ScanArrivalPolicy();Dictionary<string,string> files=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);files.Add("old.jpg","old-v1");
  Need(policy.Observe(files,false).Count==0&&policy.Observe(files,false).Count==0,"Startup backlog was suggested");
  Need(policy.Observe(files,true).Single().Key=="old.jpg","Catch-up did not include existing scan");
  Need(policy.Observe(files,false).Count==0,"Turning catch-up off did not restore live-only policy");
  files.Add("new.pdf","new-v1");Need(policy.Observe(files,false).Count==0,"New scan was not allowed to stabilize");
  Need(policy.Observe(files,false).Single().Key=="new.pdf","Live arrival missed");
  files["old.jpg"]="old-v2";Need(policy.Observe(files,false).Count==1,"Changed file presented before stable");
  Need(policy.Observe(files,false).Count==2,"Changed startup file was not eligible");
  files.Remove("old.jpg");policy.Observe(files,false);files.Add("old.jpg","old-v1");
  Need(policy.Observe(files,false).Count==1&&policy.Observe(files,false).Count==2,"Removed and re-created path was missed");
  policy.Reset();Need(policy.Observe(files,false).Count==0&&policy.Observe(files,false).Count==0,"Folder reconfiguration did not establish new baseline");
  string folder=Path.Combine(root,"rx");Directory.CreateDirectory(folder);string earlier=Path.Combine(folder,"earlier.jpg"),later=Path.Combine(folder,"later.pdf");
  Store.WriteNew(earlier,new byte[]{1,2,3});Store.WriteNew(Path.Combine(folder,"ignored.txt"),new byte[]{4});
  ScanArrivalSession session=new ScanArrivalSession();session.Prime(folder);Need(session.Available&&session.Poll(false).Count==0,"Actual folder startup baseline failed");
  Store.WriteNew(later,new byte[]{5,6,7});Need(session.Poll(false).Count==0,"Actual new file not stabilized");
  Need(session.Poll(false).Single().Key==later,"Actual new file missed");Need(session.Poll(true).Count==2,"Actual catch-up failed");
  Need(session.Poll(false).Single().Key==later,"Actual catch-up off lost live arrival or included backlog");
  ScanArrivalSession restarted=new ScanArrivalSession();restarted.Prime(folder);Need(restarted.Poll(false).Count==0&&restarted.Poll(true).Count==2,"Restart did not establish new baseline");
  Need(File.ReadAllBytes(earlier).SequenceEqual(new byte[]{1,2,3})&&File.ReadAllBytes(later).SequenceEqual(new byte[]{5,6,7})&&Directory.GetFiles(folder).Length==3,"Monitoring modified scanner files");
  string missing=Path.Combine(root,"rx2");session.Prime(missing);Need(!session.Available,"Missing folder marked accessible");Directory.CreateDirectory(missing);Store.WriteNew(Path.Combine(missing,"existing.png"),new byte[]{8});
  Need(session.Poll(false).Count==0&&session.Available&&session.Poll(false).Count==0,"Unavailable-at-start folder baseline incorrect");Need(session.Poll(true).Count==1,"Catch-up after reconnect failed");
  Need(ScanArrivalSession.Supported("sample.gif")&&ScanArrivalSession.Supported("sample.PDF")&&!ScanArrivalSession.Supported("sample.exe"),"Scanner extension policy regression");
  Console.WriteLine("PASS: live-only scanner default, catch-up toggle, stability, changed and re-created paths, restart/reconfigure, unavailable folder, source preservation and mode preference persistence.");
 }
 static void PrescriptionExportRegression(string root){
  Store store=new Store(Path.Combine(root,"re"));string source=store.PathOf("data/scan.jpg");Store.WriteNew(source,new byte[]{10,20,30});
  PrescriptionCapture one=PrescriptionDayStore.Accept(store,source,90),two=PrescriptionDayStore.Accept(store,source,0),unselected=PrescriptionDayStore.Accept(store,source,0);
  one.Pages.Add(store.Attach(source,"Prescription"));PrescriptionDayStore.Save(store,one);
  List<PrescriptionDayRow> rows=new List<PrescriptionDayRow>{new PrescriptionDayRow{Capture=one,Pages=one.Pages,Accepted=Store.Utc(one.AcceptedUtc).ToLocalTime()},new PrescriptionDayRow{Capture=two,Pages=two.Pages,Accepted=Store.Utc(two.AcceptedUtc).ToLocalTime()}};
  string dest=store.PathOf("out");Directory.CreateDirectory(dest);string zip=PrescriptionExport.Write(store,rows,dest,true);Need(Path.GetExtension(zip)==".7z","Default archive is not 7z");ArchiveBackend.Verify(zip);
  string extracted=store.PathOf("ex");ArchiveBackend.Extract(zip,extracted);Need(Directory.GetFiles(extracted,"*",SearchOption.AllDirectories).Length==4,"Bulk archive lost pages or included an unselected prescription");foreach(string page in Directory.GetFiles(extracted,"*.jpg",SearchOption.AllDirectories))Need(File.ReadAllBytes(page).SequenceEqual(new byte[]{10,20,30}),"Archive changed scan bytes");Need(Directory.GetFiles(extracted,"*.jpg",SearchOption.AllDirectories).Length==3,"Incorrect page count");
  string zipAlternative=PrescriptionExport.Write(store,rows,dest,true,"zip");Need(Path.GetExtension(zipAlternative)==".zip","ZIP alternative missing");ArchiveBackend.Verify(zipAlternative);string zex=store.PathOf("zx");ArchiveBackend.Extract(zipAlternative,zex);Need(Directory.GetFiles(zex,"*.jpg",SearchOption.AllDirectories).Length==3,"ZIP alternative lost files");
  string legacy=Path.Combine(dest,"legacy.zip");Zip.Create(legacy,new List<ZipEntry>{new ZipEntry{Name="legacy/scan.jpg",File=source}});string lex=store.PathOf("lx");ArchiveBackend.Extract(legacy,lex);Need(Store.EqualFiles(source,Path.Combine(lex,"legacy/scan.jpg")),"Legacy ZIP import failed");
  foreach(string unsafeName in new[]{"../escape","C:/escape","a/../b","a/NUL.txt","a/b:stream","a/"}){bool blocked=false;try{ArchiveBackend.SafeName(unsafeName);}catch(IOException){blocked=true;}Need(blocked,"Unsafe archive name accepted: "+unsafeName);}
  string folder=PrescriptionExport.Write(store,rows,dest,false);Need(Directory.GetFiles(folder,"*.jpg",SearchOption.AllDirectories).Length==3,"Bulk folder export lost duplicate filenames or pages");
  string manifest=File.ReadAllText(Path.Combine(folder,"Prescription_index.csv"));Need(manifest.Contains(one.Id)&&manifest.Contains(two.Id)&&!manifest.Contains(unselected.Id)&&manifest.Contains(",90,"),"Export index incorrect");
  string repeat=PrescriptionExport.Write(store,rows,dest,true);Need(repeat!=zip&&File.Exists(zip),"Repeated export overwrote previous output");Need(PrescriptionDayStore.ReadDay(store,DateTime.Today).Count==3&&File.ReadAllBytes(source).SequenceEqual(new byte[]{10,20,30}),"Export changed source data");
  bool refused=false;try{PrescriptionExport.Write(store,new List<PrescriptionDayRow>(),dest,true);}catch(IOException){refused=true;}Need(refused,"Empty export not rejected");
  Console.WriteLine("PASS: selected prescription 7z, ZIP and folder export, multi-page ordering, repeated filenames, source preservation, manifest and repeated exports.");
 }
 static void PrescriptionDayRegression(string root){
  Store rxStore=new Store(Path.Combine(root,"rd"));string source=rxStore.PathOf("data/scan.jpg");Store.WriteNew(source,new byte[]{11,12,13});
  PrescriptionCapture accepted=PrescriptionDayStore.Accept(rxStore,source,90);DateTime acceptedDay=Store.Utc(accepted.AcceptedUtc).ToLocalTime().Date;
  Need(rxStore.Current.Count==0&&String.IsNullOrEmpty(accepted.Name),"Optional prescription intake created a patient or required details");
  Need(Store.EqualFiles(source,rxStore.PathOf(accepted.Pages[0].RelativePath)),"Accepted scan not preserved");
  accepted.Name="Optional details";accepted.Radiologist="Test clinician";accepted.Pages.Add(rxStore.Attach(source,"Prescription"));PrescriptionDayStore.Save(rxStore,accepted);
  Store rxReopened=new Store(rxStore.Root);PrescriptionCapture restored=PrescriptionDayStore.ReadDay(rxReopened,acceptedDay).Single();
  Need(restored.Id==accepted.Id&&restored.Name=="Optional details"&&restored.Radiologist=="Test clinician"&&restored.Pages.Count==2&&restored.Pages[0].Rotation==90,"Prescription details, pages or orientation lost on restart");
  Need(Directory.GetFiles(rxStore.PathOf("data/rx/"+acceptedDay.ToString("yyyyMMdd",System.Globalization.CultureInfo.InvariantCulture)),"*.xml").Length==2,"Old prescription intake version lost");
  Need(PrescriptionDayStore.ReadDay(rxReopened,acceptedDay.AddDays(-1)).Count==0,"Daily list included another day");
  Record clinical=R("Registered patient","KUB",acceptedDay.ToString("yyyy-MM-dd"));clinical.Attachments.Add(rxReopened.Attach(source,"Prescription"));rxReopened.Save(clinical);
  DateTime first=rxReopened.PrescriptionAccepted(clinical.Attachments[0]);clinical.Name="Changed name";rxReopened.Save(clinical);
  Need(first!=DateTime.MinValue&&new Store(rxReopened.Root).PrescriptionAccepted(clinical.Attachments[0])==first,"Original clinical prescription acceptance date changed on edit or reload");
  Need(File.ReadAllBytes(source).SequenceEqual(new byte[]{11,12,13}),"Original scan modified");
  Console.WriteLine("PASS: unregistered prescription intake, daily retrieval, optional details and pages, revision preservation and original registered-prescription acceptance date.");
 }
 static void ImagePreviewRegression(string root){
  string dir=Path.Combine(root,"im");Directory.CreateDirectory(dir);
  string[] extensions={"jpg","png","bmp","tif","gif"};
  System.Drawing.Imaging.ImageFormat[] formats={System.Drawing.Imaging.ImageFormat.Jpeg,System.Drawing.Imaging.ImageFormat.Png,System.Drawing.Imaging.ImageFormat.Bmp,System.Drawing.Imaging.ImageFormat.Tiff,System.Drawing.Imaging.ImageFormat.Gif};
  for(int imageIndex=0;imageIndex<extensions.Length;imageIndex++){
   string file=Path.Combine(dir,"test."+extensions[imageIndex]);byte[] bytes;
   using(System.Drawing.Bitmap fixture=new System.Drawing.Bitmap(24,40))using(MemoryStream output=new MemoryStream()){fixture.SetPixel(1,1,System.Drawing.Color.Black);fixture.Save(output,formats[imageIndex]);bytes=output.ToArray();}
   Store.WriteNew(file,bytes);int count;
   using(System.Drawing.Bitmap decoded=DocumentPreview.LoadFrame(file,0,90,out count)){Need(decoded.Width==40&&decoded.Height==24&&count==1,"Image format/rotation failed: "+extensions[imageIndex]);}
   Need(File.ReadAllBytes(file).SequenceEqual(bytes),"Image preview changed original file");
  }
  Console.WriteLine("PASS: JPEG, PNG, BMP, TIFF and GIF bitmap decoding, rotation and source preservation. PDF shell handler and GUI not tested.");
 }
 static void TooltipPreference(string root){
  Settings legacy=Store.Deserialize<Settings>(Encoding.UTF8.GetBytes("<Settings><Centre>Legacy</Centre></Settings>"));Need(legacy.ShowTooltips,"Legacy settings must default to enabled tooltips");
  Store preferenceStore=new Store(Path.Combine(root,"tips"));Need(preferenceStore.Config.ShowTooltips,"Tooltips default missing");preferenceStore.Config.ShowTooltips=false;preferenceStore.SaveSettings();Need(!new Store(preferenceStore.Root).Config.ShowTooltips,"Disabled tooltip preference not persisted");preferenceStore.Config.ShowTooltips=true;preferenceStore.SaveSettings();Need(new Store(preferenceStore.Root).Config.ShowTooltips,"Enabled tooltip preference not persisted");
  Need(InterfaceTips.Description("EntryRadiologistSonologist","").Contains("type"),"Clinician write-in help missing");Need(InterfaceTips.Description("FilterDateFrom","").Contains("Tick"),"Date filter help missing");Console.WriteLine("PASS: tooltip defaults, persistence and core help text (non-GUI).");
 }
 static void SnapshotOrderRegression(string root){
  // Fixed clock tests must not depend on thread sleeps or Windows clock resolution.
  DateTime fixedUtc=new DateTime(2026,12,11,12,0,0,DateTimeKind.Utc);
  DateTime t1=Store.NextStampTime(fixedUtc,DateTime.MinValue);
  DateTime t2=Store.NextStampTime(fixedUtc,t1);
  DateTime t3=Store.NextStampTime(fixedUtc.AddSeconds(-1),t2);
  Need(t1==fixedUtc&&t2==t1.AddTicks(1)&&t3==t2.AddTicks(1),"Repeated/backward clock is not strictly ordered");
  Need(Store.NextStampTime(fixedUtc.AddSeconds(1),t3)==fixedUtc.AddSeconds(1),"Forward clock did not advance");
  string prior=Store.Stamp();for(int i=0;i<256;i++){string next=Store.Stamp();Need(String.CompareOrdinal(prior,next)<0,"Stamp order not strictly increasing");prior=next;}
  Store original=new Store(Path.Combine(root,"ord"));
  string originalSettings=Directory.GetFiles(original.PathOf("data/settings"),"*.xml").Single();byte[] originalBytes=File.ReadAllBytes(originalSettings);
  // Simulate an on-disk repository created with a clock ahead of the current clock.
  DateTime future=DateTime.UtcNow.AddDays(2);
  string prefix=future.ToString("yyyyMMdd_HHmmss_fffffff",System.Globalization.CultureInfo.InvariantCulture);
  string oldPath=original.PathOf("data/settings/"+prefix+"_ffffffffffffffffffffffffffffffff.xml");
  original.Config.Centre="Future snapshot";original.Config.ShowTooltips=false;byte[] oldBytes=Store.Serialize(original.Config);Store.WriteNew(oldPath,oldBytes);
  Record old=R("Synthetic snapshot ordering","KUB","2026-12-11");old.Revision=Store.NewId();old.ModifiedUtc=future.ToString("o");old.Origin=original.Config.Terminal;
  string oldRecord=original.PathOf("data/revisions/"+prefix+"_ffffffffffffffffffffffffffffffff.xml");byte[] recordBytes=Store.Serialize(old);Store.WriteNew(oldRecord,recordBytes);
  Store opened=new Store(original.Root);Need(!opened.Config.ShowTooltips&&opened.Config.Centre=="Future snapshot","Existing future settings not loaded");
  for(int i=0;i<8;i++){
   opened.Config.ShowTooltips=i%2==0;opened.Config.PageSize=60+i;opened.SaveSettings();
   Store again=new Store(opened.Root);Need(again.Config.ShowTooltips==opened.Config.ShowTooltips&&again.Config.PageSize==opened.Config.PageSize,"Latest settings not selected after rapid save/reopen");
  }
  Record edited=opened.Current[old.Id].Clone();edited.Age="44";opened.Save(edited,"Synthetic ordering test");edited.Age="45";opened.Save(edited,"Second synthetic ordering test");
  Store reopened=new Store(opened.Root);Need(reopened.Current[old.Id].Age=="45","Current examination reverted after clock rollback");
  Need(reopened.History(old.Id).Select(x=>x.Age).SequenceEqual(new[]{"31","44","45"}),"Historical revision publication order lost");
  Need(Directory.GetFiles(opened.PathOf("data/settings"),"*.xml").Length==10,"Settings snapshots not preserved");
  Need(File.ReadAllBytes(originalSettings).SequenceEqual(originalBytes)&&File.ReadAllBytes(oldPath).SequenceEqual(oldBytes)&&File.ReadAllBytes(oldRecord).SequenceEqual(recordBytes),"Previous snapshots modified");
  Console.WriteLine("PASS: deterministic repeated/backward clock, rapid settings save/reopen, future-dated repository, ordered examination history and prior snapshot preservation.");
 }
 static void DicomFolderRegression(string root){
  Record abc=R("abc xyz","Thyroid","2026-12-10"),john=R("John Doe","FPP","2026-12-10");
  DicomNameIndex index=new DicomNameIndex(new[]{abc,john});
  Need(DicomNameIndex.Normalize("12 abc XYZ 25M")==DicomNameIndex.Normalize(abc.Name),"Folder age / registration normalization failed");
  Need(DicomNameIndex.Normalize("K234_JOHN_DOE_31Y/M")==DicomNameIndex.Normalize(john.Name),"Folder prefix / suffix normalization failed");
  Need(DicomNameIndex.Normalize("DR. John^Doe 31Y / M")==DicomNameIndex.Normalize(john.Name),"DICOM name separator normalization failed");
  Need(DicomNameIndex.Normalize("JOHN DOE JR")!=DicomNameIndex.Normalize(john.Name),"Meaningful name suffix removed");
  DicomEvidence agreed=index.Evaluate("ABC^XYZ",new[]{"12 abc XYZ 25M"});Need(agreed.SafeFor(abc)&&agreed.FolderMatches.Count==1,"Consistent folder / header match failed");
  DicomEvidence absent=index.Evaluate("",new[]{"Images","12 abc XYZ 25M"});Need(absent.Automatic==null&&absent.FolderMatches.Count==1&&absent.Candidates.Single().Id==abc.Id,"Folder-only match must suggest a candidate without silently attaching");
  DicomEvidence conflict=index.Evaluate("JOHN DOE",new[]{"12 abc XYZ 25M"});Need(conflict.Automatic==null&&conflict.Candidates.Count()==2,"Conflicting folder / header identity accepted");
  DicomEvidence unknown=index.Evaluate("Other patient",new[]{"12 abc XYZ 25M"});Need(unknown.Automatic==null&&unknown.FolderMatches.Count==1,"Unknown embedded name with matching folder lost");
  Need(index.Evaluate("JOHN DOE",new[]{"Images"}).SafeFor(john),"Existing metadata matching regressed");
  Need(!index.Evaluate("JOHN DOE",new[]{"Images"}).SafeFor(abc),"Wrong explicit destination accepted");
  Need(!index.Evaluate("",new[]{"unrelated"}).Candidates.Any(),"Unmatched folder assigned");
  Record sameName=R("ABC XYZ","KUB","2026-12-10");index=new DicomNameIndex(new[]{abc,john,sameName});
  Need(index.Evaluate("abc xyz",new[]{"12 abc XYZ 25M"}).Automatic==null,"Multiple exams silently assigned");
  sameName.Retired=true;index=new DicomNameIndex(new[]{abc,john,sameName});Need(index.Evaluate("abc xyz",new[]{"12 abc XYZ 25M"}).SafeFor(abc),"Retired exam included");
  // Exercise the actual metadata reader and ancestor extraction against a tiny explicit-VR synthetic header.
  string dir=Path.Combine(root,"12 abc XYZ 25M");Directory.CreateDirectory(dir);string path=Path.Combine(dir,"test.dcm");
  using(MemoryStream m=new MemoryStream()){using(BinaryWriter w=new BinaryWriter(m)){w.Write(new byte[128]);w.Write(Encoding.ASCII.GetBytes("DICM"));w.Write((ushort)16);w.Write((ushort)16);w.Write(Encoding.ASCII.GetBytes("PN"));byte[] pn=Encoding.ASCII.GetBytes("JOHN DOE");w.Write((ushort)pn.Length);w.Write(pn);w.Flush();Store.WriteNew(path,m.ToArray());}}
  Need(Ops.IsDicom(path)&&Ops.DicomName(path)=="JOHN DOE","Synthetic metadata reader fixture failed");Need(index.Evaluate(Ops.DicomName(path),DicomNameIndex.FolderNames(path)).Automatic==null,"Renamed folder vs header disagreement not detected");
  Console.WriteLine("PASS: DICOM name and folder normalization, nested folder, ambiguity, conflicting metadata and actual minimal header reader (not GUI or full DICOM validation).");
 }
 static string NearLimit(string directory,string extension,char fill){
  // 245 UTF-16 characters: legal on the legacy API, but a destination-appended UUID would exceed MAX_PATH.
  int n=245-directory.Length-1-extension.Length;Need(n>0&&n+extension.Length<=255,"Fixture directory too long for path-budget test: "+directory);return Path.Combine(directory,new string(fill,n)+extension);
 }
 static void PathBudget(Store s){
  string dir=s.PathOf("data/path-test");Directory.CreateDirectory(dir);
  string a=NearLimit(dir,".bin",'a'),b=NearLimit(dir,".bin",'b'),z=NearLimit(dir,".zip",'z');
  Need(a.Length==245&&Store.PartialPath(a).Length<260,"Write staging path exceeds legacy limit");
  Store.WriteNew(a,new byte[]{7,8,9});Store.CopyNew(a,b);Need(Store.EqualFiles(a,b),"Long destination copy failed");
  Zip.Create(z,new List<ZipEntry>{new ZipEntry{Name="test.bin",File=a}});Zip.Verify(z);
  bool refused=false;try{Store.WriteNew(a,new byte[]{0});}catch(IOException){refused=true;}Need(refused&&File.ReadAllBytes(a).SequenceEqual(new byte[]{7,8,9}),"No-clobber check failed");
  Need(Directory.GetFiles(dir,".rr_*.partial").Length>=1,"Failed staging artifact was not retained");
  Console.WriteLine("PASS: 245-character destination paths, write/copy/ZIP staging, no-clobber and retained failed stage.");
 }
 static void Scale(string root){
  // Deliberately isolate active-record memory/query costs from cold disk start and GUI costs.
  foreach(int size in new[]{10000,50000,100000}){Store s=new Store(Path.Combine(root,"scale_"+size));Stopwatch clock=Stopwatch.StartNew();for(int i=0;i<size;i++){Record r=R("Synthetic patient "+i,"KUB",new DateTime(2020,1,1).AddDays(i%2500).ToString("yyyy-MM-dd"));r.Registration="X"+i;s.Current.Add(r.Id,r);}long load=clock.ElapsedMilliseconds;RecordOrderIndex index=new RecordOrderIndex();clock.Reset();clock.Start();IList<Record> ordered=index.Sorted(s,"ExamDate",true,r=>r.ExamDate);long sort=clock.ElapsedMilliseconds;clock.Reset();clock.Start();for(int j=0;j<10;j++){string name="patient "+(j*111);int n=ordered.Count(r=>RecordFilter.Matches(r,name,"","","","",null,null));Need(n>0,"Synthetic match missing");}Console.WriteLine(size+" active in-memory records: creation "+load+" ms; first sort "+sort+" ms; 10 substring searches "+clock.ElapsedMilliseconds+" ms. No disk history or GUI benchmark.");}
 }
}
