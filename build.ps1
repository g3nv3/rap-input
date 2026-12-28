$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
New-Item -ItemType Directory -Force dist | Out-Null
& "$fw\csc.exe" /target:winexe /out:dist\RapInput.exe /nologo /platform:x64 /optimize+ /codepage:65001 /r:System.Drawing.dll /r:System.Windows.Forms.dll "/r:$fw\WPF\UIAutomationClient.dll" "/r:$fw\WPF\UIAutomationTypes.dll" "/r:$fw\WPF\WindowsBase.dll" src\Voice.cs src\Overlay.cs src\Recognizer.cs src\Destination.cs src\Capture.cs
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
Copy-Item runtime\* dist -Force
Copy-Item TinyASR-LICENSE,README.md dist -Force
