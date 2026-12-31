param([string]$App="app")
$ErrorActionPreference="Stop"
$PSNativeCommandUseErrorActionPreference=$true
Push-Location "$PSScriptRoot/../out"
try {
if(!(Test-Path "$App/Bread.exe")){throw "Missing publish output"}
$payload=Join-Path $PWD 'payload.zip'
$portable=Join-Path $PWD 'Bread-Portable-win-x64.zip'
foreach($zip in $payload,$portable){if(Test-Path $zip){Remove-Item -LiteralPath $zip}}
$payloadArchive=[IO.Compression.ZipFile]::Open($payload,'Create')
try{
  $null=[IO.Compression.ZipFileExtensions]::CreateEntryFromFile($payloadArchive,"$pwd/Bread.exe","Bread.exe",[IO.Compression.CompressionLevel]::NoCompression)
}finally{$payloadArchive.Dispose()}
Copy-Item $payload $portable
# The single-file portable archive contains only Bread.exe.
& "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe" /nologo /target:winexe /platform:x64 /optimize /win32icon:..\web\bread.ico /resource:payload.zip,Payload /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll /reference:Microsoft.CSharp.dll /out:BreadSetup.exe /codepage:65001 ..\installer\Setup.cs
Get-FileHash Bread.exe,BreadSetup.exe,$portable | ForEach-Object {"$($_.Hash)  $(Split-Path $_.Path -Leaf)"} | Set-Content SHA256SUMS.txt
} finally { Pop-Location }
