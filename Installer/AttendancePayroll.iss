; Optional Inno Setup 6 Script for Attendance & Payroll Management System (Phase 1)
; Build with: "C:\Program Files (x86)\Inno Setup 6\ISCC.exe" AttendancePayroll.iss

#define MyAppName "Attendance & Payroll Management System"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "AttendancePayroll Enterprise"
#define MyAppExeName "AttendancePayroll.Desktop.exe"

[Setup]
AppId={{8F59795B-69EC-4374-A28E-4D3041769888}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={localappdata}\Programs\AttendancePayroll
DefaultGroupName={#MyAppName}
PrivilegesRequired=lowest
OutputDir=D:\Attando\Installer
OutputBaseFilename=AttendancePayroll-InnoSetup-1.0.0
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop shortcut"; GroupDescription: "Additional shortcuts:"

[Files]
Source: "D:\Attando\Installer\Publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Launch {#MyAppName}"; Flags: nowait postinstall skipifsilent
