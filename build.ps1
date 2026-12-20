$ErrorActionPreference = "Stop"
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    throw "csc.exe not found at $csc"
}

New-Item -ItemType Directory -Path "$PSScriptRoot\dist" -Force | Out-Null
$outExe = "$PSScriptRoot\dist\RDP-UPnP.exe"

& $csc `
    /nologo `
    /target:winexe `
    /optimize+ `
    /platform:anycpu `
    /utf8output `
    /win32icon:"$PSScriptRoot\app.ico" `
    /out:$outExe `
    /r:System.dll `
    /r:System.Core.dll `
    /r:System.Drawing.dll `
    /r:System.Windows.Forms.dll `
    /r:System.Xml.dll `
    "$PSScriptRoot\src\UpnpClient.cs" `
    "$PSScriptRoot\src\AppConfig.cs" `
    "$PSScriptRoot\src\MainForm.cs" `
    "$PSScriptRoot\src\Program.cs"

if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

Get-Item $outExe | Select-Object FullName, Length
