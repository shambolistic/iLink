$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE='false'
if(!(Test-Path 'app/iPhoneMirror.Core.dll')) {
 if(!(Test-Path 'vendor.zip')) {curl.exe -fsSL --retry 2 -o vendor.zip https://github.com/RayrenSX/iPhoneMirror/releases/download/v1.8.3/iPhoneMirror-v1.8.3-win-x64.zip}
 python unpack.py
 if($LASTEXITCODE -ne 0){throw 'Runtime check failed'}
}
dotnet publish src/iLink.csproj -c Release --self-contained false -o app --nologo
if ($LASTEXITCODE -ne 0){throw 'Build failed'}
Copy-Item LICENSE,README.md,NOTICES.md app -Force
