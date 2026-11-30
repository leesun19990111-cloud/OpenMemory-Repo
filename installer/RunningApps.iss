{ Read-only preflight. Never close, kill or restart a business application. }
var RunningAppsPage: TOutputMsgMemoWizardPage;

function InstallerProcessId(): Cardinal;
  external 'GetCurrentProcessId@kernel32.dll stdcall';
function ProcessSessionId(ProcessId: Cardinal; var SessionId: Cardinal): Boolean;
  external 'ProcessIdToSessionId@kernel32.dll stdcall';

function BlockingAppLabel(Name: String): String;
begin
  Name := Lowercase(Name);
  Result := '';
  if Name = 'openmemory.exe' then Result := 'OpenMemory'
  else if (Name = 'revit.exe') and (WizardIsComponentSelected('revit') or DirExists(ExpandConstant('{app}\RevitBridge'))) then Result := 'Autodesk Revit'
  else if (Name = 'acad.exe') and WizardIsComponentSelected('cad') then Result := 'AutoCAD'
  else if WizardIsComponentSelected('adobe') then begin
    if Name = 'photoshop.exe' then Result := 'Adobe Photoshop'
    else if Name = 'illustrator.exe' then Result := 'Adobe Illustrator'
    else if Name = 'adobe premiere pro.exe' then Result := 'Adobe Premiere Pro'
    else if Name = 'afterfx.exe' then Result := 'Adobe After Effects'
    else if Name = 'indesign.exe' then Result := 'Adobe InDesign';
  end;
end;

function RunningAppMessage(): String;
var Locator, Services, Processes, Item: Variant;
    I: Integer; SessionId: Cardinal; Name, Apps: String;
#ifdef TestBuild
    Path: String;
#endif
begin
  Result := ''; Apps := '';
  try
    if not ProcessSessionId(InstallerProcessId(), SessionId) then RaiseException('로그인 세션 확인 실패');
    Locator := CreateOleObject('WbemScripting.SWbemLocator');
    Services := Locator.ConnectServer('', 'root\CIMV2');
    Processes := Services.ExecQuery('SELECT Name, ProcessId, ExecutablePath FROM Win32_Process WHERE SessionId=' + IntToStr(SessionId));
    for I := 0 to Processes.Count - 1 do begin
      Item := Processes.ItemIndex(I);
      Name := BlockingAppLabel(Item.Name);
#ifdef TestBuild
      { Fixture installers inspect only their own disposable installation directory. }
      if Name <> '' then begin
        try Path := Item.ExecutablePath; except Path := ''; end;
        if Pos(Lowercase(AddBackslash(ExpandConstant('{app}'))), Lowercase(Path)) <> 1 then Name := '';
      end;
#endif
      if Name <> '' then Apps := Apps + '• ' + Name + ' (PID ' + IntToStr(Item.ProcessId) + ')' + #13#10;
    end;
    if Apps <> '' then Result := '다음 프로그램이 설치할 파일이나 문서 연결을 사용 중일 수 있습니다.' + #13#10#13#10 + Apps + #13#10 +
      '1. 각 프로그램에서 작업 중인 문서를 저장해 주세요.' + #13#10 +
      '2. 위 프로그램을 완전히 종료해 주세요.' + #13#10 +
      '   OpenMemory는 숨겨진 아이콘 우클릭 → OpenMemory 종료를 선택하세요.' + #13#10 +
      '3. 아래 [다시 확인]을 누르면 설치를 계속할 수 있습니다.' + #13#10#13#10 +
      '설치마법사는 프로그램을 강제로 종료하지 않습니다.';
  except
    Result := '실행 중인 프로그램을 확인하지 못했습니다.' + #13#10 +
      'OpenMemory와 설치할 연결의 CAD·Revit·Adobe 앱을 저장 후 종료하고 [다시 확인]을 눌러 주세요.' + #13#10 + GetExceptionMessage;
  end;
  if Result <> '' then Log('OpenMemory preflight: ' + Result);
end;

function UpdateRunningAppsPage(): Boolean;
var Message: String;
begin
  Message := RunningAppMessage(); Result := Message = '';
  if Result then begin
    RunningAppsPage.RichEditViewer.Lines.Text := '확인 완료. 설치를 진행할 수 있습니다.';
    RunningAppsPage.SubCaptionLabel.Caption := '아래 버튼을 눌러 설치를 시작하세요.';
    WizardForm.NextButton.Caption := '설치 진행';
  end else begin
    RunningAppsPage.RichEditViewer.Lines.Text := Message;
    RunningAppsPage.SubCaptionLabel.Caption := '문서를 저장하고 아래에 표시된 프로그램을 종료해 주세요.';
    WizardForm.NextButton.Caption := '다시 확인';
  end;
end;

procedure InitializeWizard();
begin
  RunningAppsPage := CreateOutputMsgMemoPage(wpReady, '실행 중인 프로그램 확인',
    '안전하게 업데이트할 수 있도록 관련 프로그램을 확인합니다.',
    '문서를 저장하고 아래에 표시된 프로그램을 종료해 주세요.', '');
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if CurPageID = wpSelectTasks then LoadStartupTaskPreference();
  if CurPageID = RunningAppsPage.ID then UpdateRunningAppsPage();
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if CurPageID = RunningAppsPage.ID then Result := UpdateRunningAppsPage();
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  LoadStartupTaskPreference();
  { Also protects silent installation and catches apps launched after the check page. }
  Result := RunningAppMessage();
  if WizardSilent and (Result <> '') then
    StringChangeEx(Result, '아래 [다시 확인]을 누르면', '설치마법사를 다시 실행하면', True);
end;
