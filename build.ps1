param([switch]$SkipRestore,[string]$Output="app")
$ErrorActionPreference="Stop"
$PSNativeCommandUseErrorActionPreference=$true
Set-Location $PSScriptRoot
if((blood --version) -notmatch '0\.0\.28 '){throw "Blood 0.0.28 required"}
$env:BLOOD_CPU='x86-64'
New-Item out -ItemType Directory -Force | Out-Null
Push-Location core
try {
 blood check
 blood lint
 blood test
 blood build bread.main -o ../out/bread-core.exe
} finally {Pop-Location}
if(!$SkipRestore){
 npm ci --no-audit --no-fund
 dotnet restore host --locked-mode -r win-x64 -p:SelfContained=true
}
./node_modules/.bin/esbuild.cmd ui/app.js --bundle --minify --outfile=web/bundle.js
foreach($l in "latin","cyrillic"){Copy-Item "node_modules/@fontsource-variable/roboto-flex/files/roboto-flex-$l-wght-normal.woff2" "web/$l.woff2"}
foreach($lib in '@fontsource-variable/roboto-flex','skinview3d','skinview-utils','three','lucide'){
  $name=$lib.Split('/')[-1]
  Copy-Item "node_modules/$lib/LICENSE" "web/$name.LICENSE.txt"
}
dotnet publish host --no-restore -c Release -r win-x64 --self-contained -o "out/$Output"
dotnet "out/$Output/Bread.dll" --verify
& ./tools/package.ps1 -App $Output
