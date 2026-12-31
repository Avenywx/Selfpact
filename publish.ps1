param(
    [string]$Runtime = "win-x64",
    [string]$Output = "dist",
    [switch]$SkipInstaller
)

# Builds the self-contained single-file executable, copies license and notice files next to it,
# and builds the Inno Setup installer (setup.exe) when Inno Setup 6 is available.

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$out = Join-Path $root $Output

if (Test-Path $out) {
    Remove-Item (Join-Path $out "*.pdb") -Force -ErrorAction SilentlyContinue
}

dotnet publish (Join-Path $root "src/FiveHourLimit.App/FiveHourLimit.App.csproj") `
    -c Release `
    -r $Runtime `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:DebugType=embedded `
    -o $out

Copy-Item (Join-Path $root "LICENSE"), (Join-Path $root "COPYRIGHT"), (Join-Path $root "THIRD_PARTY_NOTICES.md"),
    (Join-Path $root "PRIVACY.md"), (Join-Path $root "README.md"), (Join-Path $root "README.zh-CN.md") -Destination $out

Copy-Item (Join-Path $root "licenses") -Destination (Join-Path $out "licenses") -Recurse -Force

Write-Host "Published portable exe to $out"

if (-not $SkipInstaller) {
    $candidates = @(
        (Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 6\ISCC.exe"),
        (Join-Path ${env:ProgramFiles(x86)} "Inno Setup 6\ISCC.exe"),
        (Join-Path $env:ProgramFiles "Inno Setup 6\ISCC.exe")
    )
    $iscc = $candidates | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
    if (-not $iscc) {
        $cmd = Get-Command "ISCC.exe" -ErrorAction SilentlyContinue
        if ($cmd) { $iscc = $cmd.Source }
    }

    if ($iscc) {
        $iss = Join-Path $root "installer\Selfpact.iss"
        & $iscc "/O$out" $iss
        if ($LASTEXITCODE -ne 0) {
            throw "Inno Setup failed with exit code $LASTEXITCODE"
        }
        Write-Host "Built installer in $out"
    } else {
        Write-Warning "Inno Setup 6 (ISCC.exe) not found; skipped building setup.exe."
    }
}
