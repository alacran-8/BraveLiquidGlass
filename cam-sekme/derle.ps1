# BraveLG.exe dosyasını Windows ile gelen derleyiciyle üretir
$f = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
& "$f\csc.exe" /nologo /utf8output /codepage:65001 /target:winexe /optimize /unsafe /win32icon:"$PSScriptRoot\simge.ico" /res:"$PSScriptRoot\..\tema-siyah\manifest.json,tema.json" /out:"$PSScriptRoot\BraveLG.exe" `
  /r:"$f\WPF\UIAutomationClient.dll" /r:"$f\WPF\UIAutomationTypes.dll" /r:"$f\WPF\WindowsBase.dll" "$PSScriptRoot\CamSekme.cs" "$PSScriptRoot\Gpu.cs"
