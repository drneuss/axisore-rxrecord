using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Axisore.RadRecord {
 [Serializable] public class ScannerProfile {
  public string DeviceId="",DeviceName="",SourceId="",SourceName="",Format="BMP";
  public int Mode=1,Dpi=300,Width=0,Height=0,Brightness=0,Contrast=0;
  public bool SetBrightness=false,SetContrast=false;
  [System.Xml.Serialization.XmlIgnore] public bool Configured { get { return !String.IsNullOrEmpty(DeviceId)&&!String.IsNullOrEmpty(SourceId)&&Width>0&&Height>0; } }
  public ScannerProfile Clone(){return (ScannerProfile)MemberwiseClone();}
  internal void Validate(){if(String.IsNullOrEmpty(DeviceId)||String.IsNullOrEmpty(SourceId))throw new IOException("Select a scanner and scan source.");if(Mode!=1&&Mode!=2&&Mode!=4)throw new IOException("Invalid scan colour mode.");if(Dpi<75||Dpi>1200||Width<0||Height<0||(Width==0)!=(Height==0)||Width>100000||Height>100000||((long)Width*Height)>80000000)throw new IOException("Invalid or excessively large scan area. Choose a smaller area or lower DPI.");if(Brightness< -1000||Brightness>1000||Contrast< -1000||Contrast>1000)throw new IOException("Brightness and contrast must be between -1000 and 1000.");ScannerProfileRules.FormatGuid(Format);}
 }
 internal static class ScannerProfileRules {
  internal static int Pixels(decimal mm,int dpi){return (int)Math.Floor(mm*dpi/25.4m);}
  internal static string FormatGuid(string format){switch(format){case "BMP":return "{B96B3CAB-0728-11D3-9D7B-0000F81EF32E}";case "JPEG":return "{B96B3CAE-0728-11D3-9D7B-0000F81EF32E}";case "PNG":return "{B96B3CAF-0728-11D3-9D7B-0000F81EF32E}";case "TIFF":return "{B96B3CB1-0728-11D3-9D7B-0000F81EF32E}";default:throw new IOException("Unsupported scan output format.");}}
  internal static string Extension(string format){switch(format){case "BMP":return "bmp";case "JPEG":return "jpg";case "PNG":return "png";case "TIFF":return "tif";default:throw new IOException("Unsupported scan output format.");}}
  internal static bool SameFormat(string ext,string format){ext=(ext??"").TrimStart('.').ToLowerInvariant();return ext==Extension(format)||(format=="JPEG"&&ext=="jpeg")||(format=="TIFF"&&ext=="tiff");}
  internal static ImageFormat DrawingFormat(string format){switch(format){case "BMP":return ImageFormat.Bmp;case "JPEG":return ImageFormat.Jpeg;case "PNG":return ImageFormat.Png;case "TIFF":return ImageFormat.Tiff;default:throw new IOException("Unsupported image format.");}}
 }
 internal sealed class ScannerDeviceChoice {internal string Id,Name;public override string ToString(){return Name;}}
 internal sealed class ScannerSourceChoice {internal string Id,Name;public override string ToString(){return String.IsNullOrEmpty(Name)?Id:Name;}}
 // Late-bound WIA Automation: no additional runtime or interop assembly. All COM objects
 // are created and released on the calling STA. Never fall back to ShowAcquireImage.
 internal sealed class WiaSession:IDisposable {
  readonly List<object> references=new List<object>();
  internal object Track(object value){if(value!=null&&Marshal.IsComObject(value))references.Add(value);return value;}
  internal object Get(object instance,string member,params object[] args){return Track(instance.GetType().InvokeMember(member,BindingFlags.GetProperty,null,instance,args));}
  internal object Call(object instance,string member,params object[] args){return Track(instance.GetType().InvokeMember(member,BindingFlags.InvokeMethod|BindingFlags.OptionalParamBinding,null,instance,args));}
  internal void Set(object instance,string member,object value){instance.GetType().InvokeMember(member,BindingFlags.SetProperty,null,instance,new object[]{value});}
  internal int Number(object instance,string member){return Convert.ToInt32(Get(instance,member));}
  internal string Text(object instance,string member){return Convert.ToString(Get(instance,member))??"";}
  internal object Property(object owner,int id){object properties=Get(owner,"Properties");int n=Number(properties,"Count");for(int i=1;i<=n;i++){object p=Get(properties,"Item",i);if(Number(p,"PropertyID")==id)return p;}return null;}
  internal object NeedProperty(object owner,int id){object p=Property(owner,id);if(p==null)throw new IOException("The scanner driver does not expose required property "+id+". Open Scanner settings or use folder monitoring.");return p;}
  internal int Read(object owner,int id){return Number(NeedProperty(owner,id),"Value");}
  internal void Write(object owner,int id,int value){object p=NeedProperty(owner,id);if(Number(p,"Value")==value)return;if(Convert.ToBoolean(Get(p,"IsReadOnly")))throw new IOException("Scanner setting "+id+" is read-only and differs from the saved value.");Set(p,"Value",value);}
  internal void Check(object owner,int id,int expected){int actual=Read(owner,id);if(actual!=expected)throw new IOException("Scanner setting "+id+" was changed by the driver (requested "+expected+", actual "+actual+"). Adjust Scanner settings.");}
  internal object DeviceInfos(){Type t=Type.GetTypeFromProgID("WIA.DeviceManager");if(t==null)throw new IOException("Windows Image Acquisition is unavailable. Install the scanner's compatible WIA driver, or use folder monitoring.");return Get(Track(Activator.CreateInstance(t)),"DeviceInfos");}
  internal string PropertyText(object owner,int id,string fallback){object p=Property(owner,id);return p==null?fallback:Text(p,"Value");}
  internal List<ScannerDeviceChoice> Devices(){List<ScannerDeviceChoice> result=new List<ScannerDeviceChoice>();object infos=DeviceInfos();int count=Number(infos,"Count");for(int i=1;i<=count;i++){object info=Get(infos,"Item",i);if(Number(info,"Type")!=1)continue;string id=Text(info,"DeviceID");result.Add(new ScannerDeviceChoice{Id=id,Name=PropertyText(info,7,id)});}return result;}
  internal object Connect(string id){object infos=DeviceInfos();int count=Number(infos,"Count");for(int i=1;i<=count;i++){object info=Get(infos,"Item",i);if(Number(info,"Type")==1&&String.Equals(Text(info,"DeviceID"),id,StringComparison.OrdinalIgnoreCase))return Call(info,"Connect");}throw new IOException("The saved scanner is not available. Check its power and USB connection, then press SCAN NOW again. If Windows assigned a new device identity, choose it in Scanner settings. The saved settings have not been cleared.");}
  // Enumerate only programmable root-level scan items. A flatbed such as the MG2500
  // has one; feeder-specific multi-page/duplex workflows are not implemented.
  internal List<ScannerSourceChoice> Sources(object device){List<ScannerSourceChoice> result=new List<ScannerSourceChoice>();object items=Get(device,"Items");int count=Number(items,"Count");for(int i=1;i<=count;i++){object item=Get(items,"Item",i);if(Property(item,6147)==null||Property(item,6151)==null)continue;string id=Text(item,"ItemID");result.Add(new ScannerSourceChoice{Id=id,Name=PropertyText(item,4098,"")});}return result;}
  internal object Source(object device,string id,string name){object items=Get(device,"Items");int count=Number(items,"Count");object candidate=null;int matches=0;for(int i=1;i<=count;i++){object item=Get(items,"Item",i);if(Property(item,6147)==null||Property(item,6151)==null)continue;string itemName=PropertyText(item,4098,"");if(String.Equals(Text(item,"ItemID"),id,StringComparison.OrdinalIgnoreCase)&&String.Equals(itemName,name,StringComparison.OrdinalIgnoreCase))return item;if(!String.IsNullOrEmpty(name)&&String.Equals(itemName,name,StringComparison.OrdinalIgnoreCase)){candidate=item;matches++;}}if(matches==1)return candidate;throw new IOException("The saved scan source is not available or is ambiguous. Open Scanner settings to reselect it.");}
  internal int MaxExtent(object item,int id){object p=NeedProperty(item,id);try{int v=Number(p,"SubTypeMax");if(v>0)return v;}catch(TargetInvocationException){}catch(COMException){}return Number(p,"Value");}
  public void Dispose(){for(int i=references.Count-1;i>=0;i--){try{Marshal.ReleaseComObject(references[i]);}catch(InvalidComObjectException){}}references.Clear();}
 }
 internal static class ProfileScanner {
  internal static List<ScannerDeviceChoice> Devices(){using(WiaSession w=new WiaSession())return w.Devices();}
  internal static List<ScannerSourceChoice> Sources(string id){using(WiaSession w=new WiaSession())return w.Sources(w.Connect(id));}
  static object Apply(WiaSession w,ScannerProfile p,bool setup){p.Validate();object device=w.Connect(p.DeviceId);object item=w.Source(device,p.SourceId,p.SourceName);
   w.Write(item,6146,p.Mode);w.Write(item,6147,p.Dpi);w.Write(item,6148,p.Dpi);w.Write(item,6149,0);w.Write(item,6150,0);
   if(p.Width==0){if(!setup)throw new IOException("Scanner setup is incomplete.");p.Width=w.MaxExtent(item,6151);p.Height=w.MaxExtent(item,6152);p.Validate();}
   w.Write(item,6151,p.Width);w.Write(item,6152,p.Height);
   if(p.SetBrightness)w.Write(item,6154,p.Brightness);if(p.SetContrast)w.Write(item,6155,p.Contrast);
   // Intent can contain additional quality flags; compare the colour-mode bits.
   if((w.Read(item,6146)&7)!=p.Mode)throw new IOException("The scanner did not accept the selected colour mode.");
   w.Check(item,6147,p.Dpi);w.Check(item,6148,p.Dpi);w.Check(item,6149,0);w.Check(item,6150,0);
   w.Check(item,6151,p.Width);w.Check(item,6152,p.Height);if(p.SetBrightness)w.Check(item,6154,p.Brightness);if(p.SetContrast)w.Check(item,6155,p.Contrast);
   return item;
  }
  internal static ScannerProfile ValidateOnDevice(ScannerProfile profile){ScannerProfile copy=profile.Clone();using(WiaSession w=new WiaSession()){Apply(w,copy,true);}return copy;}
  internal static string Acquire(Store store,ScannerProfile profile){if(profile==null||!profile.Configured)throw new IOException("Set up the scanner first.");try{using(WiaSession w=new WiaSession()){
   object item=Apply(w,profile,false);object image=w.Call(item,"Transfer",ScannerProfileRules.FormatGuid(profile.Format));if(image==null)throw new IOException("The scanner returned no image.");
   string ext=w.Text(image,"FileExtension").Trim().TrimStart('.').ToLowerInvariant();bool known=ScanArrivalSession.Supported("Scan."+ext)&&ext!="pdf";string folder=store.PathOf("data/acq/"+Store.NewId());if(Directory.Exists(folder)||File.Exists(folder))throw new IOException("Scan destination collision.");Directory.CreateDirectory(folder);string original=Path.Combine(folder,known?"Scan."+ext:"Scan.bin");if(File.Exists(original))throw new IOException("Scan destination already exists.");w.Call(image,"SaveFile",original);
   if(!File.Exists(original)||new FileInfo(original).Length==0)throw new IOException("Scanner returned no readable file. Any partial output remains in "+folder);
   if(!known)throw new IOException("Unsupported scanner output retained: "+original);
   using(Image check=Image.FromFile(original)){if(check.Width<1||check.Height<1)throw new IOException("Invalid scanner image retained: "+original);if(ScannerProfileRules.SameFormat(ext,profile.Format))return original;
    // Some WIA drivers return their native format despite the requested GUID. Keep
    // that original and create a separate requested-format copy only for single frames.
    foreach(Guid g in check.FrameDimensionsList)if(check.GetFrameCount(new FrameDimension(g))>1)throw new IOException("Scanner returned a multi-frame image in a different format. Original retained: "+original);
    string converted=Path.Combine(folder,"Converted."+ScannerProfileRules.Extension(profile.Format));using(FileStream output=new FileStream(converted,FileMode.CreateNew,FileAccess.Write,FileShare.None)){check.Save(output,ScannerProfileRules.DrawingFormat(profile.Format));output.Flush();}
    using(Image verify=Image.FromFile(converted)){if(verify.Width!=check.Width||verify.Height!=check.Height||verify.RawFormat.Guid!=ScannerProfileRules.DrawingFormat(profile.Format).Guid)throw new IOException("Converted image verification failed. Original retained: "+original);}return converted;
   }
  }}catch(TargetInvocationException e){throw new IOException("Scan did not complete. Check scanner power, connection and saved settings. "+(e.InnerException==null?e.Message:e.InnerException.Message),e);} }
 }
 // Show a non-blocking progress surface; the acquisition itself uses its own STA.
 // No unsafe thread abort/cancellation while a driver owns the physical scanner.
 internal static class ScannerProgress {
  internal static T Run<T>(IWin32Window owner,string message,Func<T> operation){T result=default(T);Exception error=null;bool finished=false;object gate=new object();using(Form f=new Form())using(System.Windows.Forms.Timer poll=new System.Windows.Forms.Timer()){
   f.Text="Scanner";f.StartPosition=FormStartPosition.CenterParent;f.FormBorderStyle=FormBorderStyle.FixedDialog;f.ControlBox=false;f.ShowInTaskbar=false;f.ClientSize=new Size(390,94);f.Controls.Add(new Label{Text=message,TextAlign=ContentAlignment.MiddleCenter,Dock=DockStyle.Fill});ProgressBar bar=new ProgressBar{Style=ProgressBarStyle.Marquee,MarqueeAnimationSpeed=30,Dock=DockStyle.Bottom,Height=16};f.Controls.Add(bar);
   Thread worker=new Thread(delegate(){try{result=operation();}catch(Exception e){error=e;}finally{lock(gate){finished=true;}}});worker.IsBackground=true;worker.SetApartmentState(ApartmentState.STA);
   f.FormClosing+=delegate(object sender,FormClosingEventArgs e){lock(gate){if(!finished)e.Cancel=true;}};
   poll.Interval=100;poll.Tick+=delegate{lock(gate){if(!finished)return;}poll.Stop();f.DialogResult=DialogResult.OK;f.Close();};f.Shown+=delegate{worker.Start();poll.Start();};f.ShowDialog(owner);worker.Join();if(error!=null)throw new IOException(error.Message,error);return result;
  }}
 }
 internal sealed class ScannerSettingsDialog:Form {
  readonly ComboBox devices=new ComboBox(),sources=new ComboBox(),mode=new ComboBox(),format=new ComboBox(),area=new ComboBox();
  readonly NumericUpDown dpi=Number(75,1200,300,0),width=Number(1,1000,210,1),height=Number(1,1000,297,1),brightness=Number(-1000,1000,0,0),contrast=Number(-1000,1000,0,0);
  readonly CheckBox useBrightness=new CheckBox{Text="Set brightness",AutoSize=true},useContrast=new CheckBox{Text="Set contrast",AutoSize=true};
  readonly ScannerProfile prior;bool loading;internal ScannerProfile Result;
  static NumericUpDown Number(decimal min,decimal max,decimal value,int decimals){return new NumericUpDown{Minimum=min,Maximum=max,Value=value,DecimalPlaces=decimals,Width=100};}
  static void SetNumber(NumericUpDown control,decimal value){control.Value=Math.Max(control.Minimum,Math.Min(control.Maximum,value));}
  static void Configure(ComboBox box,params object[] values){box.DropDownStyle=ComboBoxStyle.DropDownList;box.Dock=DockStyle.Fill;box.Items.AddRange(values);if(values.Length>0)box.SelectedIndex=0;}
  static void Row(TableLayoutPanel table,int index,string name,Control value){table.RowStyles.Add(new RowStyle(SizeType.AutoSize));table.Controls.Add(new Label{Text=name,AutoSize=true,Anchor=AnchorStyles.Left,Margin=new Padding(3,7,8,3)},0,index);table.Controls.Add(value,1,index);}
  internal ScannerSettingsDialog(ScannerProfile saved){prior=saved??new ScannerProfile();Text="Scanner settings";StartPosition=FormStartPosition.CenterParent;Font=new Font("Segoe UI",9);ClientSize=new Size(535,430);MinimumSize=new Size(480,440);ShowInTaskbar=false;
   Configure(devices);Configure(sources);Configure(mode,"Colour","Grayscale","Black and white");Configure(format,"BMP","JPEG","PNG","TIFF");Configure(area,"Full scanner area","A4","Letter","Custom (mm)");mode.SelectedIndex=prior.Mode==2?1:prior.Mode==4?2:0;format.SelectedItem=prior.Format;if(format.SelectedIndex<0)format.SelectedIndex=0;SetNumber(dpi,prior.Dpi);if(prior.Configured){area.SelectedIndex=3;SetNumber(width,(decimal)prior.Width*25.4m/prior.Dpi);SetNumber(height,(decimal)prior.Height*25.4m/prior.Dpi);}useBrightness.Checked=prior.SetBrightness;useContrast.Checked=prior.SetContrast;SetNumber(brightness,prior.Brightness);SetNumber(contrast,prior.Contrast);
   TableLayoutPanel layout=new TableLayoutPanel{ColumnCount=2,Dock=DockStyle.Fill,Padding=new Padding(12),AutoScroll=true};layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
   FlowLayoutPanel dimensions=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill};dimensions.Controls.Add(width);dimensions.Controls.Add(new Label{Text=" × ",AutoSize=true,Margin=new Padding(0,7,0,0)});dimensions.Controls.Add(height);
   FlowLayoutPanel b=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill};b.Controls.Add(useBrightness);b.Controls.Add(brightness);FlowLayoutPanel c=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill};c.Controls.Add(useContrast);c.Controls.Add(contrast);
   Row(layout,0,"Scanner",devices);Row(layout,1,"Scan source",sources);Row(layout,2,"Colour mode",mode);Row(layout,3,"Resolution (DPI)",dpi);Row(layout,4,"Paper / scan area",area);Row(layout,5,"Width × height (mm)",dimensions);Row(layout,6,"Output format",format);Row(layout,7,"Optional adjustment",b);Row(layout,8,"Optional adjustment",c);
   Label help=new Label{Text="Settings are saved for this scanner. The next SCAN NOW will acquire directly. If a driver rejects a value, choose a supported setting.",AutoSize=true,MaximumSize=new Size(470,0),Margin=new Padding(3,8,3,8)};layout.Controls.Add(help,0,9);layout.SetColumnSpan(help,2);
   FlowLayoutPanel buttons=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft};Button cancel=new Button{Text="Cancel",DialogResult=DialogResult.Cancel,AutoSize=true};Button save=new Button{Text="Save settings",AutoSize=true};Button refresh=new Button{Text="Refresh scanners",AutoSize=true};buttons.Controls.Add(cancel);buttons.Controls.Add(save);buttons.Controls.Add(refresh);layout.Controls.Add(buttons,0,10);layout.SetColumnSpan(buttons,2);Controls.Add(layout);AcceptButton=save;CancelButton=cancel;
   area.SelectedIndexChanged+=delegate{SetArea();};useBrightness.CheckedChanged+=delegate{brightness.Enabled=useBrightness.Checked;};useContrast.CheckedChanged+=delegate{contrast.Enabled=useContrast.Checked;};brightness.Enabled=useBrightness.Checked;contrast.Enabled=useContrast.Checked;SetArea();
   devices.SelectedIndexChanged+=delegate{if(!loading)LoadSources();};refresh.Click+=delegate{LoadDevices();};save.Click+=delegate{SaveProfile();};Shown+=delegate{LoadDevices();};
  }
  void SetArea(){if(area.SelectedIndex==1){width.Value=210;height.Value=297;}else if(area.SelectedIndex==2){width.Value=215.9m;height.Value=279.4m;}width.Enabled=height.Enabled=area.SelectedIndex==3;}
  void LoadDevices(){try{string desired=(devices.SelectedItem as ScannerDeviceChoice)==null?prior.DeviceId:((ScannerDeviceChoice)devices.SelectedItem).Id;List<ScannerDeviceChoice> list=ScannerProgress.Run<List<ScannerDeviceChoice>>(this,"Finding connected scanners…",ProfileScanner.Devices);loading=true;try{devices.Items.Clear();int selected=-1;foreach(ScannerDeviceChoice choice in list){int i=devices.Items.Add(choice);if(String.Equals(choice.Id,desired,StringComparison.OrdinalIgnoreCase))selected=i;}if(selected<0&&list.Count==1&&String.IsNullOrEmpty(desired))selected=0;devices.SelectedIndex=selected;}finally{loading=false;}LoadSources();if(list.Count==0)MessageBox.Show(this,"No WIA scanners are available. Check the scanner and driver.","Scanner settings");}catch(Exception e){MessageBox.Show(this,e.Message,"Scanner settings");}}
  void LoadSources(){sources.Items.Clear();ScannerDeviceChoice choice=devices.SelectedItem as ScannerDeviceChoice;if(choice==null)return;try{List<ScannerSourceChoice> list=ScannerProgress.Run(this,"Reading scan sources…",delegate{return ProfileScanner.Sources(choice.Id);});int selected=-1;foreach(ScannerSourceChoice source in list){int i=sources.Items.Add(source);if(String.Equals(source.Id,prior.SourceId,StringComparison.OrdinalIgnoreCase))selected=i;}if(selected<0&&list.Count==1)selected=0;sources.SelectedIndex=selected;}catch(Exception e){MessageBox.Show(this,e.Message,"Scanner settings");}}
  void SaveProfile(){try{ScannerDeviceChoice device=devices.SelectedItem as ScannerDeviceChoice;ScannerSourceChoice source=sources.SelectedItem as ScannerSourceChoice;if(device==null||source==null)throw new IOException("Choose a scanner and scan source.");ScannerProfile p=new ScannerProfile{DeviceId=device.Id,DeviceName=device.Name,SourceId=source.Id,SourceName=source.Name,Mode=new[]{1,2,4}[mode.SelectedIndex],Dpi=(int)dpi.Value,Format=(string)format.SelectedItem,SetBrightness=useBrightness.Checked,SetContrast=useContrast.Checked,Brightness=(int)brightness.Value,Contrast=(int)contrast.Value};
   if(area.SelectedIndex!=0){p.Width=ScannerProfileRules.Pixels(width.Value,p.Dpi);p.Height=ScannerProfileRules.Pixels(height.Value,p.Dpi);if(prior.Configured&&area.SelectedIndex==3&&p.Dpi==prior.Dpi&&Math.Abs(width.Value-(decimal)prior.Width*25.4m/prior.Dpi)<0.051m&&Math.Abs(height.Value-(decimal)prior.Height*25.4m/prior.Dpi)<0.051m){p.Width=prior.Width;p.Height=prior.Height;}}
   Result=ScannerProgress.Run(this,"Checking scanner settings…",delegate{return ProfileScanner.ValidateOnDevice(p);});DialogResult=DialogResult.OK;Close();}catch(Exception e){MessageBox.Show(this,e.Message,"Scanner settings",MessageBoxButtons.OK,MessageBoxIcon.Warning);}}
 }
 public partial class MainForm {
  Label savedScannerLabel;
  void AddScannerSetup(FlowLayoutPanel commands){Button setup=Ui.Button("Scanner settings…",delegate{Guard(delegate{ConfigureScanner();});});setup.Name="ScannerSetup";commands.Controls.Add(setup);savedScannerLabel=new Label{Name="SavedScanner",AutoSize=true,Margin=new Padding(5,10,5,0),MaximumSize=new Size(290,0)};commands.Controls.Add(savedScannerLabel);RefreshScannerLabel();}
  void RefreshScannerLabel(){if(savedScannerLabel!=null){ScannerProfile p=s.Config.Acquisition;savedScannerLabel.Text=p!=null&&p.Configured?"Scanner: "+p.DeviceName+" | "+p.Dpi+" DPI | "+p.Format:"Scanner: not configured";}}
  bool ConfigureScanner(){if(!Master)return false;using(ScannerSettingsDialog dlg=new ScannerSettingsDialog(s.Config.Acquisition)){if(dlg.ShowDialog(this)!=DialogResult.OK)return false;ScannerProfile prior=s.Config.Acquisition;s.Config.Acquisition=dlg.Result;try{s.SaveSettings();}catch{s.Config.Acquisition=prior;throw;}RefreshScannerLabel();return true;}}
 }
}
