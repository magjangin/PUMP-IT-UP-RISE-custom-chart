<#
.SYNOPSIS
  PIURiseCustom 릴리즈 패키징·게시 (게임이 설치된 PC에서 실행 — 빌드에 게임 interop DLL이 필요해 클라우드/CI에서는 불가).

.DESCRIPTION
  1) 버전 일치 확인: mod\PIURiseCustom\Mod.cs 의 Version == CHANGELOG.md 최상단 "## [버전]"
  2) 단위 테스트 tests\PIURiseCustom.Tests (순수 로직 회귀 검사, 2026-12-17)
  3) Release 빌드 (경고를 오류로 취급, 게임 폴더 배포 안 함) + 산출 DLL 파일 버전 == Mod.cs Version 확인 + PIURiseSkeleton 빌드 (v0.3.48)
  4) dist\PIURiseCustom.dll (릴리즈 에셋은 zip이 아니라 DLL 자체, 2026-12-01 규칙) + SHA256 + 릴리즈 노트 초안(dist\release-notes-v<버전>.md)
  -Publish: 위 + main 브랜치·깨끗한 작업 트리·origin/main과 같은지 확인 → 태그 v<버전> 푸시 → gh release create

.EXAMPLE
  .\tools\release.ps1
  .\tools\release.ps1 -Publish
  .\tools\release.ps1 -GamePath "D:\SteamLibrary\steamapps\common\PUMP IT UP RISE"
#>
param(
    [switch]$Publish,
    [string]$GamePath = ""
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

function Fail($msg) { Write-Host "[release] $msg" -ForegroundColor Red; exit 1 }

# 1. 버전
$modCs = Get-Content "mod\PIURiseCustom\Mod.cs" -Raw -Encoding UTF8
if ($modCs -notmatch 'public const string Version = "([0-9]+\.[0-9]+\.[0-9]+)"') { Fail "Mod.cs에서 Version을 찾지 못했습니다." }
$version = $Matches[1]

$changelog = Get-Content "CHANGELOG.md" -Raw -Encoding UTF8
if ($changelog -notmatch '(?m)^## \[([0-9]+\.[0-9]+\.[0-9]+)\]') { Fail "CHANGELOG.md에서 '## [버전]' 항목을 찾지 못했습니다." }
$clVersion = $Matches[1]
if ($clVersion -ne $version) { Fail "버전 불일치: Mod.cs=$version, CHANGELOG.md 최상단=$clVersion" }
$tag = "v$version"
Write-Host "[release] 버전 $version"

# 같은 태그가 이미 있으면 중단 (버전을 먼저 올릴 것)
# Windows PowerShell 5.1 Stop 모드에서 git stderr 출력이 NativeCommandError로 중단되지 않게 Continue로 확인한다
$ErrorActionPreference = "Continue"
git fetch origin --tags --quiet 2>&1 | Out-Host
$fetchTagsExit = $LASTEXITCODE
$ErrorActionPreference = "Stop"
if ($fetchTagsExit -ne 0) { Fail "origin 태그 조회 실패" }
if (git tag --list $tag) { Fail "태그 $tag 가 이미 있습니다. Mod.cs와 CHANGELOG.md의 버전을 먼저 올리세요." }

if ($Publish) {
    $branch = (git rev-parse --abbrev-ref HEAD).Trim()
    if ($branch -ne "main") { Fail "-Publish는 main 브랜치에서만 실행합니다(현재 $branch)." }
    if (git status --porcelain) { Fail "작업 트리가 깨끗하지 않습니다. 커밋하거나 되돌린 뒤 다시 실행하세요." }
    $ErrorActionPreference = "Continue"
    git fetch origin main --quiet 2>&1 | Out-Host
    $fetchMainExit = $LASTEXITCODE
    $ErrorActionPreference = "Stop"
    if ($fetchMainExit -ne 0) { Fail "origin/main 조회 실패" }
    $local = (git rev-parse HEAD).Trim(); $remote = (git rev-parse origin/main).Trim()
    if ($local -ne $remote) { Fail "main이 origin/main과 다릅니다(pull 또는 push 먼저)." }
    if (-not (Get-Command gh -ErrorAction SilentlyContinue)) { Fail "GitHub CLI(gh)가 설치되어 있지 않습니다." }
    $ErrorActionPreference = "Continue"
    gh auth status *> $null
    $ghAuthExit = $LASTEXITCODE
    $ErrorActionPreference = "Stop"
    if ($ghAuthExit -ne 0) { Fail "gh CLI 인증이 만료되었거나 로그인되어 있지 않습니다('gh auth login' 먼저 실행)." }
}

# 2. 단위 테스트 (풀코스 1회차, 2026-12-17) — 게임 interop 없이 도는 순수 로직(텍스트 디코딩·UCS/BMS 파서·PNG 디코더) 회귀 검사.
#    실패하면 DLL을 만들기 전에 멈춘다. 테스트 프로젝트가 없는 옛 체크아웃은 건너뛴다.
$tests = "tests\PIURiseCustom.Tests\PIURiseCustom.Tests.csproj"
if (Test-Path $tests) {
    & dotnet test $tests -c Release --nologo
    if ($LASTEXITCODE -ne 0) { Fail "단위 테스트 실패 (dotnet test $tests)." }
}

# 3. 빌드
$buildArgs = @("build", "mod\PIURiseCustom\PIURiseCustom.csproj", "-c", "Release", "-p:Deploy=false", "-warnaserror")
if ($GamePath) { $buildArgs += "-p:GamePath=$GamePath" }
& dotnet @buildArgs
if ($LASTEXITCODE -ne 0) { Fail "빌드 실패 (경고도 오류로 취급합니다)." }

$dll = "mod\PIURiseCustom\bin\Release\PIURiseCustom.dll"
if (-not (Test-Path $dll)) { Fail "빌드 산출물이 없습니다: $dll" }
# 산출 DLL의 파일 버전이 Mod.cs Version과 같은지 확인한다(v0.3.48, csproj가 Mod.cs에서 읽어 넣음) — 오래된 산출물 게시 방지
$fileVer = (Get-Item $dll).VersionInfo.FileVersion
if (-not $fileVer -or -not $fileVer.StartsWith("$version.")) { Fail "산출 DLL 파일 버전($fileVer)이 Mod.cs 버전($version)과 다릅니다." }

# 읽기 전용 스켈레톤도 같은 interop으로 경고 없이 빌드되고 파일 버전이 맞는지 확인한다(v0.3.48, v0.3.113 확장)
$skeleton = "mod\PIURiseSkeleton\PIURiseSkeleton.csproj"
if (Test-Path $skeleton) {
    $skArgs = @("build", $skeleton, "-c", "Release", "-warnaserror")
    if ($GamePath) { $skArgs += "-p:GamePath=$GamePath" }
    & dotnet @skArgs
    if ($LASTEXITCODE -ne 0) { Fail "PIURiseSkeleton 빌드 실패 (경고도 오류로 취급합니다)." }
    $skDll = "mod\PIURiseSkeleton\bin\Release\PIURiseSkeleton.dll"
    $skCs = Get-Content "mod\PIURiseSkeleton\Mod.cs" -Raw -Encoding UTF8
    if ((Test-Path $skDll) -and ($skCs -match 'public const string Version = "([0-9]+\.[0-9]+\.[0-9]+)"')) {
        $skExpected = $Matches[1]
        $skFileVer = (Get-Item $skDll).VersionInfo.FileVersion
        if (-not $skFileVer -or -not $skFileVer.StartsWith("$skExpected.")) {
            Fail "PIURiseSkeleton 산출 DLL 파일 버전($skFileVer)이 Mod.cs 버전($skExpected)과 다릅니다."
        }
    }
}

# 4. 패키지 — GitHub 릴리즈 에셋은 zip으로 묶지 않고 DLL 파일 자체를 올린다 (2026-12-01 규칙, AGENTS.md 참고)
New-Item -ItemType Directory -Force -Path "dist" | Out-Null
$asset = "dist\PIURiseCustom.dll"
Copy-Item $dll $asset -Force
$sha = (Get-FileHash $asset -Algorithm SHA256).Hash

# 검증 빌드는 SafePatcher.cs 상수에서 읽는다 (문서와 어긋나지 않게)
$sp = Get-Content "mod\PIURiseCustom\SafePatcher.cs" -Raw -Encoding UTF8
$buildId = if ($sp -match 'VerifiedSteamBuildId = "(\d+)"') { $Matches[1] } else { "?" }
$gameVer = if ($sp -match 'VerifiedGameVersion = "([^"]+)"') { $Matches[1] } else { "?" }

# CHANGELOG 해당 항목 본문
$section = [regex]::Match($changelog, "(?ms)^## \[$([regex]::Escape($version))\][^\n]*\n(.*?)(?=^## \[|\z)").Groups[1].Value.Trim()
# 빈 릴리스 노트로 게시하지 않는다(v0.3.48)
if (-not $section) { Fail "CHANGELOG.md의 [$version] 항목 본문이 비어 있습니다." }

$notes = @"
$section

### 설치
PIURiseCustom.dll을 ``<게임>\Mods\``에 복사 (MelonLoader 0.7.5 또는 0.7.3, 검증 빌드 Steam $buildId / 게임 $gameVer)

SHA256 (PIURiseCustom.dll): $sha
"@
$notesPath = "dist\release-notes-$tag.md"
# 지난 버전 노트 초안은 지운다(dist에는 최신 DLL과 이번 노트만 남김, v0.3.35). dist는 .gitignore 대상이라 저장소에는 영향 없음
Get-ChildItem "dist" -Filter "release-notes-v*.md" -ErrorAction SilentlyContinue |
    Where-Object { $_.Name -ne "release-notes-$tag.md" } |
    Remove-Item -Force -ErrorAction SilentlyContinue
# PS 5.1의 Set-Content -Encoding UTF8은 BOM을 붙여 릴리즈 노트 첫 줄 앞에 보이지 않는 문자가 생긴다 → BOM 없는 UTF-8로 쓴다
[System.IO.File]::WriteAllText((Join-Path $root $notesPath), $notes, (New-Object System.Text.UTF8Encoding($false)))
Write-Host "[release] $asset"
Write-Host "[release] SHA256 $sha"
Write-Host "[release] 노트 초안 $notesPath"

if (-not $Publish) {
    Write-Host "[release] 패키지만 만들었습니다. 게시하려면 main에서 -Publish로 다시 실행하세요." -ForegroundColor Yellow
    exit 0
}

# 5. 게시
# Windows PowerShell 5.1은 Stop 모드에서 네이티브 명령의 stderr 출력(git push의 "To https://…" 같은 정상 진행 메시지)을
# 오류로 바꿔 스크립트를 멈춘다(v0.3.5 첫 게시 때 태그만 올라가고 릴리즈 생성 전에 중단됨). 여기부터는 종료 코드로만 판정한다.
$ErrorActionPreference = "Continue"
git tag -a $tag -m "PIURiseCustom $tag"
if ($LASTEXITCODE -ne 0) { Fail "태그 생성 실패" }
git push --quiet origin $tag 2>&1 | Out-Host
if ($LASTEXITCODE -ne 0) { Fail "태그 푸시 실패" }
gh release create $tag $asset --title "PIURiseCustom $tag" --notes-file $notesPath 2>&1 | Out-Host
if ($LASTEXITCODE -ne 0) { Fail "gh release create 실패 (태그 $tag 는 이미 푸시됨)" }
# 게시 직후 에셋이 실제로 올라갔는지 확인한다(v0.3.35). 업로드가 중간에 끊기면 릴리즈만 있고 DLL이 빠진 채 남을 수 있다
$assetNames = gh release view $tag --json assets -q ".assets[].name" 2>$null
if ($LASTEXITCODE -ne 0 -or -not ($assetNames -contains "PIURiseCustom.dll")) {
    Fail "릴리즈 $tag 에 PIURiseCustom.dll 에셋이 보이지 않습니다. 'gh release upload $tag $asset'로 다시 올리세요."
}
# 로컬 백업 원격(local)이 있으면 main과 태그도 같이 올린다
if ((git remote) -contains "local") {
    git push --quiet local main $tag 2>&1 | Out-Host
    if ($LASTEXITCODE -ne 0) { Write-Host "[release] local 원격 푸시 실패(게시는 완료됨)" -ForegroundColor Yellow }
}
Write-Host "[release] 게시 완료: $tag" -ForegroundColor Green
