param([string]$Root='', [switch]$ChooseNew)
$ErrorActionPreference='Stop'
$here=Split-Path -Parent $MyInvocation.MyCommand.Path
. (Join-Path $here 'ArchiveDependency.ps1')
try { if ([String]::IsNullOrEmpty($Root)) {$Root=$here}; Initialize-ArchiveDependency ([IO.Path]::GetFullPath($Root)) -Force:$ChooseNew; exit 0 } catch { Write-Host ('ERROR: '+$_.Exception.Message); exit 1 }
