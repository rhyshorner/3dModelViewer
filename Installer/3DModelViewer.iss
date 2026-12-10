#ifndef ReleaseVersion
  #error Run Installer\Build-Release.ps1 to set the release version and stage the runtime files.
#endif
#ifndef StageDirectory
  #error Run Installer\Build-Release.ps1 to stage the runtime files.
#endif

#define AppName "3D Model Viewer"
#define EditionName "3D Model Viewer (Personal)"
#define AppExe "3dModelViewer.exe"
#define ModelProgId "3dModelViewer.Personal.Model.7295A90E"

; Only a fresh self-contained publish produced by Build-Release.ps1 is supported.
#if !FileExists(StageDirectory + "\3dModelViewer.runtimeconfig.json") || !FileExists(StageDirectory + "\coreclr.dll") || !FileExists(StageDirectory + "\PresentationFramework.dll")
  #error StageDirectory must contain the self-contained .NET WPF publish output.
#endif

[Setup]
AppId={{7295A90E-1584-49A4-9743-A427B2F7E298}
AppName={#EditionName}
AppVersion={#ReleaseVersion}
VersionInfoVersion={#ReleaseVersion}.0
VersionInfoProductVersion={#ReleaseVersion}
VersionInfoProductTextVersion={#ReleaseVersion}
VersionInfoDescription={#AppName} Setup
VersionInfoProductName={#AppName}
AppMutex=3dModelViewer.Personal.{{7295A90E-1584-49A4-9743-A427B2F7E298}
DefaultDirName={localappdata}\Programs\3dModelViewer-Personal
DefaultGroupName={#EditionName}
DisableDirPage=auto
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
MinVersion=10.0
ArchitecturesAllowed=x64os and not arm64
ArchitecturesInstallIn64BitMode=x64os
WizardStyle=modern
SetupIconFile=..\Assets\Viewer.ico
WizardSmallImageFile=..\Assets\Viewer.png
UninstallDisplayIcon={app}\{#AppExe}
CloseApplications=yes
RestartApplications=no
ChangesAssociations=yes
Compression=lzma2
SolidCompression=yes
OutputBaseFilename=3DModelViewer-Setup-{#ReleaseVersion}

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop shortcut"
Name: "openwith"; Description: "Add 3D Model Viewer (Personal) to &Open with for GLB, glTF, STL and OBJ"; Flags: unchecked

[Files]
Source: "{#StageDirectory}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{userprograms}\{#EditionName}"; Filename: "{app}\{#AppExe}"; WorkingDir: "{app}"
Name: "{userdesktop}\{#EditionName}"; Filename: "{app}\{#AppExe}"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; WorkingDir: "{app}"; Description: "&Launch {#AppName}"; Flags: nowait postinstall skipifsilent unchecked

[Registry]
; Only the viewer's own ProgID and named OpenWithProgids values are changed.
Root: HKCU; Subkey: "Software\Classes\{#ModelProgId}"; ValueType: string; ValueData: "{#EditionName} model"; Flags: uninsdeletekey; Tasks: openwith
Root: HKCU; Subkey: "Software\Classes\{#ModelProgId}\DefaultIcon"; ValueType: string; ValueData: """{app}\{#AppExe}"",0"; Tasks: openwith
Root: HKCU; Subkey: "Software\Classes\{#ModelProgId}\shell\open\command"; ValueType: string; ValueData: """{app}\{#AppExe}"" ""%1"""; Tasks: openwith
Root: HKCU; Subkey: "Software\Classes\{#ModelProgId}"; ValueType: none; Flags: deletekey dontcreatekey; Tasks: not openwith

Root: HKCU; Subkey: "Software\Classes\.glb\OpenWithProgids"; ValueType: string; ValueName: "{#ModelProgId}"; ValueData: ""; Flags: uninsdeletevalue uninsdeletekeyifempty; Tasks: openwith
Root: HKCU; Subkey: "Software\Classes\.gltf\OpenWithProgids"; ValueType: string; ValueName: "{#ModelProgId}"; ValueData: ""; Flags: uninsdeletevalue uninsdeletekeyifempty; Tasks: openwith
Root: HKCU; Subkey: "Software\Classes\.stl\OpenWithProgids"; ValueType: string; ValueName: "{#ModelProgId}"; ValueData: ""; Flags: uninsdeletevalue uninsdeletekeyifempty; Tasks: openwith
Root: HKCU; Subkey: "Software\Classes\.obj\OpenWithProgids"; ValueType: string; ValueName: "{#ModelProgId}"; ValueData: ""; Flags: uninsdeletevalue uninsdeletekeyifempty; Tasks: openwith
Root: HKCU; Subkey: "Software\Classes\.glb\OpenWithProgids"; ValueType: none; ValueName: "{#ModelProgId}"; Flags: deletevalue dontcreatekey; Tasks: not openwith
Root: HKCU; Subkey: "Software\Classes\.gltf\OpenWithProgids"; ValueType: none; ValueName: "{#ModelProgId}"; Flags: deletevalue dontcreatekey; Tasks: not openwith
Root: HKCU; Subkey: "Software\Classes\.stl\OpenWithProgids"; ValueType: none; ValueName: "{#ModelProgId}"; Flags: deletevalue dontcreatekey; Tasks: not openwith
Root: HKCU; Subkey: "Software\Classes\.obj\OpenWithProgids"; ValueType: none; ValueName: "{#ModelProgId}"; Flags: deletevalue dontcreatekey; Tasks: not openwith

[Code]
function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if FileExists(ExpandConstant('{app}\3dViewer_3-5.exe')) then
    Result := 'This folder contains the legacy viewer. Choose a separate folder for 3D Model Viewer (Personal).';
end;
