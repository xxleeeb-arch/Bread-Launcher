param([string]$App="app")
$ErrorActionPreference="Stop"
$PSNativeCommandUseErrorActionPreference=$true
Push-Location "$PSScriptRoot/../out"
try {
if(!(Test-Path "$App/Bread.exe")){throw "Missing publish output"}
$payload=Join-Path $PWD 'payload.zip'
$portable=Join-Path $PWD 'Bread-Portable-win-x64.zip'
foreach($zip in $payload,$portable){if(Test-Path $zip){Remove-Item -LiteralPath $zip}}
[IO.Compression.ZipFile]::CreateFromDirectory((Resolve-Path $App).Path,$payload)
Copy-Item $payload $portable
$archive=[IO.Compression.ZipFile]::Open($portable,'Update')
try{$null=$archive.CreateEntry("portable.flag")}finally{$archive.Dispose()}
& "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe" /nologo /target:winexe /platform:x64 /optimize /win32icon:..\web\bread.ico /resource:payload.zip,Payload /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll /reference:Microsoft.CSharp.dll /out:BreadSetup.exe /codepage:65001 ..\installer\Setup.cs
Get-FileHash BreadSetup.exe,$portable | ForEach-Object {"$($_.Hash)  $(Split-Path $_.Path -Leaf)"} | Set-Content SHA256SUMS.txt
} finally { Pop-Location }
