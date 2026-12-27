# makes the one file people download, its in the release folder after
param([string]$CommitHash = "", [string]$CommitRef = "")
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot
$out = "$root\release"

# microsofts own installer, only gets downloaded once
$net = "$out\net6.exe"
New-Item -ItemType Directory -Force $out | Out-Null
if (-not (Test-Path $net)) {
    [Net.ServicePointManager]::SecurityProtocol = "Tls12"
    $ProgressPreference = "SilentlyContinue"
    Invoke-WebRequest "https://builds.dotnet.microsoft.com/dotnet/WindowsDesktop/6.0.36/windowsdesktop-runtime-6.0.36-win-x64.exe" -OutFile $net -UseBasicParsing
}
$sign = Get-AuthenticodeSignature $net
if ($sign.Status -ne "Valid" -or $sign.SignerCertificate.Subject -notlike "*O=Microsoft Corporation*") { Remove-Item $net; throw "net6.exe isnt signed by microsoft" }

dotnet publish "$root\Bloxstrap\Bloxstrap.csproj" -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=none "-p:CommitHash=$CommitHash" "-p:CommitRef=$CommitRef" -o "$out\app"
if ($LASTEXITCODE -ne 0) { throw "publish failed" }

$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /optimize /target:winexe /platform:anycpu "/out:$out\RoblobInstaller.exe" "/win32icon:$root\Bloxstrap\Bloxstrap.ico" "/win32manifest:$PSScriptRoot\app.manifest" "/resource:$out\app\Roblob.exe,Roblob.exe" "/resource:$net,net6.exe" /r:System.Windows.Forms.dll /r:System.Core.dll "$PSScriptRoot\Program.cs"
if ($LASTEXITCODE -ne 0) { throw "installer failed" }
Get-Item "$out\RoblobInstaller.exe"
