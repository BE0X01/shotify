# Shotfy 빌드

Windows에서 .NET 10 SDK가 필요합니다. 저장소 루트의 `Shotfy.slnx`를 열거나 아래 명령을 실행합니다.

```powershell
dotnet build .\Shotfy.slnx
```

Windows x64용 설치 파일을 만들려면 [Inno Setup 6](https://jrsoftware.org/isinfo.php)을 설치하고 저장소 루트에서 실행합니다. `AppVersion`은 [프로젝트](../src/Shotfy/shotfy.csproj)의 버전에 맞춥니다.

```powershell
dotnet publish .\src\Shotfy\shotfy.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -o .\release\win-x64
ISCC.exe /DAppVersion=1.0.5 .\installer\shotfy.iss
```

설치 파일은 `release\installer`에 생성됩니다. 직접 게시한 실행 파일을 옮길 때는 함께 생성된 `Assets` 폴더를 옮깁니다.

공식 설치본의 **iPhone Screenshot** 효과음은 [Quick Sounds](https://quicksounds.com/sound/28324/iphone-screenshot)에서 제공하며 [Standard License](https://quicksounds.com/page/license-agreement)가 적용됩니다. 이 저장소에는 직접 합성한 기본 효과음이 포함되어 있습니다.
