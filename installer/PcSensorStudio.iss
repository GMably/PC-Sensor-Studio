; Installateur de PC Sensor Studio (Inno Setup 6.3 ou plus récent), compilé par Build-Installer.ps1.
; Installation pour l'utilisateur courant, sans droits administrateur. Les réglages (%APPDATA%\PC Sensor Studio)
; ne sont jamais touchés par une installation ou une mise à jour.

#ifndef AppVersion
  #error Version manquante : lancer Build-Installer.ps1
#endif
#ifndef SourceDir
  #error Dossier de l'application manquant : lancer Build-Installer.ps1
#endif

#define AppName "PC Sensor Studio"
#define ExeName "PcSensorStudio.exe"

[Setup]
; Ne jamais changer cet identifiant : il relie les mises à jour à la version déjà installée.
AppId={{6E0C5C0B-4B7D-4C63-9C0F-7A1E5D2B8F31}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppName}
VersionInfoVersion={#AppVersion}
DefaultDirName={localappdata}\Programs\{#AppName}
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.22000
SetupIconFile=..\src\PcSensorStudio.App\Assets\AppIcon.ico
UninstallDisplayIcon={app}\{#ExeName}
UninstallDisplayName={#AppName}
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes
; L'application ouverte est fermée par CloseInstalledApp, qui ne touche pas une copie lancée depuis un autre dossier.
CloseApplications=no
OutputBaseFilename=PC-Sensor-Studio-Setup-{#AppVersion}

[Languages]
Name: "fr"; MessagesFile: "compiler:Languages\French.isl"

[Tasks]
Name: "desktopicon"; Description: "Créer une icône sur le bureau"; Flags: unchecked

[Dirs]
Name: "{app}"; Flags: uninsalwaysuninstall

[InstallDelete]
; Fichiers d'une version précédente, y compris celle posée par tools\Install-PcSensorStudio.ps1.
Type: files; Name: "{app}\*.dll"
Type: files; Name: "{app}\*.json"
Type: files; Name: "{app}\*.pdb"
Type: files; Name: "{app}\Desinstaller.ps1"

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#ExeName}"; WorkingDir: "{app}"; Comment: "Widgets de bureau pour le monitoring matériel"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#ExeName}"; WorkingDir: "{app}"; Tasks: desktopicon

[Registry]
; Entrée « Applications installées » de l'installation depuis le code source : remplacée par celle de cet installateur.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Uninstall\PCSensorStudio"; ValueType: none; Flags: deletekey dontcreatekey

[Run]
Filename: "{app}\{#ExeName}"; Description: "Ouvrir {#AppName}"; Flags: nowait postinstall skipifsilent
; Mise à jour lancée depuis l'application (AppUpdater.cs) : elle se rouvre à la fin.
Filename: "{app}\{#ExeName}"; Flags: nowait; Check: ReopenRequested

[Code]
const
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  ApprovedKey = 'Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run';
  { Service facultatif de lecture des capteurs, installé depuis les paramètres de l'application (DriverService.cs). }
  ServiceKey = 'SYSTEM\CurrentControlSet\Services\PcSensorStudioSensors';

function ReopenRequested: Boolean;
begin
  Result := ExpandConstant('{param:RELANCER|0}') = '1';
end;

{ Ferme l'application installée si elle est ouverte. Ses réglages sont enregistrés au fil de l'eau : rien n'est perdu. }
procedure CloseInstalledApp;
var
  Locator, Service, Processes, Process: Variant;
  Path: String;
  I: Integer;
  Closed: Boolean;
begin
  Closed := False;
  try
    Locator := CreateOleObject('WbemScripting.SWbemLocator');
    Service := Locator.ConnectServer('.', 'root\CIMV2');
    Processes := Service.ExecQuery('SELECT * FROM Win32_Process WHERE Name = "{#ExeName}"');
    for I := 0 to Processes.Count - 1 do
    begin
      Process := Processes.ItemIndex(I);
      if not VarIsNull(Process.ExecutablePath) then
      begin
        Path := Process.ExecutablePath;
        if CompareText(Path, ExpandConstant('{app}\{#ExeName}')) = 0 then
        begin
          Process.Terminate(0);
          Closed := True;
        end;
      end;
    end;
  except
    Log('Recherche de l''application ouverte impossible : ' + GetExceptionMessage);
  end;

  { Le temps que Windows libère les fichiers du programme. }
  if Closed then
    Sleep(1500);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  CloseInstalledApp;
  Result := '';
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Command: String;
begin
  { Lancement au démarrage de Windows : s'il est activé, il désigne la version installée. }
  if (CurStep = ssPostInstall) and RegQueryStringValue(HKCU, RunKey, '{#AppName}', Command) then
    RegWriteStringValue(HKCU, RunKey, '{#AppName}', '"' + ExpandConstant('{app}\{#ExeName}') + '" --background');
end;

{ Retire le service facultatif, avant les fichiers de l'application : c'est elle qui fournit le programme qui le retire. Windows
  demande une autorisation administrateur. Sans elle, le service reste, mais il ne démarre jamais tout seul. }
procedure RemoveSensorService;
var
  Code: Integer;
  Again: Boolean;
begin
  repeat
    Again := False;
    if RegKeyExists(HKLM, ServiceKey) then
    begin
      if not ShellExec('runas', ExpandConstant('{app}\PcSensorStudio.SensorService.exe'), '--uninstall', '', SW_HIDE, ewWaitUntilTerminated, Code) or (Code <> 0) then
      begin
        Log('Service de lecture des capteurs non retiré : code ' + IntToStr(Code));
        Again := not UninstallSilent and (MsgBox('Le service de lecture des capteurs n''a pas été retiré : Windows demande une autorisation administrateur.' + #13#10#13#10 + 'Réessayer ?', mbConfirmation, MB_YESNO) = IDYES);
      end;
    end;
  until not Again;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Command, Settings: String;
begin
  if CurUninstallStep = usUninstall then
  begin
    CloseInstalledApp;
    RemoveSensorService;
    if RegQueryStringValue(HKCU, RunKey, '{#AppName}', Command) and (Pos(Lowercase(ExpandConstant('{app}')), Lowercase(Command)) > 0) then
    begin
      RegDeleteValue(HKCU, RunKey, '{#AppName}');
      RegDeleteValue(HKCU, ApprovedKey, '{#AppName}');
    end;
  end;

  if (CurUninstallStep = usPostUninstall) and not UninstallSilent then
  begin
    Settings := ExpandConstant('{userappdata}\{#AppName}');
    if DirExists(Settings) and (MsgBox('Supprimer aussi vos réglages, widgets et profils ?' + #13#10#13#10 + 'Si vous répondez Non, ils seront repris à la prochaine installation.', mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES) then
    begin
      DelTree(Settings, True, True, True);
      DelTree(ExpandConstant('{localappdata}\{#AppName}'), True, True, True);
    end;
  end;
end;
