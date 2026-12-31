$ErrorActionPreference='Stop'
$PSNativeCommandUseErrorActionPreference=$true
Set-Location "$PSScriptRoot/.."
dotnet publish probe -c Release -o out/bench
Copy-Item web/mill.png out/bench
./node_modules/.bin/esbuild.cmd probe/bench.jsx --bundle --minify --outfile=out/bench/bench.js
'<meta charset="utf-8"><style>body{display:grid;place-items:center;margin:0;height:100vh;background:center/125% auto url(mill.png);color:white;font:18px Segoe UI}</style><main></main><script src="bench.js"></script>'|Set-Content out/bench/bench.html
./out/bench/Probe.exe --bench
