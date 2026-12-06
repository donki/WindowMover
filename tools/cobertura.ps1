<#
  Cobertura de toda la aplicación (constitución General 8.6): solo líneas ejecutables, con la medida
  común de Mobile/Shared/cobertura-app.py.

  El banco (tests/WindowMover.Tests) se mide con coverlet.console. Con -Integracion se le suman las
  pruebas del motor de Win32 de verdad (SOC_WM_INTEGRATION=1: abren una ventana propia, la mueven
  entre pantallas y la activan al maximizarla). Con -Interfaz se miden además las pruebas de FlaUI
  sobre sOCWindowMover.exe (incluido el primer arranque de verdad). Las dos cosas sacan ventanas y
  teclean: se coge el cerrojo del escritorio (D:\dev\tmp\escritorio.lock); las de interfaz lo cogen
  ellas mismas.

  Uso:  .\tools\cobertura.ps1 [-Integracion] [-Interfaz]
#>
param([switch]$Integracion, [switch]$Interfaz)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Push-Location $root
$lock = $null
try {
    $out = Join-Path $root 'cobertura'
    New-Item -ItemType Directory -Force $out | Out-Null
    dotnet tool restore | Out-Null
    dotnet build WindowMover.slnx -m:1 -nodeReuse:false -p:UseSharedCompilation=false -v q -nologo
    if ($LASTEXITCODE -ne 0) { throw 'no compila' }

    $bin = 'bin\Debug\net10.0-windows'
    if ($Integracion) {
        $file = 'D:\dev\tmp\escritorio.lock'
        $t0 = Get-Date
        while (-not $lock) {
            try {
                $lock = [IO.File]::Open($file, 'CreateNew')
                $b = [Text.Encoding]::UTF8.GetBytes("WindowMover cobertura $(Get-Date -Format s)")
                $lock.Write($b, 0, $b.Length); $lock.Flush()
            }
            catch {
                $old = Get-Item $file -ErrorAction SilentlyContinue
                if ($old -and ((Get-Date) - $old.LastWriteTime).TotalMinutes -gt 40) { Remove-Item $file -ErrorAction SilentlyContinue; continue }
                if (((Get-Date) - $t0).TotalMinutes -gt 30) { throw "El cerrojo del escritorio lo tiene otro: $(Get-Content $file -ErrorAction SilentlyContinue)" }
                Start-Sleep -Seconds 30
            }
        }
        $env:SOC_WM_INTEGRATION = '1'
    }
    $bench = Join-Path $out 'banco.cobertura.xml'
    dotnet coverlet "tests\WindowMover.Tests\$bin\WindowMover.Tests.dll" --target dotnet `
        --targetargs "test tests\WindowMover.Tests --no-build" `
        --exclude '[WindowMover.Tests]*' --format cobertura --output $bench |
        Tee-Object (Join-Path $out 'banco.log')
    if ($LASTEXITCODE -ne 0) { throw 'el banco falla' }
    if ($lock) { $lock.Dispose(); Remove-Item 'D:\dev\tmp\escritorio.lock' -ErrorAction SilentlyContinue; $lock = $null }
    $env:SOC_WM_INTEGRATION = $null
    $reports = @('--report', $bench, '--defines', '')

    if ($Interfaz) {
        $ui = Join-Path $out 'interfaz.cobertura.xml'
        dotnet coverlet "tests\WindowMover.UITests\$bin\WindowMover.UITests.dll" --target dotnet `
            --targetargs "test tests\WindowMover.UITests --no-build" `
            --include-directory "src\WindowMover.App\$bin" `
            --exclude '[WindowMover.UITests]*' --exclude '[FlaUI*]*' --format cobertura --output $ui |
            Tee-Object (Join-Path $out 'interfaz.log')
        # Si falla alguna, se avisa pero se da la cifra igual (lo medido hasta el fallo cuenta).
        if ($LASTEXITCODE -ne 0) { Write-Warning 'las pruebas de interfaz fallan: mira cobertura\interfaz.log' }
        $reports += @('--report', $ui, '--defines', '')
    }

    dotnet tool run reportgenerator "-reports:$bench" "-targetdir:$out" -reporttypes:TextSummary | Out-Null
    python (Join-Path $root '..\..\Mobile\Shared\cobertura-app.py') --app $root @reports --detalle
}
finally {
    if ($lock) { $lock.Dispose(); Remove-Item 'D:\dev\tmp\escritorio.lock' -ErrorAction SilentlyContinue }
    $env:SOC_WM_INTEGRATION = $null
    Pop-Location
}
