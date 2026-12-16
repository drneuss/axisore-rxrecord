# RxRecord 0.1.5 cumulative update with non-destructive automatic retirement.
param([string]$TargetRoot = '', [switch]$NoLaunch)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
$payload = Split-Path -Parent $MyInvocation.MyCommand.Path
$version = '0.1.5'
$mutex = $null
$owned = $false
$log = $null
$exitCode = 1
$cleanupWarning = ''
. (Join-Path $payload 'Retirement.ps1')
. (Join-Path $payload 'RetirementSmoke.ps1')
function Note([string]$message) {
    Write-Host $message
    if ($script:log -ne $null) { $script:log.WriteLine($message); $script:log.Flush() }
}
function Copy-Verified([string]$src,[string]$dst) {
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($dst)) | Out-Null
    [IO.File]::Copy($src,$dst,$false)
    $sha = [Security.Cryptography.SHA256]::Create()
    try {
        $a = [IO.File]::OpenRead($src)
        try { $ah = [Convert]::ToBase64String($sha.ComputeHash($a)) } finally { $a.Dispose() }
        $b = [IO.File]::OpenRead($dst)
        try { $bh = [Convert]::ToBase64String($sha.ComputeHash($b)) } finally { $b.Dispose() }
        if ($ah -ne $bh) { throw "Copy verification failed: $dst" }
    } finally { $sha.Dispose() }
}
function Copy-Tree([string]$src,[string]$dst) {
    if (-not [IO.Directory]::Exists($src)) { return }
    [IO.Directory]::CreateDirectory($dst) | Out-Null
    foreach ($f in [IO.Directory]::GetFiles($src)) { Copy-Verified $f ([IO.Path]::Combine($dst,[IO.Path]::GetFileName($f))) }
    foreach ($d in [IO.Directory]::GetDirectories($src)) { Copy-Tree $d ([IO.Path]::Combine($dst,[IO.Path]::GetFileName($d))) }
}
function Write-NewText([string]$path,[string]$text) {
    $stream = [IO.File]::Open($path,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::None)
    try { $bytes = [Text.Encoding]::ASCII.GetBytes($text); $stream.Write($bytes,0,$bytes.Length); $stream.Flush() } finally { $stream.Dispose() }
}
try {
    if ([string]::IsNullOrEmpty($TargetRoot)) {
        $dlg = New-Object Windows.Forms.FolderBrowserDialog
        $dlg.Description = 'Select your EXISTING RxRecord folder (the one containing your current records, settings and RxRecord.exe).'
        $dlg.ShowNewFolderButton = $false
        try {
            if ($dlg.ShowDialog() -ne [Windows.Forms.DialogResult]::OK) { Write-Host 'Cancelled; nothing changed.'; exit 0 }
            $TargetRoot = $dlg.SelectedPath
        } finally { $dlg.Dispose() }
    }
    $root = [IO.Path]::GetFullPath($TargetRoot).TrimEnd([char[]]@('\','/')) + '\'
    if (-not [IO.File]::Exists([IO.Path]::Combine($root,'RXRECORD_BRANCH.txt')) -or -not [IO.Directory]::Exists([IO.Path]::Combine($root,'rx_repository\data\settings'))) { throw 'This is not an initialized RxRecord installation. Select the existing standalone RxRecord folder, not RadRecord or the extracted update.' }
    if (([IO.Directory]::GetFiles($root,'RxRecord*.exe')).Length -eq 0) { throw 'No existing RxRecord executable found in that folder.' }
    # Same mutex as Program.Main in existing builds; no old app may be running.
    $sha = [Security.Cryptography.SHA256]::Create()
    try { $hash = [Convert]::ToBase64String($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes('root'+$root.ToUpperInvariant()))).Replace('/','_').Replace('\','_') } finally { $sha.Dispose() }
    $mutex = New-Object -TypeName System.Threading.Mutex -ArgumentList @($false,('Local\AxisoreRadRecord_'+$hash))
    try { $owned = $mutex.WaitOne(0,$false) } catch [Threading.AbandonedMutexException] { $owned = $true }
    if (-not $owned) { throw 'Close RxRecord completely, then run this updater again.' }
    Retire-Ancestors $root;Retire-Plain $root
    Ensure-StableRunner $root 'RxRecord' $payload $false
    foreach($prior in [IO.Directory]::GetFiles($root,'RxRecord_*.exe')){
        if([IO.Path]::GetFileName($prior) -match '^RxRecord_([0-9]+\.[0-9]+\.[0-9]+)_[0-9a-f]{32}\.exe$'){
            if([version]$matches[1] -gt [version]$version){throw 'A newer published version is present. Downgrade refused.'}
        }
    }
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v3.5\csc.exe'
    $target = '.NET 3.5 x86 legacy candidate'
    if (-not [IO.File]::Exists($csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'; $target = '.NET 4.x x86 preview' }
    if (-not [IO.File]::Exists($csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe' }
    if (-not [IO.File]::Exists($csc)) { throw 'No compatible installed compiler found. No system changes made.' }
    $id = 'RxRecord_'+$version+'_'+[Guid]::NewGuid().ToString('N')
    $release = Join-Path $root ('releases\'+$id)
    [IO.Directory]::CreateDirectory($release) | Out-Null
    $logPath = Join-Path $release 'update_log.txt'
    $logStream = [IO.File]::Open($logPath,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::Read)
    $log = New-Object -TypeName System.IO.StreamWriter -ArgumentList @($logStream)
    Note "Existing installation: $root"
    Note "Compiler: $csc ($target)"
    foreach ($dir in @('source','docs','tests','previous_versions','runner')) { Copy-Tree (Join-Path $payload $dir) (Join-Path $release $dir) }
    foreach ($f in [IO.Directory]::GetFiles($payload)) { Copy-Verified $f (Join-Path $release ([IO.Path]::GetFileName($f))) }
    $stage = Join-Path $release 'RxRecord.exe'
    $argsForCompiler = @('/nologo','/codepage:65001','/target:winexe','/platform:x86','/optimize+',('/out:'+$stage),'/reference:System.dll','/reference:System.Core.dll','/reference:System.Drawing.dll','/reference:System.Windows.Forms.dll','/reference:System.Xml.dll') + @([IO.Directory]::GetFiles((Join-Path $release 'source'),'*.cs'))
    Note 'Compiling cumulative update; records and settings are not being copied or migrated.'
    $savedPreference=$ErrorActionPreference
    try { $ErrorActionPreference='Continue'; & $csc @argsForCompiler 2>&1 | ForEach-Object { Note ([string]$_) }; $rc=$LASTEXITCODE } finally { $ErrorActionPreference=$savedPreference }
    if ($rc -ne 0 -or -not [IO.File]::Exists($stage)) { throw "Compilation failed ($rc). Existing version remains available." }
    # Mandatory non-clinical regression gate. Never use or modify the live repository.
    # Keep synthetic data out of the deeply nested release path. A fresh GUID run
    # lives in the installation, separately from the real repository.
    . (Join-Path $payload 'ArchiveDependency.ps1')
    Initialize-ArchiveDependency $root
    $testRoot = Join-Path $root ('qa\'+[Guid]::NewGuid().ToString('N'))
    if ([IO.Directory]::Exists($testRoot)) { throw 'Preflight path collision; rerun the updater.' }
    [IO.Directory]::CreateDirectory($testRoot) | Out-Null
    Note "Synthetic test directory: $testRoot"
    $testExe = Join-Path $testRoot 'ConsolidatedSmoke.exe'
    $testArgs = @('/nologo','/codepage:65001','/target:exe','/platform:x86','/main:ConsolidatedSmoke',('/out:'+$testExe),'/reference:System.dll','/reference:System.Core.dll','/reference:System.Drawing.dll','/reference:System.Windows.Forms.dll','/reference:System.Xml.dll') + @([IO.Directory]::GetFiles((Join-Path $release 'source'),'*.cs')) + @((Join-Path $release 'tests\ConsolidatedSmoke.cs'))
    Note 'Compiling synthetic-data preflight; the existing clinical repository is not opened.'
    try { $ErrorActionPreference='Continue'; & $csc @testArgs 2>&1 | ForEach-Object { Note ([string]$_) }; $testRC=$LASTEXITCODE } finally { $ErrorActionPreference=$savedPreference }
    if ($testRC -ne 0 -or -not [IO.File]::Exists($testExe)) { throw 'Regression harness compilation failed. Existing version remains available.' }
    Note 'Running non-clinical regression checks before publishing the new application.'
    try { $ErrorActionPreference='Continue'; & $testExe $testRoot 2>&1 | ForEach-Object { Note ([string]$_) }; $testRC=$LASTEXITCODE } finally { $ErrorActionPreference=$savedPreference }
    if ($testRC -ne 0) { throw 'Regression preflight failed. New application not published; the installed version remains available.' }
    $uiExe = Join-Path $testRoot 'RxWorkspaceSmoke.exe'
    $uiArgs = @('/nologo','/codepage:65001','/target:exe','/platform:x86','/main:RxWorkspaceSmoke',('/out:'+$uiExe),'/reference:System.dll','/reference:System.Core.dll','/reference:System.Drawing.dll','/reference:System.Windows.Forms.dll','/reference:System.Xml.dll') + @([IO.Directory]::GetFiles((Join-Path $release 'source'),'*.cs')) + @((Join-Path $release 'tests\RxWorkspaceSmoke.cs'))
    try { $ErrorActionPreference='Continue'; & $csc @uiArgs 2>&1 | ForEach-Object { Note ([string]$_) }; $uiRC=$LASTEXITCODE } finally { $ErrorActionPreference=$savedPreference }
    if ($uiRC -ne 0 -or -not [IO.File]::Exists($uiExe)) { throw 'Standalone workspace harness compilation failed.' }
    try { $ErrorActionPreference='Continue'; & $uiExe $testRoot 2>&1 | ForEach-Object { Note ([string]$_) }; $uiRC=$LASTEXITCODE } finally { $ErrorActionPreference=$savedPreference }
    if ($uiRC -ne 0) { throw 'Standalone workspace preflight failed; existing version remains available.' }
    Test-AutomaticRetirement $testRoot 'RxRecord'
    Note 'Synthetic-data preflight passed. This does not verify Word, printers, GUI rendering or Windows 7.'
    Ensure-StableRunner $root 'RxRecord' $payload $true
    # Keep the staged binary and publish an independently verified copy at root.
    $exe = Join-Path $root ($id+'.exe')
    $part = Join-Path $root ('.rr_'+[Guid]::NewGuid().ToString('N')+'.partial')
    Copy-Verified $stage $part
    [IO.File]::Move($part,$exe)
    $launcher = Join-Path $root 'RxRecord.exe'
    Note "Published new executable: $exe"
    $exitCode=0
    try{Invoke-AutomaticRetirement $root 'RxRecord' $id $payload}
    catch{$cleanupWarning=$_.Exception.Message;Note ('Retirement deferred: '+$cleanupWarning)}
    Note 'Existing repository, settings, dependencies and logs retained. Stable EXE runner unchanged.' 
} catch {
    Note ('ERROR: '+$_.Exception.Message)
    if ($log -ne $null) { Note "Diagnostic log: $logPath" }
    [Windows.Forms.MessageBox]::Show($_.Exception.Message,'RxRecord update',[Windows.Forms.MessageBoxButtons]::OK,[Windows.Forms.MessageBoxIcon]::Warning) | Out-Null
} finally {
    if ($log -ne $null) { $log.Dispose() }
    if ($owned) { $mutex.ReleaseMutex() }
    if ($mutex -ne $null) { $mutex.Dispose() }
}
if ($exitCode -eq 0) {
    if (-not $NoLaunch) {
        try { Start-Process -FilePath $exe -WorkingDirectory $root } catch { [Windows.Forms.MessageBox]::Show('Update built, but automatic launch failed. Use: '+$launcher,'RxRecord update') | Out-Null }
        [Windows.Forms.MessageBox]::Show("Update complete. Use your existing EXE runner:`r`n"+[IO.Path]::GetFileName($launcher)+"`r`n`r`nExisting data and settings are reused. Superseded generated files are retired automatically; see the update log for any deferred items. This is a development build.",'RxRecord update') | Out-Null
    }
}
exit $exitCode
