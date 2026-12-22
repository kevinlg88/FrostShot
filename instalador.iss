#define Versao GetVersionNumbersString("publicar\FrostShot.exe")
#define Curta Copy(Versao, 1, RPos(".", Versao) - 1)

[Setup]
AppId={{6B0E3B0A-52B7-4B0C-9E0B-3F6D0C8A71F5}
AppName=FrostShot
AppVersion={#Curta}
AppPublisher=Kevin Grandez
AppPublisherURL=https://github.com/kevinlg88/FrostShot
DefaultDirName={localappdata}\Programs\FrostShot
DisableProgramGroupPage=yes
DisableDirPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.18362
OutputDir=saida
OutputBaseFilename=FrostShot-Setup-{#Curta}
SetupIconFile=icone.ico
UninstallDisplayIcon={app}\FrostShot.exe
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=no

[Languages]
Name: "ptbr"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[Tasks]
Name: "inicio"; Description: "Iniciar com o Windows"
Name: "desktop"; Description: "Criar atalho na área de trabalho"; Flags: unchecked

[Files]
Source: "publicar\*"; DestDir: "{app}"; Excludes: "*.pdb"; Flags: recursesubdirs ignoreversion
Source: "LICENCAS-DE-TERCEIROS.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\FrostShot"; Filename: "{app}\FrostShot.exe"
Name: "{userdesktop}\FrostShot"; Filename: "{app}\FrostShot.exe"; Tasks: desktop

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "FrostShot"; ValueData: """{app}\FrostShot.exe"""; Tasks: inicio

[Run]
Filename: "{app}\FrostShot.exe"; Description: "Abrir o FrostShot"; Flags: nowait postinstall

[Code]
procedure Fechar;
var
  Codigo: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM FrostShot.exe', '', SW_HIDE, ewWaitUntilTerminated, Codigo);
  Sleep(500);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Fechar;
  Result := '';
end;

procedure CurUninstallStepChanged(Passo: TUninstallStep);
begin
  if Passo = usUninstall then
  begin
    Fechar;
    RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', 'FrostShot');
  end;
end;
