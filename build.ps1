# Builds GermuNotch.exe with the C# compiler that ships with Windows (.NET Framework 4.8, C# 5) - no SDK needed.
param([string]$Out = "$PSScriptRoot\GermuNotch.exe", [string[]]$Sources = (Get-ChildItem "$PSScriptRoot\src\*.cs").FullName)
$fw = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$wm = 'C:\Windows\System32\WinMetadata'
$refs = @("$fw\System.Runtime.WindowsRuntime.dll", "$fw\System.Runtime.dll", "$fw\System.Runtime.InteropServices.WindowsRuntime.dll",
          "$fw\WPF\PresentationFramework.dll", "$fw\WPF\PresentationCore.dll", "$fw\WPF\WindowsBase.dll", "$fw\WPF\System.Speech.dll", "$fw\WPF\UIAutomationClient.dll", "$fw\WPF\UIAutomationTypes.dll", "$fw\WPF\UIAutomationProvider.dll", "$fw\System.Xaml.dll",
          "$PSScriptRoot\Microsoft.Web.WebView2.Core.dll", "$fw\System.Drawing.dll", "$fw\System.Windows.Forms.dll", "$fw\System.Management.dll", "$fw\System.Security.dll", "$fw\Microsoft.VisualBasic.dll", "$fw\System.Net.Http.dll", "$fw\System.Web.Extensions.dll", "$fw\System.IO.Compression.dll", "$fw\System.IO.Compression.FileSystem.dll",
          "$wm\Windows.Foundation.winmd", "$wm\Windows.Data.winmd", "$wm\Windows.Media.winmd", "$wm\Windows.Graphics.winmd", "$wm\Windows.Storage.winmd", "$wm\Windows.Devices.winmd", "$wm\Windows.System.winmd", "$wm\Windows.UI.winmd", "$wm\Windows.ApplicationModel.winmd")
$icon = "$PSScriptRoot\germu.ico"
$args = @('/nologo', '/codepage:65001', '/target:winexe', '/optimize+', "/out:$Out") + ($refs | % { "/r:$_" })
if (Test-Path $icon) { $args += "/win32icon:$icon" }
$args += "/win32manifest:$PSScriptRoot\app.manifest"   # system DPI aware: real pixel coordinates at 125% scaling
& "$fw\csc.exe" @args @Sources
exit $LASTEXITCODE
