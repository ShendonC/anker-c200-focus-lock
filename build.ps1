$ErrorActionPreference = 'Stop'
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) {
    throw "csc.exe not found at $csc"
}

$dir = Split-Path -Parent $MyInvocation.MyCommand.Path
$outExe = Join-Path $dir 'AnkerC200FocusLock.exe'

& $csc /nologo /target:winexe /optimize+ /platform:x64 /utf8output `
    "/out:$outExe" `
    /r:System.dll `
    /r:System.Drawing.dll `
    /r:System.Windows.Forms.dll `
    (Join-Path $dir 'Program.cs') `
    (Join-Path $dir 'AppConfig.cs') `
    (Join-Path $dir 'DirectShowCamera.cs') `
    (Join-Path $dir 'MainForm.cs')

if ($LASTEXITCODE -ne 0) {
    throw "Build failed with exit code $LASTEXITCODE"
}

Get-Item $outExe | Select-Object FullName, Length, LastWriteTime | Format-Table -AutoSize
