# Standalone build; never modifies the RadRecord installation.
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $MyInvocation.MyCommand.Path
$log=$null
function Note([string]$msg){Write-Host $msg;if($script:log -ne $null){$script:log.WriteLine($msg);$script:log.Flush()}}
function Compile([string[]]$options,[string]$output){
 $saved=$ErrorActionPreference
 try{$ErrorActionPreference='Continue'; & $csc @options 2>&1 | ForEach-Object {Note ([string]$_)}; $rc=$LASTEXITCODE}finally{$ErrorActionPreference=$saved}
 if($rc -ne 0 -or -not [IO.File]::Exists($output)){throw "Compilation failed ($rc): $output"}
}
function Run-Test([string]$exe,[string]$testRoot){
 $saved=$ErrorActionPreference
 try{$ErrorActionPreference='Continue'; & $exe $testRoot 2>&1 | ForEach-Object {Note ([string]$_)}; $rc=$LASTEXITCODE}finally{$ErrorActionPreference=$saved}
 if($rc -ne 0){throw "Regression test failed ($rc): $exe"}
}
function Copy-Verified([string]$source,[string]$target){
 [IO.File]::Copy($source,$target,$false)
 $sha=[Security.Cryptography.SHA256]::Create()
 try{$a=[IO.File]::OpenRead($source);try{$h1=[Convert]::ToBase64String($sha.ComputeHash($a))}finally{$a.Dispose()};$b=[IO.File]::OpenRead($target);try{$h2=[Convert]::ToBase64String($sha.ComputeHash($b))}finally{$b.Dispose()};if($h1 -ne $h2){throw 'Executable copy verification failed.'}}finally{$sha.Dispose()}
}
try{
 if(-not [IO.File]::Exists((Join-Path $root 'RXRECORD_BRANCH.txt'))){throw 'Branch marker missing. Extract the full package.'}
 if([IO.Directory]::Exists((Join-Path $root 'data')) -or [IO.Directory]::GetFiles($root,'RadRecord*.exe').Length -gt 0){throw 'Extract RxRecord into a separate folder, not into your RadRecord installation.'}
 $csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
 if(-not [IO.File]::Exists($csc)){$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v3.5\csc.exe'}
 if(-not [IO.File]::Exists($csc)){$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'}
 if(-not [IO.File]::Exists($csc)){throw 'No supported installed C# compiler found. No system changes made.'}
 . (Join-Path $root 'ArchiveDependency.ps1')
 Initialize-ArchiveDependency $root
 $id=[Guid]::NewGuid().ToString('N').Substring(0,16)
 $build=Join-Path $root ('builds\'+$id);$qa=Join-Path $root ('qa\'+$id)
 if([IO.Directory]::Exists($build) -or [IO.Directory]::Exists($qa)){throw 'Build path collision; rerun.'}
 [IO.Directory]::CreateDirectory($build)|Out-Null;[IO.Directory]::CreateDirectory($qa)|Out-Null
 $logPath=Join-Path $build 'build_log.txt';$logStream=[IO.File]::Open($logPath,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::Read);$log=New-Object -TypeName System.IO.StreamWriter -ArgumentList @($logStream)
 Note "Compiler: $csc";Note "Branch: $root";Note "Synthetic test directory: $qa"
 $src=Join-Path $root 'source';$files=@([IO.Directory]::GetFiles($src,'*.cs'))
 $refs=@('/nologo','/codepage:65001','/platform:x86','/reference:System.dll','/reference:System.Core.dll','/reference:System.Drawing.dll','/reference:System.Windows.Forms.dll','/reference:System.Xml.dll')
 $stage=Join-Path $build 'RxRecord.exe'
 Compile ($refs+@('/target:winexe','/optimize+',('/out:'+$stage))+$files) $stage
 foreach($test in @('ConsolidatedSmoke','RxWorkspaceSmoke')){
  $testExe=Join-Path $qa ($test+'.exe')
  Compile ($refs+@('/target:exe',('/main:'+$test),('/out:'+$testExe))+$files+@((Join-Path $root ('tests\'+$test+'.cs')))) $testExe
  Run-Test $testExe $qa
 }
 # Publish only after both test processes pass. Retain all previous binaries, logs and fixtures.
 $exeName='RxRecord_'+$id+'.exe';$exe=Join-Path $root $exeName;$part=Join-Path $root ('.rx_'+$id+'.partial')
 Copy-Verified $stage $part;[IO.File]::Move($part,$exe)
 $launcher=Join-Path $root ('RxRecord_Launch_'+$id+'.bat')
 $lines='@echo off'+"`r`n"+'cd /d "%~dp0"'+"`r`n"+'start "Axisore RxRecord" "%~dp0'+$exeName+'"'+"`r`n"
 $stream=[IO.File]::Open($launcher,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::None)
 try{$bytes=[Text.Encoding]::ASCII.GetBytes($lines);$stream.Write($bytes,0,$bytes.Length);$stream.Flush()}finally{$stream.Dispose()}
 Note 'Build and synthetic tests passed. Physical scanner and PDF handler have not been verified.'
 Note "Launch using: $launcher";exit 0
}catch{Note ('ERROR: '+$_.Exception.Message);Note 'No existing RadRecord installation was changed. All build artifacts are retained.';exit 1}finally{if($log -ne $null){$log.Dispose()}}
