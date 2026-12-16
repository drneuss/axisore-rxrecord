using System;
using System.IO;
using System.Linq;
using System.Xml;
using System.Text;
using System.Collections.Generic;
namespace Axisore.RadRecord {
 // One ordinary DOCX input path. No template mapping or required placeholders.
 public static class DocxFormats {
  const string W="http://schemas.openxmlformats.org/wordprocessingml/2006/main";
  const string X="http://www.w3.org/XML/1998/namespace";
  static XmlElement E(XmlDocument d,string name){return d.CreateElement("w",name,W);}
  static XmlElement Val(XmlElement parent,string name,string val){XmlElement e=E(parent.OwnerDocument,name);e.SetAttribute("val",W,val);parent.AppendChild(e);return e;}
  static string Clean(string text){return System.Text.RegularExpressions.Regex.Replace(text??"",@"\s+"," ").Trim();}
  static string Field(string caption,string value){return caption+": "+Clean(value);}
  static void Run(XmlElement p,string text,int points,bool bold){
   XmlDocument d=p.OwnerDocument;XmlElement r=E(d,"r"),rp=E(d,"rPr");r.AppendChild(rp);
   XmlElement fonts=E(d,"rFonts");foreach(string a in new[]{"ascii","hAnsi","eastAsia","cs"})fonts.SetAttribute(a,W,"Arial");rp.AppendChild(fonts);
   Val(rp,"b",bold?"1":"0");Val(rp,"i","0");Val(rp,"color","000000");Val(rp,"sz",(points*2).ToString(System.Globalization.CultureInfo.InvariantCulture));Val(rp,"szCs",(points*2).ToString(System.Globalization.CultureInfo.InvariantCulture));
   XmlElement t=E(d,"t");t.SetAttribute("space",X,"preserve");t.InnerText=text;r.AppendChild(t);p.AppendChild(r);
  }
  static XmlElement Line(XmlDocument d,string text,int points,bool first,bool last){
   XmlElement p=E(d,"p"),pp=E(d,"pPr");p.AppendChild(pp);
   // Keep header together but do not bind the last line to an arbitrarily large first template paragraph.
   Val(pp,"keepNext",last?"0":"1");Val(pp,"keepLines","1");
   XmlElement spacing=E(d,"spacing");spacing.SetAttribute("before",W,"0");spacing.SetAttribute("after",W,last?"80":"20");spacing.SetAttribute("line",W,"240");spacing.SetAttribute("lineRule",W,"auto");pp.AppendChild(spacing);Val(pp,"jc","left");
   string[] fields=text.Split(new[]{"   |   "},StringSplitOptions.None);
   for(int i=0;i<fields.Length;i++){if(i>0)Run(p,"   |   ",points,false);int colon=fields[i].IndexOf(": ",StringComparison.Ordinal);if(colon<0){Run(p,fields[i],points,false);continue;}Run(p,fields[i].Substring(0,colon+2),points,true);bool name=first&&i==0;Run(p,fields[i].Substring(colon+2),name?points+1:points,name);}
   return p;
  }
  static string[] Texts(XmlNode n,XmlNamespaceManager ns){return n.SelectNodes(".//w:t",ns).Cast<XmlNode>().Select(x=>x.InnerText).ToArray();}
  static void RemoveKnownV1PackHeader(XmlNode body,XmlNamespaceManager ns){
   // Only the exact header from the previously distributed Axisore v1 format pack.
   // Do not search or remove arbitrary fields from third-party templates.
   XmlNode[] a=body.ChildNodes.Cast<XmlNode>().Where(n=>n.NodeType==XmlNodeType.Element).Take(4).ToArray();
   if(a.Length!=4||a[0].LocalName!="p"||a[1].LocalName!="p"||a[2].LocalName!="tbl"||a[3].LocalName!="p")return;
   if(!Texts(a[0],ns).SequenceEqual(new[]{"{{CENTRE}}"})||!String.Join("",Texts(a[1],ns)).StartsWith("USG ",StringComparison.Ordinal)||!Texts(a[2],ns).SequenceEqual(new[]{"Name: {{NAME}}","Reg. no.: {{REGISTRATION}}","Age: {{AGE}}     Gender: {{GENDER}}","Date: {{EXAM_DATE}}","Examination: {{EXAM_TYPE}}","LMP: {{LMP}}"})||!Texts(a[3],ns).SequenceEqual(new[]{"Clinical details / comments: {{COMMENTS}}"}))return;
   body.RemoveChild(a[0]);body.RemoveChild(a[2]);body.RemoveChild(a[3]);
  }
  public static byte[] InsertHeader(byte[] original,Record r,string centre){return InsertHeader(original,r,centre,11);}
  public static byte[] InsertHeader(byte[] original,Record r,string centre,int points){
   points=Math.Max(9,Math.Min(16,points));
   XmlDocument d=new XmlDocument();d.PreserveWhitespace=true;d.XmlResolver=null;
   using(MemoryStream m=new MemoryStream(original))using(XmlReader reader=XmlReader.Create(m,new XmlReaderSettings{ProhibitDtd=true,XmlResolver=null}))d.Load(reader);
   XmlNamespaceManager ns=new XmlNamespaceManager(d.NameTable);ns.AddNamespace("w",W);
   XmlNode body=d.SelectSingleNode("/w:document/w:body",ns);if(body==null)throw new IOException("This DOCX does not contain a supported Word document body.");
   RemoveKnownV1PackHeader(body,ns);
   List<string> lines=new List<string>();
   lines.Add(Field("Name",r.Name)+"   |   "+Field("Age / Gender",Clean(r.Age)+(String.IsNullOrEmpty(Clean(r.Gender))?"":" / "+Clean(r.Gender)))+"   |   "+Field("Reg. no.",r.Registration));
   string second=Field("Date",r.ExamDate)+"   |   "+Field("USG",r.ExamType);if(!String.IsNullOrEmpty(Clean(r.Lmp)))second+="   |   "+Field("LMP",r.Lmp);lines.Add(second);
   string third="";if(!String.IsNullOrEmpty(Clean(centre)))third=Field("Centre",centre);if(!String.IsNullOrEmpty(Clean(r.Comments)))third+=(third.Length==0?"":"   |   ")+Field("Comments",r.Comments);if(third.Length>0)lines.Add(third);
   string clinicians="";if(!String.IsNullOrEmpty(Clean(r.ReferringDoctor)))clinicians=Field("Referring doctor",r.ReferringDoctor);if(!String.IsNullOrEmpty(Clean(r.Radiologist)))clinicians+=(clinicians.Length==0?"":"   |   ")+Field("Radiologist / sonologist",r.Radiologist);if(clinicians.Length>0)lines.Add(clinicians);
   XmlNode first=body.FirstChild;for(int i=0;i<lines.Count;i++)body.InsertBefore(Line(d,lines[i],points,i==0,i==lines.Count-1),first);
   using(MemoryStream m=new MemoryStream()){using(XmlWriter writer=XmlWriter.Create(m,new XmlWriterSettings{Encoding=new UTF8Encoding(false),Indent=false}))d.Save(writer);return m.ToArray();}
  }
  static string WorksheetName(Record r){string name=(r.Registration+"_"+r.Name+"_"+r.ExamType+"_"+r.ExamDate);foreach(char c in Path.GetInvalidFileNameChars())name=name.Replace(c,'_');name=name.Trim(' ','.');if(name.Length>85)name=name.Substring(0,85).TrimEnd(' ','.');return "USG_"+name+".docx";}
  public static string Generate(Store s,Record r){
   Template t=s.Config.Templates.FirstOrDefault(x=>FormatCatalogue.SameName(x.Name,r.ExamType));if(t==null)throw new IOException("No format assigned to "+r.ExamType);
   string work=s.PathOf("data/format-work/"+Store.NewId()),original=s.PathOf(t.Path);Zip.Extract(original,work);
   string main=Path.Combine(work,"word","document.xml");if(!File.Exists(main))throw new IOException("Not a supported DOCX format.");
   string replacement=s.PathOf("data/format-work/"+Store.NewId()+"/document.xml");Store.WriteNew(replacement,InsertHeader(File.ReadAllBytes(main),r,s.Config.Centre,s.Config.Printing.HeaderPoints));
   List<ZipEntry> entries=new List<ZipEntry>();foreach(string f in Ops.Files(work)){string rel=f.Substring(work.Length+1).Replace('\\','/');entries.Add(new ZipEntry{Name=rel,File=rel=="word/document.xml"?replacement:f});}
   string output=s.PathOf("data/generated/"+Store.NewId()+"/"+WorksheetName(r));Directory.CreateDirectory(Path.GetDirectoryName(output));Zip.Create(output,entries);return output;
  }
 }
}
