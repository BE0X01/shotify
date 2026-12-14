# Shotfy

<img src="src/Shotfy/Assets/shotfy.png" alt="Shotfy 아이콘" width="72">

Windows 11용 트레이 캡처 앱입니다. 전체화면, 활성 윈도우, 영역을 캡처하고 PNG·JPG·WebP로 저장하거나 클립보드에 복사할 수 있습니다.

[**최신 Windows x64 설치 파일**](https://github.com/BE0X01/Shotify/releases/latest)

## 설치와 시작

1. 최신 릴리즈에서 `shotfy-setup-<버전>-win-x64.exe`를 받아 실행합니다.
2. 기본 설치 위치는 `C:\Program Files\Shotfy`입니다. 다른 위치를 선택하면 마지막 폴더를 `Shotfy`로 맞춥니다.
3. 시작 메뉴에서 **shotfy**를 실행합니다. 시스템 트레이 아이콘을 왼쪽 클릭하면 환경설정을 열고, 오른쪽 클릭하면 캡처 메뉴를 엽니다.

**환경설정 → 일반**에서 현재 버전과 최신 버전을 확인할 수 있습니다. **업데이트 확인**을 누르고 새 버전이 있다면 **최신 EXE 다운로드**를 선택합니다.

## 캡처

| 기본 단축키 | 캡처 범위 |
| --- | --- |
| `Alt+Shift+1` | 커서가 있는 모니터의 전체화면 |
| `Alt+Shift+2` | 현재 활성 윈도우 |
| `Alt+Shift+3` | 마우스로 드래그한 영역. `Esc` 또는 오른쪽 클릭으로 취소 |

**캡처** 탭에서 자동 저장, 클립보드 복사, 카운트다운, 영역 바깥 어둡게, 캡처 유형별 효과음을 설정합니다. **단축키** 탭에서 기본 조합을 바꿀 수 있습니다.

| 영역 선택 | 선택 영역 저장 결과 |
| --- | --- |
| [<img src="docs/screenshots/region-selection.png" width="420" alt="점선으로 표시한 영역 선택">](docs/screenshots/region-selection.png) | [<img src="docs/screenshots/region-result.png" width="420" alt="선택한 부분만 저장한 이미지">](docs/screenshots/region-result.png) |

### 창 바깥을 투명하게 캡처

**윈도우 → 창 바깥 배경 → 투명**을 고르고 PNG 또는 WebP로 저장하면 창 바깥과 둥근 모서리의 투명도가 유지됩니다. 투명 배경일 때 그림자를 추가할 수 있습니다. JPG는 투명 영역을 지정한 배경색으로 채웁니다.

| 윈도우 설정 | 투명 PNG 결과 |
| --- | --- |
| [<img src="docs/screenshots/window-settings.png" width="390" alt="창 배경의 투명 및 단색 설정">](docs/screenshots/window-settings.png) | [<img src="docs/screenshots/transparent-window.png" width="420" alt="둥근 모서리와 투명 배경을 유지한 창 캡처">](docs/screenshots/transparent-window.png) |

## 캡처 후 편집

**캡처 → 캡처 후 편집기 열기**를 켜면 자동 저장을 미루고 편집기를 엽니다. 펜과 사각형 테두리는 색과 굵기를 공유하고, 형광펜은 고정 노란색으로 표시합니다. 크롭은 이미지 전체에서 시작합니다. 손잡이로 크기를 조절하거나 가운데를 끌어 이동한 뒤, 선택 영역 아래에서 **크롭 적용** 또는 **크롭 취소**를 누릅니다.

[<img src="docs/screenshots/editor-crop.png" width="680" alt="형광펜과 사각형을 그린 뒤 크롭을 선택한 편집기">](docs/screenshots/editor-crop.png)

| 편집기 단축키 | 동작 |
| --- | --- |
| `Ctrl+Z` | 실행 취소 |
| `Ctrl+Y` 또는 `Ctrl+Shift+Z` | 다시 실행 |
| `Ctrl+S` | 환경설정의 저장 폴더에 저장 |
| `Ctrl+Shift+S` | 다른 저장 폴더 선택 |

저장에 성공하면 편집기가 닫힙니다. **클립보드에 자동 복사**를 켰다면 저장할 때 편집한 이미지도 복사합니다.

## 저장 형식과 파일명

**저장** 탭에서 저장 폴더, 이미지 형식, 압축 품질을 고릅니다. **무손실**을 켜면 WebP는 무손실로, JPG는 품질 100으로 저장합니다. PNG는 항상 무손실입니다.

| 캡처 설정 | 저장 설정 |
| --- | --- |
| [<img src="docs/screenshots/capture-settings.png" width="390" alt="카운트다운, 클립보드 복사, 캡처 후 편집기 열기 설정">](docs/screenshots/capture-settings.png) | [<img src="docs/screenshots/save-settings.png" width="390" alt="새 파일명 규칙과 WebP 무손실 저장 설정">](docs/screenshots/save-settings.png) |

| 파일명 토큰 | 의미 |
| --- | --- |
| `Y%`, `YY%` | 연도 4자리, 연도 2자리 |
| `M%`, `D%` | 월, 일 |
| `h%`, `m%`, `s%` | 시, 분, 초 |
| `ss%`, `u%` | 밀리초, 유닉스 시간 |
| `n%` | 파일 번호. `00`부터 시작하고 이름이 겹치면 `01`, `02` 순으로 증가 |

예를 들어 `shotfy_YY%M%D%_h%m%s%_n%`은 `shotfy_261215_090402_00.webp`로 저장됩니다. 확장자는 선택한 이미지 형식에 맞춰 붙습니다. `n%` 없이 이름이 겹치면 파일명 끝에 `_01`부터 붙습니다.

## 설치 파일과 데이터 위치

| 위치 | 내용 |
| --- | --- |
| 선택한 설치 폴더의 `shotfy.exe` | 앱과 .NET 런타임이 포함된 실행 파일 |
| 설치 폴더의 `Assets` | 아이콘, 알림 이미지 등 리소스 |
| 설치 폴더의 `unins000.exe`, `unins000.dat` | 제거 프로그램과 제거에 필요한 설치 기록 |
| `%LOCALAPPDATA%\shotfy\Settings.json` | 현재 Windows 사용자의 설정 |
| `%TEMP%\.net\shotfy` | 실행 시 .NET이 꺼내 쓰는 네이티브 DLL 캐시 |
| 환경설정에서 지정한 저장 폴더 | 캡처 이미지 |

단일 파일 배포에서 DLL을 임시 폴더에 푸는 동작은 [.NET 단일 파일 배포 문서](https://learn.microsoft.com/en-us/dotnet/core/deploying/single-file/overview#native-libraries)에 설명되어 있습니다.

위 화면은 **Shotfy v1.0.5**의 설정과 편집기로 예제 창을 작업해 캡처했습니다. 이미지를 누르면 원본 PNG를 볼 수 있습니다.

## 소스와 라이선스

소스는 [`src/Shotfy`](src/Shotfy), 설치 스크립트는 [`installer`](installer)에 있습니다. [빌드 안내](docs/build.md) · [MIT 라이선스](LICENSE)
