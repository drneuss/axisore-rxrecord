using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
[assembly: AssemblyTitle("Axisore RxRecord - Experimental - Not for Clinical Use")]
[assembly: AssemblyProduct("Axisore RxRecord - Experimental - Not for Clinical Use")]
[assembly: AssemblyCompany("Axisore Precision Solutions")]
[assembly: AssemblyVersion("0.1.5.0")]
[assembly: AssemblyFileVersion("0.1.5.0")]
namespace Axisore.RadRecord {
 internal static class Branding {
  internal const string Warning = "Experimental - Not for Clinical Use";
  internal static Icon ApplicationIcon() {
   try { return Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
   catch { return null; }
  }
  internal static void ShowStartup() {
   using(Form splash = new Form())
   using(System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer()) {
    splash.Text = "AXISORE PRECISION SOLUTIONS - " + Warning;
    splash.StartPosition = FormStartPosition.CenterScreen;
    splash.FormBorderStyle = FormBorderStyle.None;
    splash.ShowInTaskbar = false;
    splash.BackColor = Color.White;
    Rectangle work = Screen.PrimaryScreen.WorkingArea;
    int width = Math.Min(720, Math.Min(work.Width - 32, (work.Height - 32) * 4 / 3));
    width = Math.Max(120, width);
    splash.ClientSize = new Size(width, width * 3 / 4);
    using(Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Axisore.RadRecord.Splash")) {
     if(stream != null) {
      using(Image source = Image.FromStream(stream))
      using(Bitmap art = new Bitmap(source)) {
       using(PictureBox view = new PictureBox()) {
        view.Dock = DockStyle.Fill; view.SizeMode = PictureBoxSizeMode.Zoom;
        view.Image = art; view.AccessibleName = "AXISORE PRECISION SOLUTIONS. Axisore RxRecord. " + Warning;
        splash.Controls.Add(view);
        view.Click += delegate { splash.Close(); };
        timer.Interval = 1400; timer.Tick += delegate { timer.Stop(); splash.Close(); };
        splash.Shown += delegate { timer.Start(); };
        splash.ShowDialog();
        timer.Stop(); view.Image = null;
       }
      }
     } else {
      // Non-production test executables can omit embedded artwork.
      using(Label label = new Label()) {
       label.Dock = DockStyle.Fill; label.TextAlign = ContentAlignment.MiddleCenter;
       label.Text = "AXISORE PRECISION SOLUTIONS\r\nAxisore RxRecord\r\n" + Warning;
       splash.Controls.Add(label);
       timer.Interval = 1400; timer.Tick += delegate { timer.Stop(); splash.Close(); };
       splash.Shown += delegate { timer.Start(); }; splash.ShowDialog(); timer.Stop();
      }
     }
    }
   }
  }
 }
}
