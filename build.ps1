# يبني Laqta.exe باستخدام مترجم C# الموجود أصلاً في ويندوز (ما يحتاج تثبيت أي شيء)
$fw  = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$wm  = "$env:WINDIR\System32\WinMetadata"   # تعريفات ويندوز (لقراءة النص OCR)
$csc = "$fw\csc.exe"
Set-Location $PSScriptRoot
& $csc /nologo /target:winexe /codepage:65001 /optimize+ /out:Laqta.exe /win32icon:laqta.ico `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll /r:Microsoft.VisualBasic.dll /r:System.Web.Extensions.dll `
    "/r:$fw\System.Runtime.dll" "/r:$fw\System.Threading.Tasks.dll" `
    "/r:$wm\Windows.Foundation.winmd" "/r:$wm\Windows.Media.winmd" "/r:$wm\Windows.Graphics.winmd" `
    "/r:$wm\Windows.Storage.winmd" "/r:$wm\Windows.Globalization.winmd" `
    Program.cs MainForm.cs Overlay.cs Support.cs Theme.cs Widgets.cs Preview.cs Ocr.cs TextHistory.cs Updater.cs UpdateWidget.cs
if ($LASTEXITCODE -eq 0) { Write-Host "Built Laqta.exe" }
