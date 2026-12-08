#define MyAppName "Isshin Asshina"
#ifndef MyAppVersion
  #define MyAppVersion "1.1.0"
#endif
#define MyAppPublisher "Rin-svg"
#define MyAppExeName "IsshinAsshina.App.exe"
#define ScriptDir AddBackslash(SourcePath)

#ifndef PublishDir
  #error "Compile with /DPublishDir=<client publish directory>."
#endif
#ifndef PackageDir
  #error "Compile with /DPackageDir=<installer staging directory>."
#endif
#ifndef OutputDir
  #error "Compile with /DOutputDir=<installer output directory>."
#endif

[Setup]
AppId={{32B10D25-68A9-45FC-AE34-92DA07D4D046}}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={localappdata}\Programs\IsshinAsshina
DefaultGroupName={#MyAppName}
UninstallDisplayIcon={app}\{#MyAppExeName}
LicenseFile={#ScriptDir}License.txt
SetupIconFile={#ScriptDir}..\..\src\IsshinAsshina.App\Assets\IsshinAsshina.ico
OutputDir={#OutputDir}
OutputBaseFilename=IsshinAsshina-Setup-v{#MyAppVersion}
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
WizardStyle=modern
Compression=lzma2
SolidCompression=yes
DisableProgramGroupPage=yes
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "french"; MessagesFile: "compiler:Languages\French.isl"

[Tasks]
Name: "desktopicon"; Description: "Créer un raccourci sur le Bureau"; GroupDescription: "Raccourcis :"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#PackageDir}\Install-IsshinClient.ps1"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PackageDir}\IsshinAsshina-server.cer"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PackageDir}\Installation.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\Isshin Asshina"; Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File ""{app}\Start-IsshinClient.ps1"""; WorkingDir: "{app}"; IconFilename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\Isshin Asshina"; Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File ""{app}\Start-IsshinClient.ps1"""; WorkingDir: "{app}"; IconFilename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\Install-IsshinClient.ps1"" -ApiUrl ""{code:GetApiUrl}"" -InstallDirectory ""{app}"""; StatusMsg: "Vérification d'Ollama et configuration sécurisée de l'API..."; Flags: runhidden waituntilterminated postinstall runasoriginaluser

[Code]
var
  ApiPage: TInputQueryWizardPage;

procedure InitializeWizard;
begin
  ApiPage := CreateInputQueryPage(wpSelectDir,
    'Connexion au serveur Isshin',
    'Adresse HTTPS du serveur central',
    'Saisissez l''URL HTTPS communiquée par votre administrateur réseau.' + #13#10 +
    'Ollama doit être installé sur ce poste avec le modèle llama3.2:1b.');
  ApiPage.Add('URL de l''API (par exemple https://serveur:5080/)', False);
  ApiPage.Values[0] := 'https://';
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var
  ApiUrl: string;
begin
  Result := True;
  if CurPageID = ApiPage.ID then
  begin
    ApiUrl := Trim(ApiPage.Values[0]);
    Result := (Length(ApiUrl) > 8) and
      (CompareText(Copy(ApiUrl, 1, 8), 'https://') = 0) and
      (Pos(' ', ApiUrl) = 0) and
      (Pos('@', ApiUrl) = 0);
    if not Result then
      MsgBox('Saisissez une URL HTTPS valide fournie par votre administrateur.', mbError, MB_OK);
  end;
end;

function GetApiUrl(Param: string): string;
begin
  Result := Trim(ApiPage.Values[0]);
end;
