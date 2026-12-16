using System;
using System.IO;
namespace Axisore.RadRecord {
 internal static class BranchIdentity {
  internal const bool PrescriptionOnly=true;
  internal static string Repository(string applicationRoot){
   string root=Path.GetFullPath(applicationRoot);
   if(!File.Exists(Path.Combine(root,"RXRECORD_BRANCH.txt")))throw new IOException("Extract RxRecord into its own folder. Branch marker is missing.");
   return Path.Combine(root,"rx_repository");
  }
  internal static string Title(Store store){return "Axisore RxRecord 0.1.5 — Prescription Only — "+Branding.Warning;}
 }
}
