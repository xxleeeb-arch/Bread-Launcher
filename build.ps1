param([switch]$SkipRestore,[switch]$WorkshopBackground,[string]$Output="standalone")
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
$translator="node_modules/@browsermt/bergamot-translator"
New-Item -ItemType Directory -Force "web/worker" | Out-Null
Copy-Item "$translator/translator.js" web/translator.js
Copy-Item "$translator/worker/*" web/worker/
foreach($l in "latin","cyrillic"){Copy-Item "node_modules/@fontsource-variable/roboto-flex/files/roboto-flex-$l-wght-normal.woff2" "web/$l.woff2"}
foreach($lib in '@fontsource-variable/roboto-flex','skinview3d','skinview-utils','three','lucide','react','react-dom','scheduler','liquid-glass-react'){
  $name=$lib.Split('/')[-1]
  Copy-Item "node_modules/$lib/LICENSE" "web/$name.LICENSE.txt"
}
if($WorkshopBackground){
 $art="out/workshop/25174154.jpg"
 if(!(Test-Path $art)){
    New-Item out/workshop -ItemType Directory -Force | Out-Null
    Invoke-WebRequest "https://images.steamusercontent.com/ugc/1752455771000081729/8C7D5234CEB7CBE3A5E42511DF3CB1F212AC6C6E/" -OutFile $art
 }
 if((Get-FileHash $art).Hash -ne "998A416C7463B0A19D9AA7596DF67DC426F390361736AA8A42762E41BC7BCE7D"){throw "Unexpected Wallpaper Engine preview"}
}
New-Item out/legal -ItemType Directory -Force|Out-Null
$nuget = ((Get-Content host/obj/project.assets.json -Raw | ConvertFrom-Json -AsHashtable).packageFolders.Keys | Select-Object -First 1)
$licenses=Get-Content host/packages.lock.json -Raw | ConvertFrom-Json -AsHashtable
foreach($deps in $licenses.dependencies.Values){
 foreach($pkg in $deps.Keys){
   $source=Join-Path $nuget "$pkg/$($deps[$pkg].resolved)"
   if(Test-Path $source){
     Get-ChildItem $source -File | Where-Object Name -Match '^(license|notice)' | ForEach-Object {
        Copy-Item $_.FullName "out/legal/$pkg-$($_.Name)"
     }
   }
 }
}
foreach($rt in 'Microsoft.NETCore.App.Runtime.win-x64','Microsoft.WindowsDesktop.App.Runtime.win-x64'){
 Get-ChildItem "$nuget/$rt/*" -Directory | Sort-Object Name -Descending | Select-Object -First 1 | ForEach-Object {
    Get-ChildItem $_.FullName -File | Where-Object Name -Match 'LICENSE|NOTICES' | ForEach-Object { Copy-Item $_.FullName "out/legal/$rt-$($_.Name)" }
 }
}
dotnet publish host --no-restore -c Release -r win-x64 --self-contained -p:WorkshopBackground=$($WorkshopBackground.IsPresent) -o "out/$Output"
$exe = Join-Path $PSScriptRoot "out/$Output/Bread.exe"
$p=Start-Process -FilePath $exe -ArgumentList '--verify' -PassThru -WindowStyle Hidden
if(!$p.WaitForExit(60000) -or $p.ExitCode -ne 0){throw "Bread.exe failed its native checks"}
Copy-Item $exe "out/Bread.exe" -Force
& ./tools/package.ps1 -App $Output
