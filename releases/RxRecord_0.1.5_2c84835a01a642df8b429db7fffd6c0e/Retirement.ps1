# Shared updater maintenance; Windows PowerShell 2 / .NET 3.5 compatible.
# Only generated, recognisable release and test paths are eligible. Never recurse into repositories.
function Retire-Present([string]$p) { return ([IO.File]::Exists($p) -or [IO.Directory]::Exists($p)) }
function Retire-Plain([string]$p) {
    if (([IO.File]::GetAttributes($p) -band [IO.FileAttributes]::ReparsePoint) -ne 0) { throw "Reparse point refused: $p" }
}
function Retire-Ancestors([string]$p) {
    $d=[IO.Path]::GetDirectoryName($p.TrimEnd('\'))
    while($d) { if(Retire-Present $d){Retire-Plain $d};$d=[IO.Path]::GetDirectoryName($d.TrimEnd('\')) }
}
function Retire-Tree([string]$a,[string]$b) {
    Retire-Plain $a
    if([IO.Directory]::Exists($a)) {
        if($b.Length -ge 248){throw "Directory path too long: $b"}
        foreach($e in [IO.Directory]::GetFileSystemEntries($a)){Retire-Tree $e (Join-Path $b ([IO.Path]::GetFileName($e)))}
    } elseif($b.Length -ge 260){throw "File path too long: $b"}
}
function Retire-NewText([string]$p,[string]$s) {
    $f=[IO.File]::Open($p,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::Read)
    try{$b=[Text.Encoding]::UTF8.GetBytes($s);$f.Write($b,0,$b.Length);$f.Flush()}finally{$f.Dispose()}
}
function Retire-Move([string]$a,[string]$b) {
    if(Retire-Present $b){throw "Destination already exists: $b"}
    Retire-Ancestors $a;Retire-Ancestors $b;Retire-Tree $a $b
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($b))|Out-Null
    Retire-Ancestors $b
    if([IO.Directory]::Exists($a)){[IO.Directory]::Move($a,$b)}else{[IO.File]::Move($a,$b)}
    if((Retire-Present $a) -or -not (Retire-Present $b)){throw "Move verification failed: $a"}
}
function Retire-Hash([string]$p) {
    $h=[Security.Cryptography.SHA256]::Create()
    try{$s=[IO.File]::OpenRead($p);try{return [Convert]::ToBase64String($h.ComputeHash($s))}finally{$s.Dispose()}}finally{$h.Dispose()}
}
function Ensure-StableRunner([string]$root,[string]$kind,[string]$payload,[bool]$install) {
    $src=Join-Path $payload ('runner\'+$kind+'.exe');$dst=Join-Path $root ($kind+'.exe')
    if(-not [IO.File]::Exists($src)){throw 'Bundled stable EXE runner missing.'};Retire-Plain $src
    if(Retire-Present $dst){
        Retire-Plain $dst
        if(-not [IO.File]::Exists($dst) -or (Retire-Hash $dst) -ne (Retire-Hash $src)){throw "Existing $kind.exe is not the previously distributed stable runner. It has not been overwritten. Retirement and publication refused."}
        return
    }
    if($install){
        $tmp=Join-Path $root ('r_'+[Guid]::NewGuid().ToString('N')+'.partial')
        [IO.File]::Copy($src,$tmp,$false)
        if((Retire-Hash $src) -ne (Retire-Hash $tmp)){throw 'Runner copy verification failed; stage retained.'}
        [IO.File]::Move($tmp,$dst)
    }
}
function Retire-Allowed([string]$kind,[string]$rel) {
    $k=[regex]::Escape($kind)
    return ($rel -match ('^'+$k+'_(?:[0-9]+\.[0-9]+\.[0-9]+_[0-9a-f]{32}|[0-9a-f]{16})\.exe$') -or
        $rel -match ('^'+$k+'_Launch(?:_[0-9]+\.[0-9]+\.[0-9]+_[0-9a-f]{8}|_[0-9a-f]{16})?\.bat$') -or
        $rel -match ('^releases\\'+$k+'_[0-9]+\.[0-9]+\.[0-9]+_[0-9a-f]{32}$') -or
        $rel -match '^qa\\[0-9a-f]{16,32}$' -or $rel -match '^dependencies\\7zip-qa\\[A-Za-z0-9_\-]{8,64}$')
}
function Retire-Candidates([string]$root,[string]$kind,[string]$id,[string]$payload) {
    $k=[regex]::Escape($kind);$list=@()
    foreach($f in [IO.Directory]::GetFiles($root)){
        $n=[IO.Path]::GetFileName($f)
        if($n -ne ($id+'.exe') -and (Retire-Allowed $kind $n)){$list+=$n}
    }
    foreach($parent in @('releases','qa','dependencies\7zip-qa')){
        $folder=Join-Path $root $parent
        if(-not [IO.Directory]::Exists($folder)){continue};Retire-Ancestors $folder;Retire-Plain $folder
        foreach($d in [IO.Directory]::GetDirectories($folder)){
            $n=[IO.Path]::GetFileName($d);$rel=$parent+'\'+$n
            if($n -eq $id -or -not (Retire-Allowed $kind $rel)){continue}
            # Do not relocate the directory containing the running updater or its payload.
            if($payload.TrimEnd('\').Equals($d,[StringComparison]::OrdinalIgnoreCase) -or $payload.StartsWith($d+'\',[StringComparison]::OrdinalIgnoreCase)){continue}
            $list+=$rel
        }
    }
    return $list
}
function Invoke-AutomaticRetirement([string]$root,[string]$kind,[string]$id,[string]$payload) {
    $items=@(Retire-Candidates $root $kind $id $payload)
    if($items.Count -eq 0){Note 'No superseded release files to retire.';return}
    $base=Join-Path $root 'retired';Retire-Ancestors $base
    if(Retire-Present $base){Retire-Plain $base;if(-not [IO.Directory]::Exists($base)){throw 'retired is not a directory.'}}
    [IO.Directory]::CreateDirectory($base)|Out-Null
    $n=1;do{$folder=Join-Path $base ('U'+$n);$n++}while(Retire-Present $folder)
    [IO.Directory]::CreateDirectory($folder)|Out-Null
    $i=0;$moved=0;$skipped=0
    foreach($rel in $items){
        $i++;$slot='f'+$i;$a=Join-Path $root $rel;$b=Join-Path $folder $slot
        try{
            if(-not (Retire-Present $a)){continue}
            Retire-Ancestors $a;Retire-Ancestors $b;Retire-Tree $a $b
            # Record each intention durably BEFORE the same-volume rename. If interrupted, the source or slot is recoverable.
            Retire-NewText (Join-Path $folder ($slot+'.tsv')) ($kind+"`t"+$rel+"`t"+$slot+"`r`n")
            Retire-Move $a $b
            $moved++;Note ('Retired: '+$rel)
        }catch{$skipped++;Note ('Retirement deferred: '+$rel+'; '+$_.Exception.Message)}
    }
    Note "Automatic retirement: $moved moved; $skipped deferred. Recovery manifests: $folder"
}
function Restore-Retirement([string]$root,[string]$kind,[string]$folder) {
    $base=Join-Path $root 'retired'
    $folder=[IO.Path]::GetFullPath($folder).TrimEnd('\')
    if([IO.Path]::GetDirectoryName($folder) -ne $base -or [IO.Path]::GetFileName($folder) -notmatch '^U[1-9][0-9]*$'){throw 'Select a U-number retirement folder inside the application retired directory.'}
    Retire-Ancestors $folder;Retire-Plain $folder
    $seen=@{};$plan=@()
    foreach($manifest in [IO.Directory]::GetFiles($folder,'f*.tsv')){
        Retire-Plain $manifest
        $slot=[IO.Path]::GetFileNameWithoutExtension($manifest)
        $p=[IO.File]::ReadAllText($manifest).TrimEnd([char[]]@("`r","`n")).Split([char]9)
        if($slot -notmatch '^f[1-9][0-9]*$' -or $p.Length -ne 3 -or $p[0] -ne $kind -or $p[2] -cne $slot -or -not (Retire-Allowed $kind $p[1]) -or $seen.ContainsKey($p[1])){throw 'Invalid retirement manifest; restoration refused.'}
        $seen[$p[1]]=$true;$a=Join-Path $folder $slot;$b=Join-Path $root $p[1]
        if(-not (Retire-Present $a)){continue}
        if(Retire-Present $b){throw "Restore collision: $b"}
        Retire-Ancestors $a;Retire-Ancestors $b;Retire-Tree $a $b
        $plan+=@{A=$a;B=$b}
    }
    foreach($m in $plan){Retire-Move $m.A $m.B;Write-Host ('Restored: '+$m.B)}
    Write-Host 'Restored files retained. The stable runner still selects the newest published version; launch a restored versioned executable directly for rollback.'
}
