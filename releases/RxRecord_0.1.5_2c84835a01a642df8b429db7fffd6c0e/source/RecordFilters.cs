using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
namespace Axisore.RadRecord {
 public static class RecordFilter {
  static bool Has(string value,string query){return String.IsNullOrEmpty(query)||(value??"").IndexOf(query.Trim(),StringComparison.OrdinalIgnoreCase)>=0;}
  public static bool Matches(Record r,string name,string reg,string exam,string age,string gender,DateTime? from,DateTime? to){
   if(!Has(r.Name,name)||!Has(r.Registration,reg)||!Has(r.ExamType,exam)||!Has(r.Age,age)||!(String.IsNullOrEmpty(gender)||String.Equals((r.Gender??"").Trim(),gender.Trim(),StringComparison.OrdinalIgnoreCase)))return false;
   if(!from.HasValue&&!to.HasValue)return true;
   DateTime date;if(!DateTime.TryParseExact(r.ExamDate??"","yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out date))return false;
   return (!from.HasValue||date.Date>=from.Value.Date)&&(!to.HasValue||date.Date<=to.Value.Date);
  }
 }
 public partial class MainForm {
  readonly TextBox nameFilter=new TextBox(),registrationFilter=new TextBox(),examFilter=new TextBox(),ageFilter=new TextBox();
  readonly TextBox referringFilter=new TextBox();
  readonly ComboBox radiologistFilter=new ComboBox();
  readonly ComboBox genderFilter=new ComboBox();
  readonly DateTimePicker dateFrom=new DateTimePicker(),dateTo=new DateTimePicker();
  bool changingFilters;
  readonly System.Windows.Forms.Timer filterDelay=new System.Windows.Forms.Timer{Interval=200};
  bool InvalidDateRange{get{return dateFrom.Checked&&dateTo.Checked&&dateFrom.Value.Date>dateTo.Value.Date;}}
  FlowLayoutPanel FilterStrip(string name){return new FlowLayoutPanel{Name=name,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,WrapContents=true,Padding=new Padding(5,0,5,0)};}
  void AddFilterText(FlowLayoutPanel panel,string caption,TextBox control,string key,int width){panel.Controls.Add(new Label{Text=caption,AutoSize=true,Margin=new Padding(4,8,2,0)});control.Name=key;control.Width=width;control.Margin=new Padding(2,4,6,3);panel.Controls.Add(control);control.TextChanged+=delegate{ScheduleFilter();};}
  Control BuildPatientFilters(){FlowLayoutPanel p=FilterStrip("PatientFilters");AddFilterText(p,"Name:",nameFilter,"FilterName",125);AddFilterText(p,"Reg. no.:",registrationFilter,"FilterRegistration",85);AddFilterText(p,"USG type:",examFilter,"FilterExamType",115);AddFilterText(p,"Age:",ageFilter,"FilterAge",45);p.Controls.Add(new Label{Text="Gender:",AutoSize=true,Margin=new Padding(4,8,2,0)});genderFilter.Name="FilterGender";genderFilter.Width=85;genderFilter.Margin=new Padding(2,4,6,3);genderFilter.DropDownStyle=ComboBoxStyle.DropDownList;genderFilter.Items.AddRange(new object[]{"All","Male","Female","Other"});genderFilter.SelectedIndex=0;p.Controls.Add(genderFilter);genderFilter.SelectedIndexChanged+=delegate{FilterChanged();};return p;}
  void AddDate(FlowLayoutPanel p,string caption,DateTimePicker picker,string key){p.Controls.Add(new Label{Text=caption,AutoSize=true,Margin=new Padding(4,9,2,0)});picker.Name=key;picker.Format=DateTimePickerFormat.Custom;picker.CustomFormat="dd MMM yyyy";picker.Width=155;picker.ShowCheckBox=true;picker.Value=DateTime.Today;picker.Checked=false;picker.Margin=new Padding(2,5,6,3);p.Controls.Add(picker);picker.ValueChanged+=delegate{FilterChanged();};picker.CloseUp+=delegate{FilterChanged();};}
  Control BuildDateFilters(){FlowLayoutPanel p=FilterStrip("DateFilters");AddDate(p,"Exam from:",dateFrom,"FilterDateFrom");AddDate(p,"To:",dateTo,"FilterDateTo");Button today=Ui.Button("Today",delegate{SetDates(DateTime.Today,DateTime.Today);});today.Name="FilterToday";p.Controls.Add(today);Button clear=Ui.Button("Clear filters",delegate{changingFilters=true;try{search.Clear();filter.SelectedIndex=0;nameFilter.Clear();registrationFilter.Clear();examFilter.Clear();ageFilter.Clear();referringFilter.Text="";radiologistFilter.Text="";genderFilter.SelectedIndex=0;dateFrom.Checked=false;dateTo.Checked=false;}finally{changingFilters=false;}FilterChanged();});clear.Name="ClearFilters";p.Controls.Add(clear);p.Controls.Add(new Label{Text="Tick a date to apply it.",AutoSize=true,Margin=new Padding(4,10,2,0)});return p;}
  void AddDoctorFilter(FlowLayoutPanel p,string caption,ComboBox box,string name){p.Controls.Add(new Label{Text=caption,AutoSize=true,Margin=new Padding(4,8,2,0)});box.Name=name;box.Width=180;box.DropDownWidth=260;box.DropDownStyle=ComboBoxStyle.DropDown;box.AutoCompleteMode=AutoCompleteMode.Suggest;box.AutoCompleteSource=AutoCompleteSource.ListItems;box.Margin=new Padding(2,4,6,3);p.Controls.Add(box);box.TextChanged+=delegate{ScheduleFilter();};}
  Control BuildDoctorFilters(){FlowLayoutPanel p=FilterStrip("DoctorFilters");AddFilterText(p,"Referring doctor:",referringFilter,"FilterReferringDoctor",180);AddDoctorFilter(p,"Radiologist / sonologist:",radiologistFilter,"FilterRadiologist");RefreshDoctorFilters();return p;}
  void RefreshDoctorFilters(){bool prior=changingFilters;changingFilters=true;try{ClinicianDirectory.Fill(radiologistFilter,s.Config,radiologistFilter.Text);}finally{changingFilters=prior;}}
  void ManageDoctors(){using(ClinicianManager f=new ClinicianManager(s)){f.ShowDialog(this);}RefreshDoctorFilters();}
  void SetDates(DateTime from,DateTime to){changingFilters=true;try{if(filter.SelectedIndex==1)filter.SelectedIndex=0;dateFrom.Value=from;dateTo.Value=to;dateFrom.Checked=true;dateTo.Checked=true;}finally{changingFilters=false;}FilterChanged();}
  void ScheduleFilter(){if(changingFilters)return;filterDelay.Stop();filterDelay.Start();}
  void FilterChanged(){if(changingFilters)return;filterDelay.Stop();page=0;Reload();}
  IEnumerable<Record> ApplyRecordFilters(IEnumerable<Record> source){if(InvalidDateRange)return Enumerable.Empty<Record>();DateTime? from=dateFrom.Checked?(DateTime?)dateFrom.Value.Date:null;DateTime? to=dateTo.Checked?(DateTime?)dateTo.Value.Date:null;string name=nameFilter.Text.Trim(),reg=registrationFilter.Text.Trim(),exam=examFilter.Text.Trim(),age=ageFilter.Text.Trim(),gender=genderFilter.SelectedIndex<=0?"":genderFilter.Text;return source.Where(r=>RecordFilter.Matches(r,name,reg,exam,age,gender,from,to)&&(r.ReferringDoctor??"").IndexOf(referringFilter.Text.Trim(),StringComparison.OrdinalIgnoreCase)>=0&&(r.Radiologist??"").IndexOf(radiologistFilter.Text.Trim(),StringComparison.OrdinalIgnoreCase)>=0);}
 }
}
