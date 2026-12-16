# PowerShell 2.0 compatible. Provision a private x86 7-Zip engine, never install it system-wide.
$ArchiveDependencyPayload = Split-Path -Parent $MyInvocation.MyCommand.Path
$ArchiveRelease = '26.06'
$ArchiveReleaseUrl = 'https://github.com/ip7z/7zip/releases/download/26.06/'
$ArchiveReleasePage = 'https://github.com/ip7z/7zip/releases/expanded_assets/26.06'
$ArchiveAssets = @{
    '7zr.exe' = 'e80db2dad715a6c5adabe292d31ed54e11f4e9b99ca349827b50573b175891bc';
    '7z2606-extra.7z' = '396c180f12d2247c24b0b1fcd482c6fc2a2700f61211ffede1061dd971f5e104'
}
function Archive-Hash([string]$path) {
    $sha=[Security.Cryptography.SHA256]::Create()
    try { $s=[IO.File]::OpenRead($path); try { return [BitConverter]::ToString($sha.ComputeHash($s)).Replace('-','').ToLowerInvariant() } finally { $s.Dispose() } } finally { $sha.Dispose() }
}
function Archive-X86([string]$path) {
    try {
        $s=[IO.File]::OpenRead($path)
        try {
            $r=New-Object -TypeName IO.BinaryReader -ArgumentList @($s)
            if($r.ReadUInt16() -ne 0x5a4d){return $false}
            $s.Position=60; $off=$r.ReadInt32()
            if($off -lt 64 -or $off -gt ($s.Length-6)){return $false}
            $s.Position=$off
            return ($r.ReadUInt32() -eq 0x4550 -and $r.ReadUInt16() -eq 0x14c)
        } finally {$s.Dispose()}
    } catch {return $false}
}
function Archive-NewDir([string]$parent) {
    [IO.Directory]::CreateDirectory($parent)|Out-Null
    $path=Join-Path $parent ([Guid]::NewGuid().ToString('N').Substring(0,16))
    if([IO.Directory]::Exists($path) -or [IO.File]::Exists($path)){throw 'Dependency directory collision; retry.'}
    [IO.Directory]::CreateDirectory($path)|Out-Null
    return $path
}
function Archive-WriteNew([string]$path,[string]$text) {
    $f=[IO.File]::Open($path,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::None)
    try {$b=[Text.Encoding]::UTF8.GetBytes($text);$f.Write($b,0,$b.Length);$f.Flush()}finally{$f.Dispose()}
}
function Archive-Note([string]$msg) { if(Get-Command Note -ErrorAction SilentlyContinue){Note $msg}else{Write-Host $msg} }
function Archive-Copy([string]$from,[string]$to) {
    [IO.File]::Copy($from,$to,$false)
    if((Archive-Hash $from) -ne (Archive-Hash $to)){throw ('Dependency copy verification failed: '+$to)}
}
function Archive-Engine([string]$folder) {
    $a=Join-Path $folder '7za.exe';$b=Join-Path $folder '7z.exe';$dll=Join-Path $folder '7z.dll'
    if([IO.File]::Exists($a) -and (Archive-X86 $a)){return $a}
    if([IO.File]::Exists($b) -and [IO.File]::Exists($dll) -and (Archive-X86 $b) -and (Archive-X86 $dll)){return $b}
    return $null
}
function Archive-License([string]$folder) {
    return ([IO.File]::Exists((Join-Path $folder 'License.txt')) -or [IO.File]::Exists((Join-Path $folder 'Copying.txt')))
}
function Archive-CheckRetained([string]$folder) {
    if(-not [IO.File]::Exists((Join-Path $folder 'ready.txt')) -or -not (Archive-License $folder)){return $false}
    $engine=Archive-Engine $folder
    if(-not $engine){return $false}
    # The runtime prefers 7za.exe if present. Do not accept an ambiguous mixed-architecture folder.
    if([IO.File]::Exists((Join-Path $folder '7za.exe')) -and [IO.Path]::GetFileName($engine) -ne '7za.exe'){return $false}
    $manifest=Join-Path $folder 'provenance.txt'
    if(-not [IO.File]::Exists($manifest)){return $false}
    $hashes=@{}
    foreach($line in [IO.File]::ReadAllLines($manifest)){
        if($line -match '^([^\\/]+) SHA256 ([0-9a-fA-F]{64})$'){$hashes[$matches[1]]=$matches[2].ToLowerInvariant()}
    }
    $required=@([IO.Path]::GetFileName($engine))
    if([IO.Path]::GetFileName($engine) -eq '7z.exe'){$required+='7z.dll'}
    foreach($name in $required){if(-not $hashes.ContainsKey($name)){return $false};if((Archive-Hash (Join-Path $folder $name)) -ne $hashes[$name]){return $false}}
    return $true
}
function Archive-Run([string]$exe,[string[]]$arguments) {
    $old=$ErrorActionPreference
    try {$ErrorActionPreference='Continue'; & $exe @arguments 2>&1 | ForEach-Object {Archive-Note ([string]$_)}; $rc=$LASTEXITCODE} finally {$ErrorActionPreference=$old}
    if($rc -ne 0){throw ('7-Zip verification/acquisition returned exit code '+$rc)}
}
function Archive-Probe([string]$root,[string]$engine) {
    $probe=Archive-NewDir (Join-Path $root 'dependencies\7zip-qa')
    $fixture=Join-Path $probe 'input.txt';Archive-WriteNew $fixture 'Axisore synthetic dependency test; no clinical data.'
    Push-Location $probe
    try {
        foreach($format in @('7z','zip')){
            $out=Join-Path $probe ('test.'+$format)
            Archive-Run $engine @('a',('-t'+$format),'-mx=1','-y','--',$out,'input.txt')
            Archive-Run $engine @('t','--',$out)
            $extract=Join-Path $probe ('out_'+$format)
            [IO.Directory]::CreateDirectory($extract)|Out-Null
            Archive-Run $engine @('x',('-o'+$extract),'-y','--',$out)
            if((Archive-Hash $fixture) -ne (Archive-Hash (Join-Path $extract 'input.txt'))){throw ('Archive round-trip mismatch: '+$format)}
        }
    } finally {Pop-Location}
}
function Archive-Fetch([string]$name,[string]$dest) {
    $expected=$ArchiveAssets[$name]
    if(-not $expected){throw 'Unrecognised archive dependency asset.'}
    # Only fixed official upstream assets. Never transmit application data. TLS certificate checks remain enabled.
    $url=$ArchiveReleaseUrl+$name
    Archive-Note ('Downloading official 7-Zip '+$name+' ...')
    $oldTls=[Net.ServicePointManager]::SecurityProtocol
    $response=$null;$networkStream=$null;$output=$null
    try {
        [Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]3072
        $req=[Net.WebRequest]::Create($url);$req.Timeout=30000;$req.ReadWriteTimeout=30000;$req.AllowAutoRedirect=$true;$req.MaximumAutomaticRedirections=8;$req.UserAgent='Axisore archive dependency setup'
        $response=$req.GetResponse()
        if($response.ResponseUri.Scheme -ne 'https'){throw 'Non-HTTPS download redirect refused.'}
        if($response.ContentLength -gt 8388608){throw 'Unexpected dependency download size.'}
        $networkStream=$response.GetResponseStream()
        $output=[IO.File]::Open($dest,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::None)
        $buf=New-Object byte[] 65536;$total=0
        while(($n=$networkStream.Read($buf,0,$buf.Length)) -gt 0){$total+=$n;if($total -gt 8388608){throw 'Dependency download exceeded size limit.'};$output.Write($buf,0,$n)}
        $output.Flush()
    } finally {
        if($output -ne $null){$output.Dispose()};if($networkStream -ne $null){$networkStream.Dispose()};if($response -ne $null){$response.Close()}
        [Net.ServicePointManager]::SecurityProtocol=$oldTls
    }
    if((Archive-Hash $dest) -ne $expected){throw ('Official SHA-256 verification failed: '+$name+'; downloaded file retained but will not be executed.')}
}
function Archive-Asset([string]$name,[string]$run,[string[]]$caches) {
    $dest=Join-Path $run $name
    foreach($cache in $caches){
        if(-not [IO.Directory]::Exists($cache)){continue}
        foreach($folder in @($cache)+@([IO.Directory]::GetDirectories($cache))){
            $p=Join-Path $folder $name
            if([IO.File]::Exists($p) -and (Archive-Hash $p) -eq $ArchiveAssets[$name]){Archive-Note ('Reusing verified upstream asset: '+$p);Archive-Copy $p $dest;return $dest}
        }
    }
    Archive-Fetch $name $dest
    return $dest
}
function Initialize-ArchiveDependency([string]$root,[switch]$Force) {
    $base=Join-Path $root 'dependencies\7zip'
    $folders=@()
    if([IO.Directory]::Exists($base)){$folders=@([IO.Directory]::GetDirectories($base)|Sort-Object -Descending)+@($base)}
    # Match existing runtime selection order. Reuse only a ready, checksum-verified x86 engine.
    if(-not $Force){
        foreach($dir in $folders){
            if(-not [IO.File]::Exists((Join-Path $dir 'ready.txt'))){continue}
            if(-not ([IO.File]::Exists((Join-Path $dir '7za.exe')) -or ([IO.File]::Exists((Join-Path $dir '7z.exe')) -and [IO.File]::Exists((Join-Path $dir '7z.dll'))))){continue}
            if(Archive-CheckRetained $dir){
                $engine=Archive-Engine $dir
                try {Archive-Probe $root $engine;Archive-Note ('Reusing verified local x86 7-Zip: '+$engine);return} catch {Archive-Note ('Retained engine failed verification; acquiring replacement: '+$_.Exception.Message)}
            }
            break
        }
    }
    $source=$null;$origin=$null
    $provided=Join-Path $ArchiveDependencyPayload '7zip'
    $candidates=@($provided)
    if(${env:ProgramFiles(x86)}){$candidates+=(Join-Path ${env:ProgramFiles(x86)} '7-Zip')}
    if($env:ProgramFiles){$candidates+=(Join-Path $env:ProgramFiles '7-Zip')}
    if($env:ProgramW6432){$candidates+=(Join-Path $env:ProgramW6432 '7-Zip')}
    if(-not $Force){
        foreach($key in @('HKLM:\SOFTWARE\7-Zip','HKLM:\SOFTWARE\WOW6432Node\7-Zip','HKCU:\SOFTWARE\7-Zip')){
            try {$item=Get-ItemProperty -LiteralPath $key -ErrorAction Stop;foreach($property in @('Path','Path32')){if($item.$property){$candidates+=[string]$item.$property}}}catch{}
        }
        foreach($dir in $candidates){
            if(-not [IO.Directory]::Exists($dir) -or -not (Archive-License $dir)){continue}
            $candidate=Archive-Engine $dir
            if(-not $candidate){continue}
            # Existing installations are user-managed, not independently publisher-authenticated by this script.
            try {Archive-Probe $root $candidate;$source=$candidate;$origin='Existing local x86 installation: '+$dir;break} catch {Archive-Note ('Local engine unsuitable; trying next source: '+$_.Exception.Message)}
        }
    }
    if(-not $source){
        $downloads=Join-Path $root 'dependencies\7zip-downloads'
        $caches=@($downloads,(Join-Path $ArchiveDependencyPayload '7zip'))
        # Reuse only exact pinned release assets from a sibling Axisore application, not arbitrary executables.
        $parent=[IO.Directory]::GetParent($root.TrimEnd([char[]]@('\','/')))
        if($parent -ne $null){
            try {$siblings=[IO.Directory]::GetDirectories($parent.FullName)} catch {$siblings=@()}
            foreach($sibling in $siblings){
                if([IO.Path]::GetFileName($sibling) -match '^(Axisore[_ -]?)?(RadRecord|RxRecord)'){$caches+=(Join-Path $sibling 'dependencies\7zip-downloads')}
            }
        }
        $run=Archive-NewDir $downloads
        try {
            $bootstrap=Archive-Asset '7zr.exe' $run $caches
            $extra=Archive-Asset '7z2606-extra.7z' $run $caches
            if(-not (Archive-X86 $bootstrap)){throw 'Pinned bootstrap is not a valid x86 executable.'}
            $unpacked=Join-Path $run 'extra';[IO.Directory]::CreateDirectory($unpacked)|Out-Null
            Archive-Run $bootstrap @('t','--',$extra)
            Archive-Run $bootstrap @('x',('-o'+$unpacked),'-y','--',$extra)
            $source=Archive-Engine $unpacked
            if(-not $source -or -not (Archive-License $unpacked)){throw 'Official Extra package did not contain the expected x86 engine and licence.'}
            Archive-Probe $root $source
            $origin='Official pinned 7-Zip '+$ArchiveRelease+' Extra: '+$ArchiveReleaseUrl+'7z2606-extra.7z'
            Archive-WriteNew (Join-Path $run 'acquisition.txt') (('Acquired UTC: '+[DateTime]::UtcNow.ToString('o'))+"`r`n"+$ArchiveReleasePage+"`r`n7zr.exe SHA256 "+$ArchiveAssets['7zr.exe']+"`r`n7z2606-extra.7z SHA256 "+$ArchiveAssets['7z2606-extra.7z'])
        } catch {throw ('Automatic x86 7-Zip setup failed. Existing release is not replaced. No download is required on ordinary launches. On an offline legacy machine, provision the portable application on an Internet-connected PC first. Details: '+$_.Exception.Message)}
    }
    $srcdir=[IO.Path]::GetDirectoryName($source);$name=[IO.Path]::GetFileName($source).ToLowerInvariant()
    $names=@($name);if($name -eq '7z.exe'){$names+='7z.dll'}
    foreach($f in @('License.txt','Copying.txt','readme.txt','History.txt','7-zip.chm')){if([IO.File]::Exists((Join-Path $srcdir $f))){$names+=$f}}
    # Timestamp and random suffix, with a prefix that sorts after the original provisioning layout.
    [IO.Directory]::CreateDirectory($base)|Out-Null
    $stamp=[DateTime]::UtcNow
    foreach($d in [IO.Directory]::GetDirectories($base)){
        $leaf=[IO.Path]::GetFileName($d)
        if($leaf -match '^z_([0-9]{21})_[0-9a-f]{8}$'){
            try {$prior=[DateTime]::ParseExact($matches[1],'yyyyMMddHHmmssfffffff',[Globalization.CultureInfo]::InvariantCulture)} catch {continue}
            if($prior -ge $stamp){$stamp=$prior.AddTicks(1)}
        }
    }
    $target=Join-Path $base ('z_'+$stamp.ToString('yyyyMMddHHmmssfffffff')+'_'+[Guid]::NewGuid().ToString('N').Substring(0,8))
    if([IO.Directory]::Exists($target) -or [IO.File]::Exists($target)){throw 'Dependency target collision; retry.'}
    [IO.Directory]::CreateDirectory($target)|Out-Null
    $manifest=@($origin,('Acquired UTC: '+[DateTime]::UtcNow.ToString('o')),('Official releases: '+$ArchiveReleasePage),('File version: '+[Diagnostics.FileVersionInfo]::GetVersionInfo($source).FileVersion),'PE machine: 0x014C')
    foreach($f in $names){$a=Join-Path $srcdir $f;$b=Join-Path $target $f;Archive-Copy $a $b;$manifest+=($f+' SHA256 '+(Archive-Hash $b))}
    Archive-Probe $root (Join-Path $target $name)
    Archive-WriteNew (Join-Path $target 'provenance.txt') ($manifest -join "`r`n")
    Archive-WriteNew (Join-Path $target 'ready.txt') 'Verified dependency copies and synthetic 7z/ZIP round trips'
    $selected=$null
    foreach($dir in @([IO.Directory]::GetDirectories($base)|Sort-Object -Descending)+@($base)){
        if(-not [IO.File]::Exists((Join-Path $dir 'ready.txt'))){continue}
        if([IO.File]::Exists((Join-Path $dir '7za.exe')) -or ([IO.File]::Exists((Join-Path $dir '7z.exe')) -and [IO.File]::Exists((Join-Path $dir '7z.dll')))){$selected=$dir;break}
    }
    if($selected -ne $target){throw 'An unexpected existing archive engine directory has priority. New release not published.'}
    Archive-Note ('Retained local x86 archive engine: '+$target)
}
