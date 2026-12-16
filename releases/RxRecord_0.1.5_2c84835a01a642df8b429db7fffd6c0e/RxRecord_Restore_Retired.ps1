param([string]$TargetRoot='', [string]$RetirementFolder='')
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Windows.Forms
. (Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) 'Retirement.ps1')
function Pick([string]$description){$d=New-Object Windows.Forms.FolderBrowserDialog;$d.Description=$description;$d.ShowNewFolderButton=$false;try{if($d.ShowDialog() -eq [Windows.Forms.DialogResult]::OK){return $d.SelectedPath}}finally{$d.Dispose()};return $null}
$mutex=$null;$owned=$false
try{
    if(-not $TargetRoot){$TargetRoot=Pick 'Select the original application installation.'};if(-not $TargetRoot){exit 0}
    $root=[IO.Path]::GetFullPath($TargetRoot).TrimEnd('\')+'\'
    $kind='RxRecord'
    if(-not [IO.Directory]::Exists((Join-Path $root 'rx_repository\data\settings'))){throw 'Wrong application folder.'}
    Retire-Ancestors $root;Retire-Plain $root
    $sha=[Security.Cryptography.SHA256]::Create();try{$h=[Convert]::ToBase64String($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes('root'+$root.ToUpperInvariant()))).Replace('/','_').Replace('\','_')}finally{$sha.Dispose()}
    $mutex=New-Object System.Threading.Mutex -ArgumentList @($false,('Local\AxisoreRadRecord_'+$h))
    try{$owned=$mutex.WaitOne(0,$false)}catch [Threading.AbandonedMutexException]{$owned=$true}
    if(-not $owned){throw 'Close the application and updater first.'}
    if(-not $RetirementFolder){$RetirementFolder=Pick 'Select a U-number folder inside retired.'};if(-not $RetirementFolder){exit 0}
    Restore-Retirement $root $kind $RetirementFolder
    exit 0
}catch{Write-Host ('RESTORE STOPPED: '+$_.Exception.Message);exit 1}
finally{if($owned){$mutex.ReleaseMutex()};if($mutex){$mutex.Dispose()}}
