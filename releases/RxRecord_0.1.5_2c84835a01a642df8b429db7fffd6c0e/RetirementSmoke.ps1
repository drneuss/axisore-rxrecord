# Synthetic check, run before publishing. No clinical data opened.
function Test-AutomaticRetirement([string]$testRoot,[string]$kind){
    $r=(Join-Path $testRoot 'm')+'\';[IO.Directory]::CreateDirectory($r)|Out-Null
    $old=$kind+'_0.0.1_'+('a'*32);$new=$kind+'_0.0.2_'+('b'*32)
    $keep=@(($kind+'.exe'),($new+'.exe'),('releases\'+$new+'\source\keep.txt'),'data\settings\keep.txt','rx_repository\data\settings\keep.txt','dependencies\7zip\keep.txt','logs\keep.txt','unrelated.exe')
    $retire=@(($old+'.exe'),($kind+'_Launch_0.0.1_'+('a'*8)+'.bat'),('releases\'+$old+'\source\old.txt'),('qa\'+('a'*32)+'\synthetic.txt'),('dependencies\7zip-qa\'+('b'*32)+'\probe.txt'))
    foreach($p in $keep+$retire){$f=Join-Path $r $p;[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($f))|Out-Null;Retire-NewText $f ('fixture '+$p)}
    Invoke-AutomaticRetirement $r $kind $new (Join-Path $r 'external-package')
    foreach($p in $keep){if(-not [IO.File]::Exists((Join-Path $r $p))){throw ('Retirement moved protected fixture: '+$p)}}
    foreach($p in $retire){if([IO.File]::Exists((Join-Path $r $p))){throw ('Retirement missed fixture: '+$p)}}
    Restore-Retirement $r $kind (Join-Path $r 'retired\U1')
    foreach($p in $keep+$retire){$f=Join-Path $r $p;if(-not [IO.File]::Exists($f) -or [IO.File]::ReadAllText($f) -ne ('fixture '+$p)){throw ('Retirement restore failed: '+$p)}}
    Note 'PASS: synthetic automatic retirement and restoration; protected paths unchanged.'
}
