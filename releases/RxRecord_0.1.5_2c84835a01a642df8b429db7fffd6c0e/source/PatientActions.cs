using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.ComponentModel;

namespace Axisore.RadRecord {
 // Patient-row command surface. Calls the same workflow handlers as the toolbar.
 public partial class MainForm {
  ContextMenuStrip patientMenu;
  bool blockPatientMenu;
  bool PatientMenuOpen { get { return patientMenu!=null && patientMenu.Visible; } }
  ToolStripMenuItem rowEdit,rowNewExam,rowPrint,rowPreview,rowDirect,rowExport,rowFiles,rowFolder,rowMerge,rowHistory,rowCsv,rowView;

  void InstallPatientActions(){
   patientMenu=new ContextMenuStrip(); patientMenu.Name="PatientActionsMenu";
   rowEdit=Item("Edit patient / examination",Edit);
   rowNewExam=Item("New examination for this patient",delegate{Record r=Active();if(r!=null)Register(r,false,null,0);});
   rowPrint=Item("Print format (saved mode)",Print);
   rowPreview=Item("Print preview",delegate{PrintRecords(Selection(),false);});
   rowDirect=Item("Print directly",delegate{PrintRecords(Selection(),true);});
   rowExport=Item("Export selected records (archive)",Export);
   patientMenu.Items.AddRange(new ToolStripItem[]{rowEdit,rowNewExam,new ToolStripSeparator(),rowPrint,rowPreview,rowDirect});
   if(Master){
    rowFiles=Item("Attach files…",delegate{AddToRecord(Active(),false);});
    rowFolder=Item("Attach folder / DICOM…",delegate{AddToRecord(Active(),true);});
    rowView=new ToolStripMenuItem("View attachments");
    foreach(string cat in new[]{"Prescription","Report","DICOM","Extra","Format"}){string category=cat;ToolStripMenuItem item=Item(cat=="Extra"?"Extra documents":cat,delegate{ViewCategory(category);});item.Tag=cat;rowView.DropDownItems.Add(item);}
    patientMenu.Items.AddRange(new ToolStripItem[]{new ToolStripSeparator(),rowFiles,rowFolder,rowView});
    patientMenu.Items.Add(Item("Add prescription…",delegate{AddCategory(Active(),"Prescription",false);}));
    patientMenu.Items.Add(Item("Add report…",delegate{AddCategory(Active(),"Report",false);}));
    ToolStripMenuItem dicom=new ToolStripMenuItem("Add DICOM");dicom.DropDownItems.Add(Item("Files…",delegate{AddCategory(Active(),"DICOM",false);}));dicom.DropDownItems.Add(Item("Folder…",delegate{AddCategory(Active(),"DICOM",true);}));patientMenu.Items.Add(dicom);
    patientMenu.Items.Add(Item("Add extra documents…",delegate{AddCategory(Active(),"Extra",false);}));
   }
   patientMenu.Items.Add(new ToolStripSeparator());patientMenu.Items.Add(rowExport);
   if(Master){
    rowCsv=Item("Export selected table (CSV)",Csv);
    rowMerge=Item("Merge selected entries…",Merge);
    rowHistory=Item("View record history",History);
    patientMenu.Items.AddRange(new ToolStripItem[]{rowCsv,rowMerge,rowHistory});
   }
   grid.MouseDown+=delegate(object sender,MouseEventArgs e){
    if(e.Button!=MouseButtons.Right)return;
    int row=grid.HitTest(e.X,e.Y).RowIndex;
    blockPatientMenu=row<0;
    if(row>=0)SelectPatientForContext(row);
   };
   grid.KeyDown+=delegate(object sender,KeyEventArgs e){if(e.KeyCode==Keys.Apps||(e.Shift&&e.KeyCode==Keys.F10)){blockPatientMenu=false;if(grid.CurrentRow!=null&&grid.CurrentRow.Tag is string)SelectPatientForContext(grid.CurrentRow.Index);}};
   patientMenu.Opening+=delegate(object sender,CancelEventArgs e){
    Record r=Active();int n=Selection().Count;
    e.Cancel=blockPatientMenu||busy||PrintingInProgress||r==null||n==0;blockPatientMenu=false;
    if(e.Cancel)return;
    rowEdit.Enabled=true;rowNewExam.Enabled=true;
    rowPrint.Text="Print format ("+(s.Config.Printing.Direct?"direct":"preview")+")";
    rowExport.Text="Export selected records (archive) — "+n;
    if(rowMerge!=null)rowMerge.Enabled=n>=2;
    if(rowView!=null){foreach(ToolStripItem item in rowView.DropDownItems)item.Enabled=r.Attachments.Any(a=>a.Category==(string)item.Tag);rowView.Enabled=r.Attachments.Count>0;}
   };
   grid.ContextMenuStrip=patientMenu;
  }
  void ViewCategory(string category){
   if(!Master)return;TabControl tabs=Controls.Find("RecordTabs",true).FirstOrDefault() as TabControl;if(tabs!=null)tabs.SelectedIndex=0;
   foreach(ListViewItem item in docs.Items)item.Selected=false;foreach(ListViewItem item in docs.Items){Attachment a=item.Tag as Attachment;if(a!=null&&a.Category==category){item.Selected=true;item.Focused=true;item.EnsureVisible();docs.Focus();break;}}
  }
  // Right-clicking an unselected row targets only that row. A right-click on
  // a selected row keeps the entire bulk selection, including other pages.
  internal void SelectPatientForContext(int index){
   if(index<0||index>=grid.Rows.Count)return;
   DataGridViewRow target=grid.Rows[index];string id=target.Tag as string;
   if(id==null||!s.Current.ContainsKey(id))return;
   HashSet<string> keep=new HashSet<string>(selected);
   if(!target.Selected){keep.Clear();keep.Add(id);}else keep.Add(id);
   refresh=true;
   try{
    DataGridViewCell focus=target.Cells.Cast<DataGridViewCell>().FirstOrDefault(c=>c.Visible);
    if(focus!=null)grid.CurrentCell=focus;
    selected.Clear();foreach(string k in keep)selected.Add(k);
    foreach(DataGridViewRow row in grid.Rows)row.Selected=selected.Contains((string)row.Tag);
   }finally{refresh=false;}
   ShowRecord();Status();
  }
 }
}
