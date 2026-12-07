; Установщик Maktabtuch (Inno Setup 6)
#ifndef AppVersion
  #define AppVersion "0.1.0"
#endif

[Setup]
AppId={{6E1B9A62-7C1F-4C7A-9B53-2C0F4D1A8E71}
AppName=Maktabtuch
AppVersion={#AppVersion}
AppVerName=Maktabtuch {#AppVersion}
AppPublisher=Maktabtuch
DefaultDirName={autopf}\Maktabtuch
DefaultGroupName=Maktabtuch
DisableProgramGroupPage=yes
OutputDir=..\out
OutputBaseFilename=Maktabtuch-Setup-{#AppVersion}
SetupIconFile=..\src\Maktabtuch\Assets\app.ico
UninstallDisplayIcon={app}\Maktabtuch.exe
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=dialog
ChangesAssociations=yes
; Windows 10 (1809) и новее
MinVersion=10.0.17763

[Languages]
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"
; Узбекский (латиница): свой перевод поверх английского, непереведённые редкие сообщения остаются на английском
Name: "uz"; MessagesFile: "compiler:Default.isl,Uzbek.isl"

[INI]
; Программа при запуске берёт язык, выбранный в установщике
Filename: "{app}\install.ini"; Section: "Setup"; Key: "lang"; String: "{language}"; Flags: uninsdeletesection

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Dirs]
; Общая папка лицензии для всех пользователей компьютера
Name: "{commonappdata}\Maktabtuch"; Permissions: users-modify; Flags: uninsneveruninstall

[Icons]
Name: "{group}\Maktabtuch"; Filename: "{app}\Maktabtuch.exe"
Name: "{group}\{cm:UninstallProgram,Maktabtuch}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\Maktabtuch"; Filename: "{app}\Maktabtuch.exe"; Tasks: desktopicon

[Registry]
Root: HKA; Subkey: "Software\Classes\.mkt"; ValueType: string; ValueName: ""; ValueData: "Maktabtuch.Lesson"; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\Maktabtuch.Lesson"; ValueType: string; ValueName: ""; ValueData: "Maktabtuch"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Classes\Maktabtuch.Lesson\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\Maktabtuch.exe,0"
Root: HKA; Subkey: "Software\Classes\Maktabtuch.Lesson\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\Maktabtuch.exe"" ""%1"""
Root: HKA; Subkey: "Software\Classes\.mkttest"; ValueType: string; ValueName: ""; ValueData: "Maktabtuch.Test"; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\Maktabtuch.Test"; ValueType: string; ValueName: ""; ValueData: "Maktabtuch Test"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Classes\Maktabtuch.Test\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\Maktabtuch.exe,0"
Root: HKA; Subkey: "Software\Classes\Maktabtuch.Test\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\Maktabtuch.exe"" ""%1"""
Root: HKA; Subkey: "Software\Classes\.mktgame"; ValueType: string; ValueName: ""; ValueData: "Maktabtuch.Game"; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\Maktabtuch.Game"; ValueType: string; ValueName: ""; ValueData: "Maktabtuch Game"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Classes\Maktabtuch.Game\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\Maktabtuch.exe,0"
Root: HKA; Subkey: "Software\Classes\Maktabtuch.Game\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\Maktabtuch.exe"" ""%1"""
Root: HKA; Subkey: "Software\Classes\.mktkey"; ValueType: string; ValueName: ""; ValueData: "Maktabtuch.License"; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\Maktabtuch.License"; ValueType: string; ValueName: ""; ValueData: "Maktabtuch License"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Classes\Maktabtuch.License\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\Maktabtuch.exe,0"
Root: HKA; Subkey: "Software\Classes\Maktabtuch.License\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\Maktabtuch.exe"" ""%1"""

[Run]
; Разрешаем ученикам подключаться к тесту по Wi-Fi класса
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""Maktabtuch"""; Flags: runhidden; Check: IsAdminInstallMode
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall add rule name=""Maktabtuch"" dir=in action=allow program=""{app}\Maktabtuch.exe"" enable=yes profile=private,domain,public"; Flags: runhidden; Check: IsAdminInstallMode
Filename: "{app}\Maktabtuch.exe"; Description: "{cm:LaunchProgram,Maktabtuch}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""Maktabtuch"""; Flags: runhidden; RunOnceId: "DelFirewall"
