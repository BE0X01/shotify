#ifndef AppVersion
    #error AppVersion must match the .NET project version.
#endif

[Setup]
AppId={{F2A75B4F-5710-49D6-B93C-9EA13D2A6B51}
AppName=shotfy
AppVersion={#AppVersion}
AppPublisher=BE0X01
AppPublisherURL=https://github.com/BE0X01/Shotify
AppUpdatesURL=https://github.com/BE0X01/Shotify/releases/latest
DefaultDirName={localappdata}\Programs\shotfy
DefaultGroupName=shotfy
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.22000
SetupIconFile=..\Assets\shotfy.ico
UninstallDisplayIcon={app}\shotfy.exe
OutputDir=..\release\installer
OutputBaseFilename=shotfy-setup-{#AppVersion}-win-x64
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
AppMutex=Local\shotfy

[Languages]
Name: "korean"; MessagesFile: "compiler:Languages\Korean.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Files]
Source: "..\release\win-x64\shotfy.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\release\win-x64\Assets\*"; DestDir: "{app}\Assets"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\shotfy"; Filename: "{app}\shotfy.exe"; WorkingDir: "{app}"

[Run]
Filename: "{app}\shotfy.exe"; Description: "shotfy 실행"; Flags: nowait postinstall skipifsilent
