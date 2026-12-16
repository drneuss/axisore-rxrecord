using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace Axisore.RadRecord {
 // UI help only. No clinical or record state is changed by this component.
 internal static class InterfaceTips {
  static bool enabled=true;
  static readonly Dictionary<Form,ToolTip> active=new Dictionary<Form,ToolTip>();
  static readonly Dictionary<string,string> byName=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){
   {"RxOptionalDetails","Enable optional patient details, search, additional pages and saving copies. No details are required to accept a prescription."},
   {"RxDate","Tick to view prescriptions accepted on another date. Untick for today."},
   {"RxSearch","Filter the selected day by patient, registration number or filename."},
   {"DailyPrescriptions","Ctrl-click or Shift-click to select multiple prescriptions. Ctrl+A selects all displayed rows, Ctrl+C copies their text. Right-click for export options."},
   {"RxSelectAll","Select all prescriptions currently displayed, including those below the visible area."},
   {"RxClearSelection","Clear all selected prescription rows."},
   {"RxExportZip","Save all pages of selected prescriptions in one 7z archive, with an index."},
   {"RxExportFiles","Save all pages of selected prescriptions in an organised destination folder."},
   {"WorkspaceMode","Switch between the complete application and prescription intake only."},
   {"ScanMonitoringEnabled","Turn folder monitoring on or off without forgetting the selected folder. Manual scanning remains available."},
   {"ScanNow","Scan directly using your saved scanner settings. Configure once using Scanner settings."},
   {"ScannerSetup","Choose the scanner, scan source, resolution, colour, area and output format. Save once; normal scanning reuses these settings."},
   {"SavedScanner","Shows the saved scanner, resolution and output format; independent of the printer."},
   {"CurrentPrinter","Displays the selected printer. Choose another installed printer; Windows defaults are not changed."},
   {"EarlierScans","Also suggest unprocessed scans that were already in the folder when monitoring started."},
   {"ImportPrescription","Manually choose prescription images or PDFs, even if they arrived before startup."},
   {"GeneralSearch","Search patient details, examination types and doctor names."},
   {"StatusFilter","Show all records or only records with the selected status."},
   {"FilterName","Find patients by all or part of their name."},
   {"FilterRegistration","Find records by all or part of the centre registration number."},
   {"FilterExamType","Filter by examination type."},
   {"FilterAge","Filter by recorded age."},
   {"FilterGender","Limit results to the selected gender."},
   {"FilterDateFrom","Tick to include examinations on or after this date."},
   {"FilterDateTo","Tick to include examinations on or before this date."},
   {"FilterToday","Show today's examinations."},
   {"ClearFilters","Reset all search and filter fields."},
   {"FilterReferringDoctor","Type all or part of the referring doctor's name."},
   {"FilterRadiologist","Select a radiologist / sonologist or type part of a name to search."},
   {"PatientGrid","Right-click an examination for actions. Drop DICOM on a row to target it, or onto empty table space to match automatically. Ctrl+A selects all filtered records."},
   {"DocumentList","Select documents to preview. Ctrl+A selects all documents; right-click for actions."},
   {"FormatList","Select formats to preview, replace, remove or restore."},
   {"FormatSearch","Filter the format catalogue by examination type or filename."},
   {"AuditEntries","Select a historical event to read its details and available documents."},
   {"AuditSearch","Search patient names, actions and recorded changes."},
   {"AuditFrom","Tick to set the earliest audit date."},
   {"AuditTo","Tick to set the latest audit date."},
   {"ClinicianList","Select a saved name to edit or remove it."},
   {"Print:Printer","Choose the printer used for format printing."},
   {"Print:Copies","Set the number of copies per format."},
   {"Print:Patient header (pt)","Adjust the printed patient header font size."},
   {"PageSize","Number of examination rows displayed per page."},
   {"Entry:Patient name","Enter the patient's name as recorded by the centre."},
   {"Entry:Registration no.","Enter the centre's registration number, or leave blank for automatic generation."},
   {"Entry:Age","Enter age as recorded for this examination."},
   {"Entry:Gender","Select gender if known."},
   {"Entry:LMP","Enter the last menstrual period, when applicable."},
   {"Entry:Exam date","Select the actual examination date."},
   {"EntryReferringDoctor","Type the referring doctor's name."},
   {"EntryRadiologistSonologist","Choose a saved name or type an unlisted radiologist / sonologist."},
   {"ManageRadiologists","Add, edit or remove names in the radiologist / sonologist list."},
   {"Entry:Comments","Enter any additional comments for the examination."},
   {"Entry:USG type(s)","Tick one or more examination types."}
  };
  static readonly Dictionary<string,string> byCaption=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){
   {"New Patient","Register a new patient or examination."},
   {"Existing Patient","Find an existing patient and register another examination."},
   {"REJECT","Do not accept this scan as a prescription. The original scan is retained."},
   {"Rotate left","Rotate the preview 90 degrees anticlockwise."},
   {"Rotate right","Rotate the preview 90 degrees clockwise."},
   {"ENTER","Save the entered details without printing."},
   {"PRINT FORMAT","Generate the selected examination format(s) using the saved printing mode."},
   {"Print Format (Direct)","Generate and submit the format(s) using saved printer settings."},
   {"Print Format (Preview)","Generate the format(s) and open print preview."},
   {"Print directly","Submit formats using saved printing preferences."},
   {"Print preview","Open the selected formats in print preview."},
   {"Edit patient / examination","Correct details of the selected examination."},
   {"Select filtered","Select every matching examination, including those on other pages."},
   {"Clear selection","Clear selected examination records."},
   {"Previous","Go to the previous page of results."},
   {"Next","Go to the next page of results."},
   {"Full table / documents","Toggle between the full-width patient table and document workspace."},
   {"Add Files","Attach documents or images to the selected examination."},
   {"Add Report","Attach final report files to the selected examination."},
   {"Add prescription…","Attach prescription files to this examination."},
   {"Add report…","Attach final report files to this examination."},
   {"Add DICOM","Attach DICOM files or folders."},
   {"Import DICOM","Match DICOM files and patient folders against existing examinations."},
   {"Import DICOM files / folders…","Match DICOM files and patient folders against existing examinations."},
   {"Add extra documents…","Attach other supporting documents."},
   {"Export archive","Export the selected examinations into an archive."},
   {"Import archive","Import a RadRecord transfer package."},
   {"Merge Entries","Consolidate selected duplicate patient identities after confirmation."},
   {"View record history","Inspect previous versions and changes to the selected examination."},
   {"Open externally","Open a separate copy in an associated application."},
   {"Save copy","Save a separate copy of the selected document(s)."},
   {"Rotate","Rotate the selected image preview."},
   {"Move up","Move the selected attachment(s) earlier in the document order."},
   {"Move down","Move the selected attachment(s) later in the document order."},
   {"Correct","Correct the patient association or document category."},
   {"Remove from record","Remove the active association while retaining historical files."},
   {"Manage formats…","Import, replace, assign, remove or restore examination formats."},
   {"Manage radiologists / sonologists…","Manage the saved radiologist / sonologist names."},
   {"Printing options…","Configure preview or direct printing and saved print preferences."},
   {"Show tooltips","Turn contextual interface help on or off."},
   {"Import DOCX…","Import ordinary DOCX formats and assign examination types."},
   {"Replace…","Choose a replacement for the selected active format."},
   {"Change USG type…","Change the examination type assigned to the selected format."},
   {"Restore","Restore a previously used format to active use."},
   {"Show previous / removed formats","Include inactive formats in the catalogue."},
   {"Include historical versions","Include previous record versions in the export."},
   {"Select all","Select all displayed entries."},
   {"Copy selected","Copy selected rows to the clipboard."},
   {"Export selected…","Export the selected audit entries."},
   {"Export all shown…","Export all currently displayed audit entries."},
   {"Clear filters","Reset the current search filters."},
   {"Open historical copy","Open a separate copy of a historical document."},
   {"Save copies…","Export selected historical documents."},
   {"Copy whole RadRecord","Create a complete application and data copy."},
   {"Sync existing RadRecord copy","Add new material to an existing application backup."},
   {"Create database backup","Create a backup of the clinical repository and history."},
   {"Append to database backup","Add new and changed material to an existing database backup."},
   {"Restore database backup","Restore a saved database snapshot separately."}
  };
  internal static string Description(string name,string caption){string result;if(!String.IsNullOrEmpty(name)&&byName.TryGetValue(name,out result))return result;if(!String.IsNullOrEmpty(caption)&&byCaption.TryGetValue(caption,out result))return result;return null;}
  internal static void Attach(Form form){if(active.ContainsKey(form))return;ToolTip tip=new ToolTip{InitialDelay=650,ReshowDelay=150,AutoPopDelay=7000,ShowAlways=false,Active=enabled};active.Add(form,tip);form.Disposed+=delegate{active.Remove(form);tip.Dispose();};Apply(form,tip);}
  internal static void SetEnabled(bool value){enabled=value;foreach(KeyValuePair<Form,ToolTip> pair in active){if(!value)pair.Value.Hide(pair.Key);pair.Value.Active=value;Apply(pair.Key,pair.Value);}}
  internal static bool ActiveFor(Form form){ToolTip tip;return active.TryGetValue(form,out tip)&&tip.Active;}
  internal static string TextFor(Form form,Control control){ToolTip tip;return active.TryGetValue(form,out tip)?tip.GetToolTip(control):null;}
  static void Apply(Control control,ToolTip tip){
   // Do not derive descriptions from patient data or other changing text fields.
   string text=control is ButtonBase?control.Text:null;string description=Description(control.Name,text);if(description!=null)tip.SetToolTip(control,description);
   DataGridView grid=control as DataGridView;if(grid!=null)grid.ShowCellToolTips=enabled;
   ListView list=control as ListView;if(list!=null)list.ShowItemToolTips=enabled;
   ToolStrip strip=control as ToolStrip;if(strip!=null)ApplyStrip(strip);
   if(control.ContextMenuStrip!=null)ApplyStrip(control.ContextMenuStrip);
   foreach(Control child in control.Controls)Apply(child,tip);
  }
  static void ApplyStrip(ToolStrip strip){strip.ShowItemToolTips=enabled;foreach(ToolStripItem item in strip.Items){string description=Description(item.Name,item.Text);if(description!=null){item.ToolTipText=description;item.AutoToolTip=true;}ToolStripDropDownItem drop=item as ToolStripDropDownItem;if(drop!=null&&drop.HasDropDownItems)ApplyStrip(drop.DropDown);}}
 }
 public partial class MainForm {
  ToolStripMenuItem CreateTooltipSetting(){ToolStripMenuItem option=new ToolStripMenuItem("Show tooltips"){Checked=s.Config.ShowTooltips};option.Click+=delegate{Guard(delegate{bool old=s.Config.ShowTooltips;s.Config.ShowTooltips=!old;try{s.SaveSettings();}catch{s.Config.ShowTooltips=old;throw;}option.Checked=s.Config.ShowTooltips;InterfaceTips.SetEnabled(s.Config.ShowTooltips);});};return option;}
 }
}
