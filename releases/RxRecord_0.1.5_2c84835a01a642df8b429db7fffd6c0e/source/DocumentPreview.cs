using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using Microsoft.Win32;

namespace Axisore.RadRecord {
 internal static class DocumentPreview {
  internal static Control Create(string path,int rotation){
   if(String.Equals(Path.GetExtension(path),".pdf",StringComparison.OrdinalIgnoreCase))return new PdfPreviewPane(path,rotation);
   try{return new ImagePreviewPane(path,rotation);}
   catch(Exception){return new Label{Text=Path.GetFileName(path)+"\r\nPreview unavailable. Use Open externally.",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter};}
  }
  // Load an independent bitmap; never retain a lock on the source document.
  internal static Bitmap LoadFrame(string path,int frame,int rotation,out int count){
   using(Image source=Image.FromFile(path)){
    if(source.Width<=0||source.Height<=0||((long)source.Width*source.Height)>80000000)throw new IOException("Image too large for preview on this workstation.");
    Guid[] dimensions=source.FrameDimensionsList;count=1;
    if(dimensions.Length>0){FrameDimension dimension=new FrameDimension(dimensions[0]);count=source.GetFrameCount(dimension);if(frame<0||frame>=count)throw new ArgumentOutOfRangeException("frame");source.SelectActiveFrame(dimension,frame);}
    Bitmap result=new Bitmap(source);try{for(int i=0;i<(rotation%360+360)%360;i+=90)result.RotateFlip(RotateFlipType.Rotate90FlipNone);return result;}catch{result.Dispose();throw;}
   }
  }
 }
 internal sealed class ImagePreviewPane:UserControl {
  readonly string path;readonly int rotation;int page,count;
  readonly PictureBox picture=new PictureBox{Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.FromArgb(235,235,235)};
  readonly FlowLayoutPanel nav=new FlowLayoutPanel{AutoSize=true,WrapContents=true};
  readonly Label label=new Label{AutoSize=true,Margin=new Padding(4,10,4,4)};
  readonly Button prev,next;
  internal ImagePreviewPane(string path,int rotation){this.path=path;this.rotation=rotation;Dock=DockStyle.Fill;
   prev=Ui.Button("Previous image page",delegate{Change(-1);});next=Ui.Button("Next image page",delegate{Change(1);});nav.Controls.Add(prev);nav.Controls.Add(next);nav.Controls.Add(label);Controls.Add(Ui.Stack(0,picture,nav));
   Draw();nav.Visible=count>1; // multi-page TIFF and animated/multi-frame GIF, not multiple attachments
   // Forward native drag/drop events to parent preview surface (daily list installs its handlers on this control).
   picture.AllowDrop=true;picture.DragEnter+=delegate(object sender,DragEventArgs e){OnDragEnter(e);};picture.DragDrop+=delegate(object sender,DragEventArgs e){OnDragDrop(e);};
  }
  void Change(int delta){int original=page;page+=delta;try{Draw();}catch(Exception e){page=original;MessageBox.Show(this,e.Message,"Image preview");}}
  void Draw(){int n;Bitmap image=DocumentPreview.LoadFrame(path,page,rotation,out n);Image old=picture.Image;picture.Image=image;if(old!=null)old.Dispose();count=n;prev.Enabled=page>0;next.Enabled=page+1<count;label.Text="Image page "+(page+1)+" / "+count;}
  protected override void Dispose(bool disposing){if(disposing){Image image=picture.Image;picture.Image=null;if(image!=null)image.Dispose();}base.Dispose(disposing);}
 }
 [StructLayout(LayoutKind.Sequential)] internal struct PreviewRect {internal int Left,Top,Right,Bottom;}
 [ComImport,Guid("8895B1C6-B41F-4C1C-A562-0D564250836F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 internal interface NativePreviewHandler {
  void SetWindow(IntPtr hwnd,ref PreviewRect rect);void SetRect(ref PreviewRect rect);void DoPreview();void Unload();void SetFocus();void QueryFocus(out IntPtr hwnd);[PreserveSig]int TranslateAccelerator(IntPtr message);
 }
 [ComImport,Guid("B824B49D-22AC-4161-AC8A-9916E8FA3F7F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 internal interface NativePreviewStream {void Initialize([MarshalAs(UnmanagedType.Interface)] IStream stream,uint mode);}
 [ComImport,Guid("B7D14566-0509-4CCE-A71F-0A554233BD9B"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 internal interface NativePreviewFile {void Initialize([MarshalAs(UnmanagedType.LPWStr)] string file,uint mode);}
 // Use the locally registered PDF preview provider, not Internet Explorer or a network service.
 // This is conditional capability: a compatible Windows x86 handler must be present.
 internal sealed class PdfPreviewPane:UserControl {
  const string HandlerKey="\\shellex\\{8895b1c6-b41f-4c1c-a562-0d564250836f}";
  [DllImport("shlwapi.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int SHCreateStreamOnFileEx([MarshalAs(UnmanagedType.LPWStr)]string path,uint mode,uint attributes,[MarshalAs(UnmanagedType.Bool)]bool create,IntPtr template,[MarshalAs(UnmanagedType.Interface)]out IStream stream);
  readonly string path;readonly int rotation;object component;IStream input;NativePreviewHandler handler;bool active;
  readonly Panel surface=new Panel{Dock=DockStyle.Fill,BackColor=SystemColors.Window};
  readonly Label status=new Label{AutoSize=true,Padding=new Padding(4)};
  internal PdfPreviewPane(string file,int rotation){path=file;this.rotation=rotation;Dock=DockStyle.Fill;FlowLayoutPanel bar=new FlowLayoutPanel{AutoSize=true,WrapContents=true};bar.Controls.Add(Ui.Button("Open PDF externally",delegate{try{System.Diagnostics.Process.Start(path);}catch(Exception e){MessageBox.Show(this,e.Message,"Open PDF");}}));bar.Controls.Add(status);Controls.Add(Ui.Stack(0,surface,bar));surface.HandleCreated+=delegate{LoadPreview();};surface.HandleDestroyed+=delegate{ReleasePreview();};surface.Resize+=delegate{if(active)try{PreviewRect bounds=BoundsForHandler();handler.SetRect(ref bounds);}catch(COMException){}};}
  PreviewRect BoundsForHandler(){return new PreviewRect{Left=0,Top=0,Right=Math.Max(1,surface.ClientSize.Width),Bottom=Math.Max(1,surface.ClientSize.Height)};}
  static string DefaultValue(string key){using(RegistryKey k=Registry.ClassesRoot.OpenSubKey(key))return k==null?null:Convert.ToString(k.GetValue(null));}
  internal static Guid RegisteredHandler(){string value=DefaultValue(".pdf"+HandlerKey);if(String.IsNullOrEmpty(value)){string prog=DefaultValue(".pdf");if(!String.IsNullOrEmpty(prog))value=DefaultValue(prog+HandlerKey);}if(String.IsNullOrEmpty(value))value=DefaultValue("SystemFileAssociations\\.pdf"+HandlerKey);if(String.IsNullOrEmpty(value))return Guid.Empty;try{return new Guid(value);}catch(FormatException){return Guid.Empty;}}
  void LoadPreview(){
   if(active||IsDisposed)return;
   try{
    Guid clsid=RegisteredHandler();if(clsid==Guid.Empty)throw new IOException("No registered PDF preview handler is available.");
    Type type=Type.GetTypeFromCLSID(clsid,true);component=Activator.CreateInstance(type);handler=component as NativePreviewHandler;if(handler==null)throw new IOException("Installed PDF handler is incompatible with this application.");
    NativePreviewStream streamInit=component as NativePreviewStream;NativePreviewFile fileInit=component as NativePreviewFile;
    if(streamInit!=null){int hr=SHCreateStreamOnFileEx(path,0x40,0,false,IntPtr.Zero,out input);Marshal.ThrowExceptionForHR(hr);streamInit.Initialize(input,0);}
    else if(fileInit!=null)fileInit.Initialize(path,0);else throw new IOException("PDF handler does not support file or stream preview.");
    PreviewRect bounds=BoundsForHandler();handler.SetWindow(surface.Handle,ref bounds);handler.DoPreview();active=true;
    status.Text=rotation%360==0?"PDF preview (installed Windows handler)":"PDF preview: use the viewer's rotation controls.";
   }catch(Exception e){ReleasePreview();status.Text="Embedded PDF preview unavailable.";surface.Controls.Add(new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter,Text="PDF preview unavailable.\r\n"+e.Message+"\r\nUse Open PDF externally."});}
  }
  void ReleasePreview(){active=false;if(handler!=null){try{handler.Unload();}catch{}handler=null;}if(component!=null){if(Marshal.IsComObject(component))Marshal.ReleaseComObject(component);component=null;}if(input!=null){if(Marshal.IsComObject(input))Marshal.ReleaseComObject(input);input=null;}}
  protected override void Dispose(bool disposing){if(disposing)ReleasePreview();base.Dispose(disposing);}
 }
}
