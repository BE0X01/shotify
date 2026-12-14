# shotfy

<img src="Assets/shotfy.png" alt="shotfy 아이콘" width="80">

shotfy는 Windows 11용 트레이 캡처 앱입니다.

## 설치

[최신 릴리즈](https://github.com/BE0X01/Shotify/releases/latest)에서 Windows x64 설치 파일을 받으세요. 설치본에 .NET 런타임이 포함되어 있습니다. 기본 설치 경로는 `C:\Program Files\Shotfy`입니다. 다른 위치를 고르면 마지막에 `Shotfy`가 붙습니다. 설치 후 시작 메뉴의 **shotfy**를 실행하면 트레이에서 캡처와 환경설정을 열 수 있습니다.

## 사용법

| 기능 | 기본 단축키 | 동작 |
| --- | --- | --- |
| 전체화면 | Alt + Shift + 1 | 커서가 있는 모니터 한 대를 캡처 |
| 활성 윈도우 | Alt + Shift + 2 | 활성 창의 모양을 유지하면서 캡처 |
| 영역 | Alt + Shift + 3 | 드래그로 선택. Esc 또는 오른쪽 클릭으로 취소 |

- **캡처**에서 카운트다운, 자동 저장, 클립보드 복사, 영역 배경 어둡게, 캡처 종류별 효과음을 설정합니다.
- **윈도우**에서 투명·단색 배경과 그림자를 선택합니다.
- **저장**에서 저장 폴더, JPG·PNG·WebP, 압축 품질과 파일명 규칙을 설정합니다. **무손실**을 켜면 PNG와 WebP를 무손실로 저장하고 JPG는 품질 100으로 저장합니다.
- **단축키**에서 전역 단축키를 변경합니다. Windows 또는 다른 앱이 이미 쓰는 조합은 등록할 수 없습니다.
- **일반**에서 로그인 시 자동 시작, 창을 닫을 때 트레이로 숨기기, 버전 정보를 확인합니다. 앱은 시작 시와 실행 중 12시간마다 최신 공개 릴리즈를 조회합니다. **업데이트 확인**으로 바로 조회하고 새 버전이 있으면 **최신 EXE 다운로드**로 설치 파일을 바로 받을 수 있습니다.

### 캡처 후 편집

**캡처 → 캡처 후 편집기 열기**를 켜면 캡처 직후 편집기가 열립니다. 편집기에서 저장할 때 파일을 쓰고, **클립보드에 자동 복사**를 켰다면 편집한 이미지도 복사합니다.

- 펜과 사각형 테두리는 검정·빨강·파랑·흰색, 무지개 칩의 사용자 지정 색상, 2~16픽셀 굵기 설정을 공유합니다.
- 형광펜은 노란색 직사각형으로 표시하며, 굵기 슬라이더로 높이를 조절합니다.
- **크롭**은 이미지 전체에서 시작합니다. 8개 손잡이로 크기를 조절하거나 가운데를 드래그해 위치를 옮긴 뒤 선택 영역 아래에서 **크롭 적용**을 누릅니다.
- 저장에 성공하면 편집기가 닫힙니다.

| 단축키 | 동작 |
| --- | --- |
| Ctrl + Z | 실행 취소 |
| Ctrl + Y 또는 Ctrl + Shift + Z | 다시 실행 |
| Ctrl + S | 설정한 폴더에 저장 |
| Ctrl + Shift + S | 저장할 폴더 선택 |

### 파일명 규칙

`Y%`와 `YY%`는 각각 4자리, 2자리 연도입니다. `M%`·`D%`·`h%`·`m%`·`s%`는 월·일·시·분·초입니다. `ss%`는 밀리초, `u%`는 유닉스 시간입니다.

`shotfy_YY%M%D%_h%m%s%_n%` → `shotfy_261213_090402_00.png`

확장자는 저장 형식에 맞춰 자동으로 붙습니다. `n%` 번호는 `00`부터 시작하고 같은 이름이 있으면 `01`, `02`, `03` 순으로 증가합니다. `n%` 없이 이름이 겹치면 끝에 `_01`, `_02`, `_03`이 붙습니다. 기존에 입력한 밀리초 토큰은 업데이트 시 `ss%`로 바뀝니다.


## 사용 예시

아래 화면은 Shotfy v1.0.2에서 예시 창을 대상으로 캡처했습니다. 표의 이미지를 누르면 원본 PNG를 볼 수 있습니다.

### 영역 선택과 저장 결과

영역 캡처 단축키를 누르고 필요한 부분을 드래그합니다. 파일로 자동 저장이 켜져 있으면 마우스를 놓을 때 선택한 부분이 저장됩니다.

| 드래그로 영역 선택 | 선택 영역 저장 결과 |
| --- | --- |
| [<img src="docs/screenshots/region-selection.png" alt="어두운 배경 위 점선으로 표시된 선택 영역" width="400">](docs/screenshots/region-selection.png) | [<img src="docs/screenshots/region-result.png" alt="드래그한 영역만 담긴 PNG" width="400">](docs/screenshots/region-result.png) |

### 활성 창을 투명 배경으로 캡처

**윈도우 → 창 바깥 배경 → 투명**을 선택하고 활성 창을 캡처합니다. PNG와 WebP는 둥근 창 모서리 주변의 투명도를 유지합니다.

| 투명 배경 설정 | 활성 창 캡처 결과 |
| --- | --- |
| [<img src="docs/screenshots/window-settings.png" alt="투명 격자무늬가 표시된 창 설정" width="400">](docs/screenshots/window-settings.png) | [<img src="docs/screenshots/transparent-window.png" alt="창 바깥에 투명도가 포함된 활성 창 PNG" width="400">](docs/screenshots/transparent-window.png) |

### 캡처와 파일 저장 설정

**캡처**에서 카운트다운, 클립보드 복사, 자동 저장, 캡처별 소리를 설정할 수 있습니다. **저장**에서는 폴더와 형식을 고르고 파일명이 어떻게 만들어지는지 미리 볼 수 있습니다.

| 캡처 설정 | 저장 형식과 파일명 미리보기 |
| --- | --- |
| [<img src="docs/screenshots/capture-settings.png" alt="카운트다운과 캡처별 효과음 설정" width="400">](docs/screenshots/capture-settings.png) | [<img src="docs/screenshots/save-settings.png" alt="WebP 무손실 선택과 파일명 규칙 미리보기" width="400">](docs/screenshots/save-settings.png) |

## 빌드

Windows에서 .NET 10 SDK로 빌드할 수 있습니다. 설치 파일을 만들려면 [Inno Setup 6](https://jrsoftware.org/inno-setup/downloads)이 필요합니다.

```powershell
dotnet publish .\shotfy.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -o .\release\win-x64
ISCC.exe /DAppVersion=1.0.5 .\installer\shotfy.iss
```

설치 파일은 `release\installer`에 생성됩니다. 직접 게시한 실행 파일을 옮길 때는 함께 생성된 `Assets` 폴더도 옮기세요. 사용자 설정은 `%LOCALAPPDATA%\shotfy\Settings.json`에 저장됩니다.

소스 라이선스는 [MIT](LICENSE)입니다. 공식 설치본에 포함한 **iPhone Screenshot** 효과음의 출처와 사용 조건은 [Quick Sounds](https://quicksounds.com/sound/28324/iphone-screenshot)와 [Standard License](https://quicksounds.com/page/license-agreement)에서 확인할 수 있습니다. 소스에는 직접 합성한 기본 효과음이 포함되어 있습니다.
