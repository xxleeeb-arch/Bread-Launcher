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
$nuget = ((Get-Content host/obj/project.assets.json -Raw | ConvertFrom-Json -AsHashtable).packageFolders.Keys | Select-Object -First 1)
$licenses=Get-Content host/packages.lock.json -Raw | ConvertFrom-Json -AsHashtable
foreach($deps in $licenses.dependencies.Values){
 foreach($pkg in $deps.Keys){
   $source=Join-Path $nuget "$pkg/$($deps[$pkg].resolved)"
   if(Test-Path $source){
     Get-ChildItem $source -File | Where-Object Name -Match '^(license|notice)' | ForEach-Object {
        Copy-Item $_.FullName "out/$Output/notices/$pkg-$($_.Name)"
     }
   }
 }
}
foreach($rt in 'Microsoft.NETCore.App.Runtime.win-x64','Microsoft.WindowsDesktop.App.Runtime.win-x64'){
 Get-ChildItem "$nuget/$rt/*" -Directory | Sort-Object Name -Descending | Select-Object -First 1 | ForEach-Object {
    Get-ChildItem $_.FullName -File | Where-Object Name -Match 'LICENSE|NOTICES' | ForEach-Object { Copy-Item $_.FullName "out/$Output/notices/$rt-$($_.Name)" }
 }
}
dotnet "out/$Output/Bread.dll" --verify
& ./tools/package.ps1 -App $Output
