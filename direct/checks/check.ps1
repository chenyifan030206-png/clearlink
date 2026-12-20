$ErrorActionPreference='Stop'
Set-Location "$PSScriptRoot/.."
$d=Join-Path $env:TEMP ('ClearLinkCheck'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force $d | Out-Null
Copy-Item dist/Windows/*.dll $d -Force
Copy-Item windows/Page.cs,checks/Media.cs,checks/Handshake.cs,shared/live.html $d -Force
(Get-Content windows/Session.cs -Raw).Replace('if(!Remote&&!Private(addr))','if(!IPAddress.IsLoopback(addr))') | Set-Content "$d/Session.cs" -Encoding utf8
Set-Location $d
$c="$env:windir/Microsoft.NET/Framework64/v4.0.30319/csc.exe"
& $c /nologo /r:System.Security.dll /platform:x64 /target:exe /out:Handshake.exe Session.cs Handshake.cs
if($LASTEXITCODE){throw 'compiler failed'}
./Handshake.exe
if($LASTEXITCODE){throw "pairing failed"}
& $c /nologo /r:System.Security.dll /platform:x64 /target:exe /out:Media.exe /r:Microsoft.Web.WebView2.Core.dll /r:Microsoft.Web.WebView2.WinForms.dll /r:System.Web.Extensions.dll /resource:live.html,live.html Session.cs Page.cs Media.cs
if($LASTEXITCODE){throw 'compiler failed'}
foreach($mode in 'lan','direct'){
    $env:CL_NETWORK_TEST=$mode
    $log=./Media.exe
    $log
    if(!($log -match '^PASS')){throw "media failed $mode"}
}
