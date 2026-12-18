param([switch]$Test)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$fw="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$refs=@('System.ServiceProcess','System.Web.Extensions','System.Web','System.Security','System.Drawing','System.Windows.Forms','System.IO.Compression')|ForEach-Object {"/r:$fw\$_.dll"}
$refs+=@('PresentationFramework','PresentationCore','WindowsBase','System.Xaml')|ForEach-Object {if(Test-Path "$fw\WPF\$_.dll"){"/r:$fw\WPF\$_.dll"}else{"/r:$fw\$_.dll"}}
if($Test){
 & "$fw\csc.exe" /codepage:65001 /nologo /platform:x64 /optimize+ /define:CHECKS /out:..\Checks.exe @refs Profiles.cs Engine.cs Traffic.cs Detection.cs Geo.cs TunnelProtocol.cs TunnelService.cs TunnelClient.cs TunnelSetup.cs /main:Checks Checks.cs
}else{
 & "$fw\csc.exe" /codepage:65001 /nologo /platform:x64 /optimize+ /define:SERVICE /target:exe /out:..\TunnelService.exe @refs Profiles.cs Engine.cs Traffic.cs Detection.cs Geo.cs TunnelProtocol.cs TunnelService.cs
 if($LASTEXITCODE){throw 'Service compilation failed'}
 & "$fw\csc.exe" /codepage:65001 /nologo /platform:x64 /optimize+ /target:winexe /out:..\v2client.exe /resource:Layout.xaml,Layout.xaml /resource:Emoji.zip,Emoji.zip /win32manifest:app.manifest /win32icon:v2client.ico /resource:v2client.ico,app.ico /resource:connected.ico,online.ico @refs Profiles.cs Engine.cs Traffic.cs Detection.cs Geo.cs TunnelProtocol.cs TunnelClient.cs TunnelSetup.cs /resource:..\TunnelService.exe,TunnelService.exe App.cs Desktop.cs Advanced.cs ServerView.cs Live.cs Polish.cs Language.cs RoutingUI.cs Updates.cs
}
if($LASTEXITCODE){throw 'Compilation failed'}


