$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$wv=Join-Path $HOME '.nuget/packages/microsoft.web.webview2/1.0.4314.35'
$dest=Join-Path $PSScriptRoot '../dist/Windows'
New-Item -ItemType Directory -Force $dest | Out-Null
Copy-Item "$wv/lib/net462/Microsoft.Web.WebView2.Core.dll","$wv/lib/net462/Microsoft.Web.WebView2.WinForms.dll","$wv/runtimes/win-x64/native/WebView2Loader.dll" $dest -Force
$qr=Join-Path $HOME '.nuget/packages/qrcoder/1.8.1'
Copy-Item "$qr/lib/net40/QRCoder.dll" $dest -Force
Copy-Item "$qr/LICENSE.txt" "$dest/QRCoder-license.txt" -Force
Copy-Item "$wv/NOTICE.txt" "$dest/NOTICE.txt" -Force
Copy-Item "$wv/LICENSE.txt" "$dest/WebView2-license.txt" -Force
& "$env:windir/Microsoft.NET/Framework64/v4.0.30319/csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ "/out:$dest/ClearLink.exe" "/r:$dest/Microsoft.Web.WebView2.Core.dll" "/r:$dest/Microsoft.Web.WebView2.WinForms.dll" "/r:$dest/QRCoder.dll" /r:System.Security.dll /r:System.Web.Extensions.dll /resource:../shared/live.html,live.html Session.cs Window.cs Page.cs
if($LASTEXITCODE){throw 'compiler failed'}
