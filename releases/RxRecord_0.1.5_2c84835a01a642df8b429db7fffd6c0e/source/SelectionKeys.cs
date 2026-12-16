using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
namespace Axisore.RadRecord {
 public static class ListShortcuts {
  public static string RowsText(ListView list){return String.Join("\r\n",list.SelectedItems.Cast<ListViewItem>().Select(i=>String.Join("\t",i.SubItems.Cast<ListViewItem.ListViewSubItem>().Select(x=>x.Text).ToArray())).ToArray());}
  public static void Copy(string text){if(!String.IsNullOrEmpty(text))Clipboard.SetText(text);}
  public static void Install(ListView list){list.KeyDown+=delegate(object sender,KeyEventArgs e){if(!e.Control||e.Alt)return;if(e.KeyCode==Keys.A&&list.MultiSelect){e.SuppressKeyPress=true;list.BeginUpdate();try{foreach(ListViewItem i in list.Items)i.Selected=true;}finally{list.EndUpdate();}}else if(e.KeyCode==Keys.C){e.SuppressKeyPress=true;try{Copy(RowsText(list));}catch(Exception ex){MessageBox.Show(ex.Message,"Copy selection");}}};}
 }
 public sealed class PatientGridControl:DataGridView {public Action SelectAllRecords,CopyRecords;protected override bool ProcessCmdKey(ref Message msg,Keys keyData){if(keyData==(Keys.Control|Keys.A)&&SelectAllRecords!=null){SelectAllRecords();return true;}if(keyData==(Keys.Control|Keys.C)&&CopyRecords!=null){CopyRecords();return true;}return base.ProcessCmdKey(ref msg,keyData);}}
 public partial class MainForm {
  void SelectAllFiltered(){if(filterDelay.Enabled){page=0;Reload();}selected.Clear();foreach(Record r in filtered)selected.Add(r.Id);refresh=true;try{foreach(DataGridViewRow row in grid.Rows)row.Selected=selected.Contains((string)row.Tag);}finally{refresh=false;}Status();ShowRecord();}
  void InstallSelectionKeys(){PatientGridControl g=(PatientGridControl)grid;g.SelectAllRecords=delegate{Guard(SelectAllFiltered);};g.CopyRecords=delegate{Guard(delegate{List<DataGridViewColumn> cols=grid.Columns.Cast<DataGridViewColumn>().Where(c=>c.Visible).OrderBy(c=>c.DisplayIndex).ToList();IEnumerable<Record> rows=filtered.Where(r=>selected.Contains(r.Id));List<string> lines=new List<string>{String.Join("\t",cols.Select(c=>c.HeaderText).ToArray())};foreach(Record r in rows)lines.Add(String.Join("\t",cols.Select(c=>Val(r,c.Name)??"").ToArray()));if(lines.Count>1)ListShortcuts.Copy(String.Join("\r\n",lines.ToArray()));});};}
 }
}
