$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$work=Join-Path $env:TEMP ('ClearLinkDirect-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force $work | Out-Null
Copy-Item "$root/android","$root/shared" $work -Recurse
$dest=Join-Path $root 'dist'
New-Item -ItemType Directory -Force $dest | Out-Null
$bt="$env:ANDROID_HOME/build-tools/35.0.0"
$sign=Join-Path $env:LOCALAPPDATA 'ClearLinkDirect/signing'
New-Item -ItemType Directory -Force $sign | Out-Null
& gradle.bat -p "$work/android" --offline assembleRelease *> "$work/build.log"
if($LASTEXITCODE){Get-Content "$work/build.log" -Tail 18;throw 'Gradle failed'}
try{
 if(!(Test-Path "$sign/identity.p12")){
    $pw=[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
    $pw | ConvertTo-SecureString -AsPlainText -Force | ConvertFrom-SecureString | Set-Content "$sign/protected.txt"
    $env:CL_LOCAL_PASS=$pw
    & "$env:JAVA_HOME/bin/keytool.exe" -genkeypair -alias direct -keyalg RSA -keysize 3072 -validity 9125 -keystore "$sign/identity.p12" -storetype PKCS12 -storepass:env CL_LOCAL_PASS -dname "CN=ClearLink Direct Local"
    if($LASTEXITCODE){throw 'local signing failed'}
 }else{
    $env:CL_LOCAL_PASS=(Get-Content "$sign/protected.txt" | ConvertTo-SecureString | ConvertFrom-SecureString -AsPlainText)
 }
 $apk="$dest/ClearLink-Direct.apk"
 & "$bt/apksigner.bat" sign --ks "$sign/identity.p12" --ks-pass env:CL_LOCAL_PASS --out $apk "$work/android/build/outputs/apk/release/ClearLinkDirect-release-unsigned.apk"
 if($LASTEXITCODE){throw 'sign failed'}
 & "$bt/apksigner.bat" verify --verbose $apk
 if($LASTEXITCODE){throw 'verification failed'}
 Copy-Item $apk "$work/verified.apk"
 & "$bt/aapt.exe" dump badging "$work/verified.apk" | Select-String 'package:|sdkVersion:|uses-permission:|debuggable'
}finally{Remove-Item Env:CL_LOCAL_PASS -ErrorAction SilentlyContinue}
