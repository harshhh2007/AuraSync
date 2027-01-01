#define AppName "AuraSync"
#ifndef AppVersion
  #define AppVersion "3.2.0"
#endif
#ifndef PublishDir
  #define PublishDir "bin\publish\AuraSync-3.2.0"
#endif
#ifndef InstallerDir
  #define InstallerDir "Release\Installer"
#endif

[Setup]
AppId={{E1BC7F9A-4F52-4C81-8B8E-53A37C0129D2}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=AuraSync
DefaultDirName={localappdata}\Programs\AuraSync
DefaultGroupName=AuraSync
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
OutputDir={#InstallerDir}
OutputBaseFilename=AuraSync_Setup_v{#AppVersion}
SetupIconFile=Assets\AuraSync.ico
UninstallDisplayIcon={app}\AuraSync.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
VersionInfoVersion={#AppVersion}.0

[Tasks]
Name: desktopicon; Description: "Create a desktop shortcut"; GroupDescription: "Additional shortcuts:"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{userprograms}\AuraSync"; Filename: "{app}\AuraSync.exe"; WorkingDir: "{app}"
Name: "{userdesktop}\AuraSync"; Filename: "{app}\AuraSync.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\AuraSync.exe"; Description: "Launch AuraSync"; Flags: nowait postinstall skipifsilent
Filename: "{app}\AuraSync.exe"; WorkingDir: "{app}"; Flags: nowait skipifnotsilent runasoriginaluser; Check: IsAuraSyncUpdate

[Code]
function IsAuraSyncUpdate: Boolean;
begin
  Result := ExpandConstant('{param:AURASYNCUPDATE|0}') = '1';
end;

procedure CurStepChanged(CurStep: TSetupStep);
var Existing: String;
begin
  if CurStep = ssPostInstall then
    if RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'AuraSync', Existing) then
      RegWriteStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'AuraSync', '"' + ExpandConstant('{app}\AuraSync.exe') + '"');
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var Existing: String;
begin
  if CurUninstallStep = usUninstall then
    if RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'AuraSync', Existing) then
      if CompareText(Existing, '"' + ExpandConstant('{app}\AuraSync.exe') + '"') = 0 then
        RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'AuraSync');
end;