#define AppExe "SW-AI 过程诊断助手.exe"
#define PublishDir "..\bin\Release\net8.0-windows\win-x64\publish"

[Setup]
SetupIconFile=..\assets\SW-AI.ico
AppId=SW-AI-Assistant
AppName=SW-AI 过程诊断助手
AppVersion=1.24.1
DefaultDirName={localappdata}\Programs\SW-AI Assistant
DefaultGroupName=SW-AI 过程诊断助手
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir=..\bin\installer
OutputBaseFilename=SW-AI-Assistant-1.24.1-Setup-win-x64
Compression=lzma2
SolidCompression=yes
UninstallDisplayIcon={app}\{#AppExe}

[Files]
Source: "..\assets\SW-AI.ico"; DestDir: "{app}"; DestName: "SW-AI-CAD-Check.ico"; Flags: ignoreversion
Source: "{#PublishDir}\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}"; DestName: "使用说明.md"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion

[Tasks]
Name: "desktopicon"; Description: "创建桌面快捷方式"; GroupDescription: "快捷方式"

[Icons]
Name: "{autodesktop}\SW-AI 过程诊断助手"; Filename: "{app}\{#AppExe}"; IconFilename: "{app}\SW-AI-CAD-Check.ico"; WorkingDir: "{app}"; Tasks: desktopicon
Name: "{group}\SW-AI 过程诊断助手"; Filename: "{app}\{#AppExe}"; IconFilename: "{app}\SW-AI-CAD-Check.ico"; WorkingDir: "{app}"

[Run]
Filename: "{app}\{#AppExe}"; Description: "启动 SW-AI 过程诊断助手"; Flags: nowait postinstall skipifsilent
