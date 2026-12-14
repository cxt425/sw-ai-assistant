#define AppExe "SW-AI 过程诊断助手.exe"
#define InteropDll "SolidWorks.Interop.sldworks.dll"

[Setup]
AppId=SW-AI-Assistant
AppName=SW-AI 过程诊断助手
AppVersion=1.3.1
DefaultDirName={localappdata}\Programs\SW-AI Assistant
DefaultGroupName=SW-AI 过程诊断助手
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir=..\..\..\release-output
OutputBaseFilename=SW-AI-Assistant-Setup-win-x64
Compression=lzma2
SolidCompression=yes
UninstallDisplayIcon={app}\{#AppExe}

[Files]
Source: "{#PublishDir}\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PublishDir}\{#AppExe}.config"; DestDir: "{app}"; Flags: skipifsourcedoesntexist
Source: "..\README.md"; DestDir: "{app}"; DestName: "使用说明.md"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "{code:SolidWorksInteropFile}"; DestDir: "{app}"; DestName: "{#InteropDll}"; Flags: external skipifsourcedoesntexist ignoreversion

[Icons]
Name: "{group}\SW-AI 过程诊断助手"; Filename: "{app}\{#AppExe}"; WorkingDir: "{app}"

[Run]
Filename: "{app}\{#AppExe}"; Description: "启动 SW-AI 过程诊断助手"; Flags: nowait postinstall skipifsilent

[Code]
function InteropFromProgId(ProgId: String): String;
var
  Clsid, Server, Candidate: String;
begin
  Result := '';
  if not RegQueryStringValue(HKCR64, ProgId + '\CLSID', '', Clsid) then
    Exit;
  if not RegQueryStringValue(HKCR64, 'CLSID\' + Clsid + '\LocalServer32', '', Server) then
    Exit;
  Server := RemoveQuotes(Trim(Server));
  Candidate := AddBackslash(ExtractFileDir(Server)) + 'api\redist\{#InteropDll}';
  if FileExists(Candidate) then
    Result := Candidate;
end;

function SolidWorksInteropFile(Param: String): String;
var
  Revision: Integer;
begin
  Result := InteropFromProgId('SldWorks.Application');
  if Result <> '' then
    Exit;
  for Revision := 33 downto 27 do
  begin
    Result := InteropFromProgId('SldWorks.Application.' + IntToStr(Revision));
    if Result <> '' then
      Exit;
  end;
  Result := ExpandConstant('{tmp}\missing-{#InteropDll}');
end;