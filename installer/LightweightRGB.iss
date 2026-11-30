; Inno Setup script for Lightweight RGB: a per-user install that needs no admin rights.
; Built by build.ps1, which passes AppVersion. Paths below are relative to the repository root.
;
; - Adds a Start menu shortcut (and a desktop one only if ticked), plus an uninstaller.
; - Adds nothing to Windows startup: the app asks about that itself the first time it starts.
; - Uninstall closes the app, removes everything it installed and its startup entry,
;   and asks whether to remove the settings too.

#ifndef AppVersion
  #define AppVersion "0.0.0"
#endif

#define AppName "Lightweight RGB"
#define AppExe "LightweightRGB.exe"
#define AppUrl "https://github.com/sudo-csmith/lightweight-rgb"
#define RunValue "LightweightRGB"

[Setup]
AppId={{4E9B7C21-6D3A-4F58-9B0E-2A7C5D1F8E63}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisherURL={#AppUrl}
AppSupportURL={#AppUrl}/issues
AppUpdatesURL={#AppUrl}/releases
DefaultDirName={localappdata}\Programs\LightweightRGB
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableWelcomePage=no
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
SourceDir=..
OutputDir=dist
OutputBaseFilename=LightweightRGB-{#AppVersion}-setup
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=no
VersionInfoVersion={#AppVersion}
VersionInfoProductName={#AppName}
VersionInfoDescription={#AppName} Setup

[Messages]
WelcomeLabel2=This will install [name/ver] for your Windows user account.%n%nLightweight RGB is unofficial software for the Corsair K65 PLUS RGB keyboard. It is not made by, affiliated with or endorsed by Corsair. It sends lighting commands to the keyboard; use it at your own risk.%n%nIt is free software under the MIT License and comes with no warranty.

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "artifacts\package\*"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent; Check: HasDesktopRuntime

[Code]
const
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  { Microsoft's official link for the .NET 10 Desktop Runtime (x64), the same one .NET's own launcher uses.
    It opens Microsoft's download page for the latest 10.0 release, which starts the download automatically. }
  RuntimeUrl = 'https://aka.ms/dotnet-core-applaunch?framework=Microsoft.WindowsDesktop.App&framework_version=10.0.0&arch=x64&rid=win-x64&os=win10&gui=true';

{ True if Microsoft's .NET Desktop Runtime 10 or newer (x64) is installed. }
function HasDesktopRuntime(): Boolean;
var
  FindRec: TFindRec;
  Major: Integer;
begin
  Result := False;
  if FindFirst(ExpandConstant('{commonpf64}\dotnet\shared\Microsoft.WindowsDesktop.App\*'), FindRec) then
  try
    repeat
      if (FindRec.Attributes and FILE_ATTRIBUTE_DIRECTORY) <> 0 then
      begin
        Major := StrToIntDef(Copy(FindRec.Name, 1, Pos('.', FindRec.Name) - 1), 0);
        if Major >= 10 then
          Result := True;
      end;
    until Result or not FindNext(FindRec);
  finally
    FindClose(FindRec);
  end;
end;

{ Closes a running copy properly, so it hands the keyboard back before its files change. }
procedure StopRunningApp();
var
  Exe: String;
  ResultCode: Integer;
begin
  Exe := ExpandConstant('{app}\{#AppExe}');
  if FileExists(Exe) and HasDesktopRuntime() then
    Exec(Exe, '--exit', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;

function InitializeSetup(): Boolean;
var
  ErrorCode: Integer;
begin
  Result := True;
  if not HasDesktopRuntime() and not WizardSilent() then
    if MsgBox('Lightweight RGB needs Microsoft''s free .NET Desktop Runtime 10 (x64), which isn''t installed yet.' + #13#10#13#10 +
              'Download it from Microsoft now? This opens Microsoft''s official .NET 10 Desktop Runtime download page, and the download starts automatically.' + #13#10#13#10 +
              'Setup will continue either way.', mbConfirmation, MB_YESNO) = IDYES then
      ShellExec('open', RuntimeUrl, '', '', SW_SHOWNORMAL, ewNoWait, ErrorCode);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  StopRunningApp();
  Result := '';
end;

function InitializeUninstall(): Boolean;
begin
  StopRunningApp();
  Result := True;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Value, SettingsDir: String;
begin
  if CurUninstallStep = usUninstall then
  begin
    { Remove the "start when I sign in" entry, but only if it points at this installation. }
    if RegQueryStringValue(HKCU, RunKey, '{#RunValue}', Value) then
      if Pos(Lowercase(ExpandConstant('{app}')), Lowercase(Value)) > 0 then
        RegDeleteValue(HKCU, RunKey, '{#RunValue}');
  end;
  if CurUninstallStep = usPostUninstall then
  begin
    SettingsDir := ExpandConstant('{userappdata}\LightweightRGB');
    if DirExists(SettingsDir) then
    begin
      if UninstallSilent() then
        DelTree(SettingsDir, True, True, True)
      else if MsgBox('Also remove your Lightweight RGB settings (colours and effects)?', mbConfirmation, MB_YESNO) = IDYES then
        DelTree(SettingsDir, True, True, True);
    end;
  end;
end;
