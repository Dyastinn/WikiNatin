# Packs the app for Windows without Docker, as wikinatin-windows.zip:
#   windows/package.ps1 <folder to put it in>
# It has no .NET in it, so that keeps getting its own security updates. Used by .github/workflows/release.yml.
param([Parameter(Mandatory)] [string] $output)
$ErrorActionPreference = 'Stop'
$output = (Resolve-Path $output).Path
$repo = Split-Path $PSScriptRoot
$work = Join-Path ([IO.Path]::GetTempPath()) "wikinatin-package-$([Guid]::NewGuid().ToString('N'))"
$folder = Join-Path $work 'WikiNatin'
try {
    dotnet publish (Join-Path $repo 'src/WikiNatin.Web') -c Release -r win-x64 --self-contained false -o $folder
    if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed.' }
    Remove-Item (Join-Path $folder 'appsettings.Development.json'), (Join-Path $folder '*.pdb')
    New-Item (Join-Path $folder 'windows') -ItemType Directory | Out-Null
    Copy-Item (Join-Path $repo 'LICENSE') $folder
    # Instead of the one that .NET makes.
    Copy-Item (Join-Path $PSScriptRoot 'web.config') $folder -Force
    foreach ($name in 'wikinatin.cmd', 'wikinatin.ps1', 'wikinatin.ini') { Copy-Item (Join-Path $PSScriptRoot $name) (Join-Path $folder 'windows') }
    Compress-Archive $folder (Join-Path $output 'wikinatin-windows.zip') -Force
}
finally {
    Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
}
