using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
namespace Axisore.RadRecord {
 public static class WordPreview {
  [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
  [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
  [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr window,int command);
  [DllImport("user32.dll")] static extern bool FlashWindow(IntPtr window,bool invert);
  static object Call(object o,string n,params object[] a){return o.GetType().InvokeMember(n,BindingFlags.InvokeMethod|BindingFlags.OptionalParamBinding,null,o,a);}
  static object Get(object o,string n){return o.GetType().InvokeMember(n,BindingFlags.GetProperty,null,o,null);}
  static void Set(object o,string n,object v){o.GetType().InvokeMember(n,BindingFlags.SetProperty,null,o,new object[]{v});}
  static void Release(object o){if(o!=null&&Marshal.IsComObject(o))Marshal.ReleaseComObject(o);}
  public static void Open(string path){Open(path,null);}
  public static void Open(string path,string printer){
   Type type=Type.GetTypeFromProgID("Word.Application");if(type==null)throw new IOException("Microsoft Word is not installed. The generated format has been saved.");
   object app=null,docs=null,doc=null,window=null,basic=null;bool opened=false;
   try{
    app=Activator.CreateInstance(type);Set(app,"AutomationSecurity",3);
    if(!String.IsNullOrEmpty(printer)){basic=Get(app,"WordBasic");basic.GetType().InvokeMember("FilePrintSetup",BindingFlags.InvokeMethod|BindingFlags.OptionalParamBinding,null,basic,new object[]{printer,1},null,null,new string[]{"Printer","DoNotSetAsSysDefault"});string actual=Convert.ToString(Get(app,"ActivePrinter"));if(!String.Equals(actual,printer,StringComparison.OrdinalIgnoreCase)&&!actual.StartsWith(printer+" on ",StringComparison.OrdinalIgnoreCase))throw new IOException("Word did not select the requested printer: "+printer);}
    docs=Get(app,"Documents");doc=Call(docs,"Open",path,false,true);Set(app,"Visible",true);Call(doc,"Activate");Call(doc,"PrintPreview");opened=true;
    // Word version differences and Windows foreground restrictions are normal. Request foreground without stealing another application's input.
    try{Call(app,"Activate");}catch(COMException){}catch(TargetInvocationException){}catch(MissingMethodException){}
    IntPtr hwnd=IntPtr.Zero;try{window=Get(app,"ActiveWindow");hwnd=new IntPtr(Convert.ToInt64(Get(window,"Hwnd")));}catch{try{hwnd=new IntPtr(Convert.ToInt64(Get(app,"Hwnd")));}catch{}}
    if(hwnd!=IntPtr.Zero){if(IsIconic(hwnd))ShowWindowAsync(hwnd,9);if(!SetForegroundWindow(hwnd))FlashWindow(hwnd,true);}
   }finally{
    if(!opened){try{if(doc!=null)Call(doc,"Close",0);}catch{}try{if(app!=null)Call(app,"Quit",0);}catch{}}
    // The visible Word session remains open for the operator, and Word owns its window lifecycle.
    Release(window);Release(doc);Release(docs);Release(basic);Release(app);
   }
  }
 }
}
