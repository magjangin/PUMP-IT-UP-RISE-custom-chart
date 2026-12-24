<#
.SYNOPSIS
  게임 시작이 느릴 때: 디스크에 흩어져 써진 큰 데이터 파일을 한 덩어리로 다시 씁니다(내용은 그대로).

.DESCRIPTION
  Steam 업데이트는 큰 파일을 조각조각 채워 넣는 방식으로 새로 만들어, 하드디스크에서는 읽는 속도가 크게 떨어질 수 있습니다.
  이 게임은 첫 장면을 띄우기 전에 데이터 2.7GB를 읽기 때문에 그 차이가 그대로 기다리는 시간이 됩니다
  (2026-12-24 실측: sharedassets0.assets.resS가 43MB/s → 다시 쓴 뒤 153MB/s).

  파일마다 앞부분을 실제로 읽어 속도를 재고, 기준보다 느린 것만 다시 씁니다. 새 파일은 디스크에서 다시 읽어
  원본과 SHA-256이 같은지 확인한 뒤에만 바꿉니다. SSD에 설치했다면 필요 없습니다.
  Steam이 게임을 업데이트하면 다시 느려질 수 있으니 그때 한 번 더 실행하세요.

.EXAMPLE
  .\tools\rewrite-slow-files.ps1             # 느린 파일만 다시 쓰기
  .\tools\rewrite-slow-files.ps1 -CheckOnly  # 속도만 재기
#>
[CmdletBinding()]
param(
    [string]$GameDir = 'H:\steam\steamapps\common\PUMP IT UP RISE',
    [int]$MinFileMB = 300,
    [int]$SlowBelowMBps = 100,
    [switch]$CheckOnly
)
$ErrorActionPreference = 'Stop'
$noBuffering = [IO.FileOptions]0x20000000   # 이 옵션으로 열면 Windows가 그 파일의 메모리 캐시를 비워, 다음 읽기가 디스크에서 일어난다

function Open-Read([string]$path, [IO.FileOptions]$options = [IO.FileOptions]::SequentialScan) {
    return [IO.FileStream]::new($path, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]::Read, 4096, $options)
}

function Clear-FileCache([string]$path) {
    (Open-Read $path $noBuffering).Dispose()
}

function Measure-ReadSpeed([string]$path, [int]$mb = 192) {
    Clear-FileCache $path
    $fs = Open-Read $path
    try {
        $buf = New-Object byte[] (8MB); $total = 0L; $sw = [Diagnostics.Stopwatch]::StartNew()
        while ($total -lt $mb * 1MB -and ($n = $fs.Read($buf, 0, $buf.Length)) -gt 0) { $total += $n }
        return [math]::Round($total / 1MB / [math]::Max(0.001, $sw.Elapsed.TotalSeconds))
    }
    finally { $fs.Dispose() }
}

function Get-Sha256([string]$path) {
    $sha = [Security.Cryptography.SHA256]::Create()
    $fs = Open-Read $path
    try { return [BitConverter]::ToString($sha.ComputeHash($fs)) } finally { $fs.Dispose(); $sha.Dispose() }
}

if (-not (Test-Path -LiteralPath $GameDir)) { throw "게임 폴더가 없습니다: $GameDir" }
$running = Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.Path -and $_.Path.StartsWith($GameDir + '\', [StringComparison]::OrdinalIgnoreCase) }
if ($running) { throw "게임이 켜져 있습니다: $($running.ProcessName -join ', '). 끈 뒤 다시 실행하세요." }

$files = Get-ChildItem -LiteralPath $GameDir -Recurse -File | Where-Object { $_.Length -ge $MinFileMB * 1MB } | Sort-Object Length -Descending
$fast = 0
foreach ($file in $files) {
    # 지난번에 중단돼 남은 임시 파일은 건너뛴다
    if ($file.Name -like '*.rewrite-tmp' -or $file.Name -like '*.rewrite-old') { continue }
    $before = Measure-ReadSpeed $file.FullName
    $label = '{0} ({1:N0}MB)' -f $file.Name, ($file.Length / 1MB)
    if ($before -ge $SlowBelowMBps) { $fast++; Write-Verbose "빠름 $label : ${before}MB/s"; continue }
    if ($CheckOnly) { Write-Host "느림   $label : ${before}MB/s" -ForegroundColor Yellow; continue }

    $drive = New-Object IO.DriveInfo($file.FullName.Substring(0, 1))
    if ($drive.AvailableFreeSpace -lt $file.Length * 2) { Write-Host "건너뜀 $label : 디스크 여유 공간이 부족합니다" -ForegroundColor Yellow; continue }

    $tmp = $file.FullName + '.rewrite-tmp'
    $old = $file.FullName + '.rewrite-old'
    $sha = [Security.Cryptography.SHA256]::Create()
    try {
        $in = Open-Read $file.FullName
        try {
            $out = [IO.FileStream]::new($tmp, [IO.FileMode]::Create, [IO.FileAccess]::Write, [IO.FileShare]::None, 4096, [IO.FileOptions]::SequentialScan)
            try {
                $out.SetLength($file.Length)   # 자리를 한 번에 잡아야 한 덩어리로 써진다
                $buf = New-Object byte[] (16MB)
                while (($n = $in.Read($buf, 0, $buf.Length)) -gt 0) {
                    $out.Write($buf, 0, $n)
                    [void]$sha.TransformBlock($buf, 0, $n, $null, 0)
                }
                [void]$sha.TransformFinalBlock($buf, 0, 0)
                $out.Flush($true)
            }
            finally { $out.Dispose() }
        }
        finally { $in.Dispose() }

        # 방금 쓴 파일은 백신 검사 등이 붙잡고 있어 캐시가 안 비워질 수 있다. 터무니없이 빠르면 잠깐 뒤 다시 잰다.
        for ($try = 0; $try -lt 5; $try++) {
            $after = Measure-ReadSpeed $tmp
            if ($after -lt 1000) { break }
            Start-Sleep -Seconds 2
        }
        if ($after -le $before) { Write-Host "그대로 $label : 다시 써도 ${after}MB/s라 바꾸지 않았습니다"; continue }
        Clear-FileCache $tmp
        if ((Get-Sha256 $tmp) -ne [BitConverter]::ToString($sha.Hash)) { throw "$label : 다시 쓴 파일이 원본과 다릅니다. 원본은 그대로 두었습니다." }

        (Get-Item -LiteralPath $tmp).LastWriteTimeUtc = $file.LastWriteTimeUtc
        [IO.File]::Replace($tmp, $file.FullName, $old)
        Remove-Item -LiteralPath $old -Force
        Write-Host "완료   $label : ${before} → ${after}MB/s" -ForegroundColor Green
    }
    finally {
        $sha.Dispose()
        if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp -Force }
    }
}
Write-Host "확인한 파일 $(@($files).Count)개 중 빠른 것 ${fast}개(기준 ${SlowBelowMBps}MB/s)"
