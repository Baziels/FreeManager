$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$motor = Join-Path $here 'motor\pes21-ml.exe'
$expected = 'DCDDE981B8E29C35B87F8A4CBCFB1D5F707502CA58498A13E009C66932CD6490'
if ((Get-FileHash -LiteralPath $motor -Algorithm SHA256).Hash -ne $expected) { throw 'Motor incompatível. Confira motor/ORIGEM.txt.' }
$csc = "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (!(Test-Path -LiteralPath $csc)) { throw 'Instale o .NET Framework 4.8 no Windows x64.' }
$out = Join-Path $here 'dist\FreeManager-1.9.0-Windows-x64'
New-Item -ItemType Directory -Path "$out\motor" -Force | Out-Null
Push-Location $here
try {
    & $csc /nologo /target:winexe /platform:x64 /optimize+ /win32icon:src\FreeManager.ico /resource:src\clubes.txt,clubes.txt "/out:$out\FreeManager.exe" src\AssemblyInfo.cs src\FreeManager.cs
    if ($LASTEXITCODE -ne 0) { throw 'Falha na compilação.' }
    Copy-Item -LiteralPath 'LEIA-ME.txt','LICENSE' -Destination $out
    foreach ($file in 'pes21-ml.exe','LICENSE-MIT','LICENSE-APACHE','THIRD_PARTY_NOTICES.md','ORIGEM.txt') {
        Copy-Item -LiteralPath "motor\$file" -Destination "$out\motor"
    }
    Write-Output $out
} finally { Pop-Location }
