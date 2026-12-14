#ifndef AppVersion
    #error AppVersion must match the .NET project version.
#endif
#ifndef PayloadDir
    #define PayloadDir "..\release\win-x64"
#endif

[Setup]
AppId={{F2A75B4F-5710-49D6-B93C-9EA13D2A6B51}
AppName=shotfy
AppVersion={#AppVersion}
AppPublisher=BE0X01
AppPublisherURL=https://github.com/BE0X01/Shotify
AppUpdatesURL=https://github.com/BE0X01/Shotify/releases/latest
DefaultDirName={commonpf64}\Shotfy
AppendDefaultDirName=no
DisableDirPage=no
UsePreviousAppDir=no
DefaultGroupName=shotfy
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.22000
SetupIconFile=..\src\Shotfy\Assets\shotfy.ico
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
Source: "{#PayloadDir}\shotfy.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PayloadDir}\Assets\*"; DestDir: "{app}\Assets"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\shotfy"; Filename: "{app}\shotfy.exe"; WorkingDir: "{app}"; AppUserModelID: "BE0X01.Shotfy"; IconFilename: "{app}\Assets\shotfy.ico"

[Run]
Filename: "{app}\shotfy.exe"; Description: "shotfy 실행"; Flags: nowait postinstall skipifsilent

[Code]
function ShotfyDirectory(SelectedPath: String): String;
var
    CleanPath: String;
    LastFolder: String;
begin
    CleanPath := Trim(SelectedPath);
    if CleanPath = '' then
    begin
        Result := ExpandConstant('{commonpf64}\Shotfy');
        Exit;
    end;

    CleanPath := RemoveBackslashUnlessRoot(CleanPath);
    LastFolder := ExtractFileName(CleanPath);
    if CompareText(LastFolder, 'Shotfy') = 0 then
        Result := Copy(CleanPath, 1, Length(CleanPath) - Length(LastFolder)) + 'Shotfy'
    else
        Result := AddBackslash(CleanPath) + 'Shotfy';
end;

procedure BrowseShotfyDirectory(Sender: TObject);
var
    SelectedPath: String;
begin
    SelectedPath := WizardDirValue;
    if not DirExists(SelectedPath) then
        SelectedPath := ExtractFileDir(SelectedPath);
    if BrowseForFolder(SetupMessage(msgBrowseDialogTitle), SelectedPath, False) then
        WizardForm.DirEdit.Text := ShotfyDirectory(SelectedPath);
end;

procedure InitializeWizard;
begin
    WizardForm.DirBrowseButton.OnClick := @BrowseShotfyDirectory;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
    if CurPageID = wpSelectDir then
        WizardForm.DirEdit.Text := ShotfyDirectory(WizardDirValue);
    Result := True;
end;
