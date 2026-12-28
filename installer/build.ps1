# Run in PowerShell 7 on Windows x64.
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot)
$compiler = Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'
if (!(Test-Path $compiler)) { $compiler = (Get-Command ISCC.exe).Source }
$version = ([xml](Get-Content src/iLink.csproj -Raw)).Project.PropertyGroup.Version
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
if (!(Test-Path vendor.zip)) {
    curl.exe -fLsS --retry 2 -o vendor.zip https://github.com/RayrenSX/iPhoneMirror/releases/download/v1.8.3/iPhoneMirror-v1.8.3-win-x64.zip
    if ($LASTEXITCODE) { throw 'Failed to fetch the pinned native runtime' }
}
# Keep the release separate from the working viewer and diagnostic files.
$stage = Join-Path (Get-Location) ('.dist/' + [guid]::NewGuid().ToString('N'))
python unpack.py --installer "$stage/vendor"
if ($LASTEXITCODE) { throw 'Runtime verification failed' }
dotnet publish src/iLink.csproj --nologo -c Release -r win-x64 --self-contained true -o "$stage/runtime" -p:DebugType=None -p:DebugSymbols=false -p:ContinuousIntegrationBuild=true
if ($LASTEXITCODE) { throw 'Publish failed' }
$runtime = Get-Content "$stage/runtime/iLink.runtimeconfig.json" -Raw | ConvertFrom-Json
$packages = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { Join-Path $HOME '.nuget/packages' }
foreach ($framework in $runtime.runtimeOptions.includedFrameworks) {
    $name=$framework.name.ToLowerInvariant()
    $pkg=Join-Path $packages "$name.runtime.win-x64/$($framework.version)"
    Get-ChildItem $pkg -File | Where-Object Name -Match '^(LICENSE|THIRD-PARTY-NOTICES)' | ForEach-Object {
        Copy-Item $_.FullName "$stage/vendor/licenses/$name-$($_.Name)"
    }
}
Copy-Item (Join-Path (Split-Path $compiler) 'license.txt') "$stage/vendor/licenses/Inno-Setup.txt"
New-Item release -Force -ItemType Directory | Out-Null
python installer/source.py
if ($LASTEXITCODE) { throw 'Source packaging failed' }
& $compiler /Q "/DAppRelease=$version" "/DStage=$stage" installer/iLink.iss
if ($LASTEXITCODE) { throw 'Installer compilation failed' }
Get-Item release/iLink-Setup-x64.exe,release/iLink-source.zip | ForEach-Object {
    (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant() + '  ' + $_.Name
} | Set-Content release/SHA256SUMS.txt -Encoding ascii
Get-Content release/SHA256SUMS.txt
