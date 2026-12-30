$ErrorActionPreference="Stop"
$PSNativeCommandUseErrorActionPreference=$true
Set-Location $PSScriptRoot
dotnet publish -c Release -o ../out/probe
Push-Location core
try { blood build probe.main -o ../../out/probe/probe-core.exe } finally { Pop-Location }
Compress-Archive -Path ../out/probe/* -DestinationPath ../out/probe.zip -Force
& ../out/probe/Probe.exe
