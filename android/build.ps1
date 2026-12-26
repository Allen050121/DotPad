$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$sdk="$env:LOCALAPPDATA\Android\Sdk"; $bt="$sdk\build-tools\35.0.0"; $jar="$sdk\platforms\android-36\android.jar"
New-Item -ItemType Directory -Force classes,dex | Out-Null
javac --release 8 -encoding UTF-8 -classpath $jar -d classes Pad.java
if($LASTEXITCODE){throw 'javac'}
$files=(Get-ChildItem classes -Recurse -Filter *.class).FullName
& "$bt\d8.bat" --min-api 30 --lib $jar --output dex $files
if($LASTEXITCODE){throw 'dex'}
& "$bt\aapt2.exe" compile --dir res -o res.zip
& "$bt\aapt2.exe" link -I $jar --manifest AndroidManifest.xml -o base.apk res.zip
if($LASTEXITCODE){throw 'manifest'}
jar uf base.apk -C dex classes.dex
& "$bt\zipalign.exe" -f 4 base.apk aligned.apk
if(!(Test-Path local.p12)){
 $env:DOTPAD_PASS=[guid]::NewGuid().ToString('N')
 $env:DOTPAD_PASS | ConvertTo-SecureString -AsPlainText -Force | ConvertFrom-SecureString | Set-Content key.dpapi
 keytool -genkeypair -alias local -keyalg RSA -keysize 2048 -validity 9000 -keystore local.p12 -storepass:env DOTPAD_PASS -dname "CN=DotPad Local"
}else{$env:DOTPAD_PASS=[Net.NetworkCredential]::new('',(Get-Content key.dpapi | ConvertTo-SecureString)).Password}
& "$bt\apksigner.bat" sign --ks local.p12 --ks-pass env:DOTPAD_PASS --out DotPad.apk aligned.apk
& "$bt\apksigner.bat" verify DotPad.apk
if($LASTEXITCODE){throw "Signing verification failed"}
Get-Item DotPad.apk | Select-Object Name,Length

