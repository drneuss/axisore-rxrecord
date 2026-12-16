AXISORE RxRecord 0.1.0 — Experimental - Not for Clinical Use
Independent prescription-only branch of RadRecord 0.1.23.

1. Extract the enclosing folder into a NEW, short writable path, e.g. C:\RxRecord.
2. Run RxRecord_Build.bat. An installed .NET 4.x or 3.5 C# compiler is required. The known Windows 7 RTM test environment used .NET 4.0. No installer downloads or system changes are made.
3. After a successful build and regression checks, run the generated RxRecord_Launch_<id>.bat in the root folder. Previous binaries and launchers are kept on repeat builds.

This is not a RadRecord update. Do not extract over RadRecord. Data is stored separately under rx_repository; no automatic transfer or sharing of data, settings, or processed-scan markers. If monitoring the same folder from both applications, each may offer the same scan independently. Avoid simultaneous use of the same WIA scanner.

Default interface: today's accepted prescriptions, preview, scan now, monitor on/off, folder selection, earlier-scans option (off), import and drag/drop. Optional checkbox starts unchecked; enables search, earlier dates, patient details, additional pages and save copies. No full-workspace selector, examination registration, format printing, reports, DICOM, billing, or master/satellite transfer interface. The inherited printer selector displays and saves the printer preference but there is no print command in this prescription-only branch. The full clinical source modules remain in the source package/binary for shared-code continuity; the standalone startup does not construct the full workspace. This is not a security isolation boundary.

Image previews: JPG/JPEG, PNG, BMP, TIFF, GIF; PDF preview requires a compatible installed x86 Windows preview handler. External opening is available if embedded rendering is unavailable. Actual WIA scan requires a WIA-compatible driver. Folder polling cannot detect files removed between polls. The ordinary branch security limitations apply; no S1 mitigations added. To back up, close RxRecord and copy its entire folder to a new destination, preserving all files; restore by opening the copied launcher. No dedicated backup UI or migration in this branch.

No clinical deployment. See docs/ACCEPTANCE.txt for verification limits.
