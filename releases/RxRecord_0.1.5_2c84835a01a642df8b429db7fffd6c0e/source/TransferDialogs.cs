using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
namespace Axisore.RadRecord {
 public static class TransferDialogs {
  static string Describe(Record r){return "Name: "+r.Name+"\r\nRegistration no.: "+r.Registration+"\r\nAge / gender: "+r.Age+" / "+r.Gender+"\r\nExamination: "+r.ExamType+"\r\nDate: "+r.ExamDate+"\r\nLMP: "+r.Lmp+"\r\nReferring doctor: "+r.ReferringDoctor+"\r\nRadiologist / sonologist: "+r.Radiologist+"\r\nComments: "+r.Comments;}
  public static string Match(IWin32Window owner,Store s,Record incoming){
   using(Form f=new Form{Text="Identify incoming patient",Width=660,Height=460,MinimumSize=new Size(540,420),StartPosition=FormStartPosition.CenterParent,Font=new Font("Segoe UI",9)}){
    string result=null;
    TextBox details=new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Text=Describe(incoming),Dock=DockStyle.Fill};
    FlowLayoutPanel actions=new FlowLayoutPanel{AutoSize=true,WrapContents=true,FlowDirection=FlowDirection.LeftToRight,Padding=new Padding(6)};
    Action<string> finish=delegate(string value){result=value;f.DialogResult=DialogResult.OK;};
    actions.Controls.Add(Ui.Button("New patient",delegate{finish(incoming.Id);}));
    actions.Controls.Add(Ui.Button("Match existing examination",delegate{Record r=Ui.Pick(s.Current.Values,"Match existing examination");if(r!=null)finish(r.Id);}));
    actions.Controls.Add(Ui.Button("New examination for existing patient",delegate{Record r=Ui.Pick(s.Current.Values,"Select existing patient (any previous examination)");if(r!=null)finish("patient:"+r.Id);}));
    Button skip=Ui.Button("Skip for now",delegate{f.DialogResult=DialogResult.Cancel;});actions.Controls.Add(skip);f.CancelButton=skip;
    f.Controls.Add(Ui.Stack(1,new Label{Text="Choose how to register this incoming examination. No records are combined until you confirm.",AutoSize=true,Padding=new Padding(8)},details,actions));
    return f.ShowDialog(owner)==DialogResult.OK?result:null;
   }
  }
  public static string Resolve(IWin32Window owner,Record r,string field,string existing,string incoming){
   using(Form f=new Form{Text="Confirm "+field,Width=650,Height=510,MinimumSize=new Size(540,440),StartPosition=FormStartPosition.CenterParent,Font=new Font("Segoe UI",9)}){
    string result=null;Action<string> finish=delegate(string value){result=value;f.DialogResult=DialogResult.OK;};
    TableLayoutPanel table=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=4,Padding=new Padding(8)};table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
    table.RowStyles.Add(new RowStyle(SizeType.AutoSize));table.RowStyles.Add(new RowStyle(SizeType.Percent,50));table.RowStyles.Add(new RowStyle(SizeType.AutoSize));table.RowStyles.Add(new RowStyle(SizeType.Percent,50));
    table.Controls.Add(new Label{Text="Existing value",AutoSize=true},0,0);table.Controls.Add(new Label{Text="Incoming value",AutoSize=true},1,0);
    table.Controls.Add(new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill,Text=existing??""},0,1);
    table.Controls.Add(new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill,Text=incoming??""},1,1);
    Label editLabel=new Label{Text="Corrected value (editable)",AutoSize=true};table.Controls.Add(editLabel,0,2);table.SetColumnSpan(editLabel,2);
    string initial=field=="Comments"?String.Join("\r\n",new[]{existing,incoming}.Where(x=>!String.IsNullOrEmpty(x)).Distinct().ToArray()):incoming;
    TextBox edited=new TextBox{Multiline=field=="Comments",ScrollBars=field=="Comments"?ScrollBars.Vertical:ScrollBars.None,Dock=DockStyle.Fill,Text=initial??""};table.Controls.Add(edited,0,3);table.SetColumnSpan(edited,2);
    FlowLayoutPanel actions=new FlowLayoutPanel{AutoSize=true,WrapContents=true,Padding=new Padding(6)};
    actions.Controls.Add(Ui.Button("Keep existing",delegate{finish("Keep existing");}));actions.Controls.Add(Ui.Button("Use incoming",delegate{finish("Use incoming");}));actions.Controls.Add(Ui.Button("Use corrected value",delegate{if(field=="Examination date"){DateTime date;if(!DateTime.TryParse(edited.Text,out date)){MessageBox.Show(f,"Enter a valid examination date.");return;}finish("Value:"+date.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture));}else finish("Value:"+edited.Text);}));
    Button skip=Ui.Button("Skip examination",delegate{f.DialogResult=DialogResult.Cancel;});actions.Controls.Add(skip);f.CancelButton=skip;
    f.Controls.Add(Ui.Stack(1,new Label{Text=(r.Name??"")+" | "+(r.Registration??"")+" | "+(r.ExamType??""),AutoSize=true,Padding=new Padding(8)},table,actions));
    return f.ShowDialog(owner)==DialogResult.OK?result:"Skip";
   }
  }
 }
}
