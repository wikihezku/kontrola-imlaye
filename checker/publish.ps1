# Builds the self-contained Linux checker with its dictionary data into dist\imla-checker-linux-x64.tar.gz.
$ErrorActionPreference = "Stop"
Set-Location (Join-Path $PSScriptRoot "..")
$data = "engine\data"
$out = "dist\imla-checker"

if (Test-Path $out) { Remove-Item -Recurse -Force $out }
New-Item -ItemType Directory -Force "$out\data\wikiferheng", "$out\data\wikipedia" | Out-Null
dotnet publish checker\Imla.Checker -c Release -r linux-x64 --self-contained -p:PublishSingleFile=true -o $out
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed" }
Remove-Item "$out\*.pdb", "$out\*.xml" -ErrorAction SilentlyContinue
"ku_wikiferheng.aff", "ku_wikiferheng.dic", "ku_wikiferheng.def", "LICENSE", "SOURCE.md" |
    ForEach-Object { Copy-Item "$data\wikiferheng\$_" "$out\data\wikiferheng\" }
"ku_wikipedia.names", "SOURCE.md" | ForEach-Object { Copy-Item "$data\wikipedia\$_" "$out\data\wikipedia\" }
# tar ships with Windows 10 and later.
tar -czf dist\imla-checker-linux-x64.tar.gz -C $out .
if ($LASTEXITCODE -ne 0) { throw "tar failed" }
Write-Output "dist\imla-checker-linux-x64.tar.gz"
