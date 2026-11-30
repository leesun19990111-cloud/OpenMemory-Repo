# OpenMemory — Windows 및 macOS

Windows에서 열린 프로그램, 탐색기 폴더, 감지 가능한 문서를 기록하고 다시 여는 한국어 WinForms 앱입니다. 창 위치·크기·최대화·최소화 상태를 추가했습니다. 배포 파일은 release/OpenMemory-Setup-2.5.0-x64.exe입니다. 사용 범위는 사용설명서.txt, 실제 검증 범위는 검증결과.md에 구분해 기록합니다.

## macOS 미리보기

macOS 13 이상에서 실행하는 메뉴 막대 앱을 추가했습니다. Apple Silicon과 Intel을 함께 지원합니다. Windows판과 같은 파란 겹친 창 아이콘과 작업 목록 디자인을 사용합니다.

[Mac 설치 파일과 실제 앱 화면](https://github.com/leesun19990111-cloud/OpenMemory-Repo/releases/tag/macos-v3.0.0-preview.1) · [Mac 사용설명서](macos/README.md)

![Mac 앱 실행 화면 · 예시 작업 목록](https://github.com/leesun19990111-cloud/OpenMemory-Repo/releases/download/macos-v3.0.0-preview.1/OpenMemory-macOS-preview.png)

Mac판은 첫 미리보기입니다. 실제 macOS 빌드·단위 검사·앱 실행을 확인했으며, 사용자의 Mac에서 권한을 허용한 Office·Adobe·Finder 복원과 재부팅은 별도 확인이 필요합니다. Apple Developer ID 서명·공증은 없습니다. Revit은 Windows 가상환경에서 Windows판을 사용하세요.

## Windows 배포

[OpenMemory 2.5 설치 파일](release/OpenMemory-Setup-2.5.0-x64.exe) · [사용설명서](사용설명서.txt) · [검증 결과](검증결과.md)

![Windows 앱 실행 화면 · 예시 작업 목록](assets/windows-preview.png)

Windows 10/11 x64, .NET Framework 4.8 이상. 한국어 Inno Setup 6.4.3 마법사로 사용자별 설치·업데이트·제거를 지원합니다. 기본 설치는 Revit 연결을 포함합니다. Adobe 연결은 호환성 검증이 제한된 선택 기능입니다. 설치 EXE는 공인 Authenticode 서명이 없습니다. 개인 세션, 업무 문서, 시험 데이터와 서명 개인 키는 설치 파일에 포함하지 않습니다.

## Revit·AutoCAD 뷰 복원 (Windows 2.5)

- Revit: 문서별 열린 뷰를 고유 식별자로 기록합니다. 열린 탭, 마지막 활성 뷰, 확대·이동 영역과 임시 3D 카메라 방향을 복원합니다. 한 문서당 최대 128개이며 삭제된 뷰·잠긴 3D 방향 등은 결과에 표시합니다. 추가로 열려 있던 뷰를 강제로 닫거나 모델을 저장·동기화하지 않습니다.
- AutoCAD 2024: 새 연결이 도면별 마지막 활성 모형/배치와 현재 뷰의 중심·확대·3D 방향·회전을 기록하고 복원하도록 구현했습니다. 비활성 도면은 마지막으로 선택했을 때의 화면을 보관합니다. 연결이 로드된 후 각 도면 탭을 한 번 선택하고 저장하세요. 전체 분할 뷰포트 배열은 재구성하지 않고, 잠긴 배치 뷰포트의 축척은 변경하지 않습니다.
- AutoCAD 뷰 연결은 **시험 기능**입니다. 실제 AutoCAD 2024가 기동되는 것은 확인했으나 새 연결을 포함한 시험 실행이 응답하지 않아 전체 복원은 확인하지 못했습니다. 다른 CAD 제품·AutoCAD 버전·Mac판의 내부 뷰 복원은 이번 변경의 지원 범위가 아닙니다.
- 설치마법사에서 연결을 설치하고 Revit/AutoCAD를 다음에 다시 시작한 후 **현재 작업 저장**을 새로 눌러야 뷰 정보가 생깁니다. 이전 기록은 계속 열 수 있지만 뷰 정보가 자동으로 추가되지는 않습니다. 추가 기능 로드 확인은 각 앱에서 직접 허용해야 할 수 있습니다.
- 이미 열려 있는 모델도 뷰 정보가 있으면 복원합니다. 마지막 활성 문서는 끝에 처리하며 탭 순서·도킹·타일 배열은 보장하지 않습니다. 미저장 편집 내용은 각 업무 앱에서 먼저 저장하세요.

## 복원 방식

- Office/AutoCAD/한글/Adobe COM, Revit 추가 기능, 선택 Adobe CEP를 통해 감지된 파일 경로를 보관합니다. 연결되지 않은 앱은 제목 보관과 프로그램 실행으로 처리합니다.
- Revit 연결 DLL은 설치 경로에 두고 사용자별 .addin으로 연결합니다. 이미 실행 중인 Revit은 재시작이 필요합니다.
- Adobe CEP는 문서 목록 조회만 수행합니다. 실제 Adobe 앱들의 파일 재열기는 전체 검증하지 않았습니다. Figma 파일 링크 수집은 구현하지 않았습니다.
- 브라우저는 마지막 종료 세션 복원을 요청합니다. 저장 시점 탭 목록은 아닙니다.
- GetWindowPlacement/SetWindowPlacement로 최상위 창을 기록·복원합니다. 작업 영역 좌표를 일관되게 사용하고 모니터가 달라지면 화면 안으로 조정합니다.
- 창 연결은 앱 경로/프로필, 창 클래스, 제목, 폴더 경로를 사용합니다. 같은 실행 중 프로세스는 시작 시각과 HWND도 확인합니다. 애매한 복수 창을 임의로 연결하지 않고 적용 후 위치·크기·상태를 확인합니다.
- 창 배치가 없는 이전 v1/v2 기록도 읽습니다. 새로 저장해야 창 배치가 생깁니다. 위 Revit 뷰 연결을 제외한 앱 내부 탭·도킹 패널·겹침 순서는 대상이 아닙니다.
- 원본 문서를 Save/SaveAs/삭제하지 않습니다. 미저장 내용은 각 앱에서 먼저 저장해야 합니다.

## 구성

| 파일 | 역할 |
|---|---|
| src/Shared.cs | 데이터와 경로 검증, XML, 원자적 기록 |
| src/Desktop.cs / Layout.cs | 앱·폴더 수집, 창 연결·배치 복원 |
| src/Collector.cs / Adobe.cs / RevitBridge.cs | 앱별 문서 연결 |
| src/Engine.cs | 제한 시간 있는 수집, 저장·열기 |
| src/Program.cs / Startup.cs | 목록·트레이·자동 시작 |
| src/Tests.cs / IntegrationTests.cs / LayoutTests.cs | 단위·실제 UI·창 배치 검사 |
| installer/OpenMemory.iss | 한국어 설치·제거·연결 설정 |

## 빌드와 검사

build.ps1은 .NET Framework 컴파일러와 설치된 Revit API/최신 .NET SDK로 dist/OpenMemory-v2.5.0을 만듭니다. Autodesk DLL은 배포하지 않습니다. build-release.ps1은 빌드, Adobe 로컬 서명 검증, 설명서 복사, Inno Setup 6.4.3 컴파일, SHA-256 기록을 수행합니다. 공인 Windows 서명을 대신하지는 않습니다.

- OpenMemory.exe --self-test <새 폴더>
- OpenMemory.exe --layout-test <새 폴더> <Fixture.cs를 컴파일한 전용 EXE>
- OpenMemory.exe --integration <새 폴더> <Fixture.cs를 컴파일한 전용 EXE>
- tests/excel-integration.ps1
- tests/office-documents.ps1 -Kind PowerPoint
- Inno /DTestBuild로 별도 AppId 설치판을 만든 뒤 tests/installer-roundtrip.ps1 -TestBuild

통합 검사는 임시 문서와 별도 세션을 사용합니다. 자동 시작·연결 설정 검사는 현재 사용자 설정을 잠시 바꾸고 복구하므로 운영 중 반복 실행하지 마세요. Word COM 시험은 현재 PC에서 응답 대기가 발생하여 완료하지 못했습니다. 모든 앱 검증이 끝났다는 의미가 아닙니다.

## 창 배치 참고

[Microsoft WINDOWPLACEMENT](https://learn.microsoft.com/en-us/windows/win32/api/winuser/ns-winuser-windowplacement), [SetWindowPlacement](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwindowplacement)

연결 DLL 업데이트를 위해 업무 내용을 직접 저장한 뒤 OpenMemory·Revit·AutoCAD를 종료하고 설치하세요. 설치 후 다시 실행하여 현재 작업 저장을 새로 누르세요.
