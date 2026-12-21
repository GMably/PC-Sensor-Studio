# Teste l'interface sans déranger : compile une copie de la version Dev, l'ouvre sur un bureau Windows invisible et y exécute
# le script de test donné. L'application ne peut donc ni passer devant les autres fenêtres, ni prendre le clavier.
# Elle a ses propres réglages (%APPDATA%\PC Sensor Studio Test), copiés de la version Dev puis effacés à la fin.
# Le script de test reçoit : -AppId (numéro du processus) et -Out (dossier des captures).
param(
    [Parameter(Mandatory)][string]$Script,
    [Parameter(Mandatory)][string]$Out,
    [int]$TimeoutSeconds = 60
)
$ErrorActionPreference = 'Stop'
$Root = Split-Path -Parent $PSScriptRoot
$Script = (Resolve-Path $Script).Path
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = (Resolve-Path $Out).Path
$data = Join-Path $env:APPDATA 'PC Sensor Studio Test'
$logs = Join-Path $env:LOCALAPPDATA 'PC Sensor Studio Test'
$work = Join-Path ([IO.Path]::GetTempPath()) ('pcss-test-' + [guid]::NewGuid().ToString('N'))

Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class HiddenDesktop
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct StartupInfo
    {
        public int cb; public string reserved, desktop, title;
        public int x, y, xSize, ySize, xChars, yChars, fill, flags;
        public short showWindow, cbReserved2; public IntPtr reserved2, input, output, error;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct ProcessInfo { public IntPtr process, thread; public int processId, threadId; }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr CreateDesktopW(string name, IntPtr device, IntPtr mode, int flags, uint access, IntPtr security);
    [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr desktop);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool CreateProcessW(string app, System.Text.StringBuilder command, IntPtr a, IntPtr b, bool inherit, uint flags,
        IntPtr environment, string directory, ref StartupInfo startup, out ProcessInfo process);

    public static IntPtr Create(string name)
    {
        var desktop = CreateDesktopW(name, IntPtr.Zero, IntPtr.Zero, 0, 0x10000000, IntPtr.Zero);
        if (desktop == IntPtr.Zero) throw new System.ComponentModel.Win32Exception();
        return desktop;
    }
    public static void Close(IntPtr desktop) { CloseDesktop(desktop); }
    public static int Start(string desktop, string command, string directory)
    {
        var startup = new StartupInfo { desktop = "WinSta0\\" + desktop };
        startup.cb = Marshal.SizeOf(startup);
        ProcessInfo info;
        // 0x08000000 : sans fenêtre de console.
        if (!CreateProcessW(null, new System.Text.StringBuilder(command), IntPtr.Zero, IntPtr.Zero, false, 0x08000000,
                IntPtr.Zero, directory, ref startup, out info)) throw new System.ComponentModel.Win32Exception();
        CloseHandle(info.thread); CloseHandle(info.process);
        return info.processId;
    }
}
'@

function Remove-TestData {
    foreach ($path in $data, $logs, $work) {
        if (Test-Path $path) { Remove-Item $path -Recurse -Force -ErrorAction SilentlyContinue }
    }
}

$name = 'PcSensorStudioTest' + $PID
$desktop = [HiddenDesktop]::Create($name)
$app = $null
$test = $null
try {
    Remove-TestData
    # Compilation à part : le mode live modifie l'application ouverte sans toujours mettre à jour ses fichiers.
    $build = Join-Path ([IO.Path]::GetTempPath()) 'pcss-test-build'
    $output = & dotnet build (Join-Path $Root 'src\PcSensorStudio.App') -c Debug --artifacts-path $build --nologo -v quiet -nr:false
    if ($LASTEXITCODE -ne 0) { $output | Write-Output; throw 'La compilation a échoué.' }
    Copy-Item (Join-Path $build 'bin\PcSensorStudio.App\debug') $work -Recurse
    $dev = Join-Path $env:APPDATA 'PC Sensor Studio Dev'
    if (Test-Path $dev) { Copy-Item $dev $data -Recurse }

    $env:PCSENSORSTUDIO_TEST = '1'
    $app = [HiddenDesktop]::Start($name, "`"$work\PcSensorStudio.exe`"", $work)
    $result = Join-Path $Out 'resultat.txt'
    Remove-Item $result -ErrorAction SilentlyContinue
    $inner = "& { try { & '$($Script -replace "'", "''")' -AppId $app -Out '$($Out -replace "'", "''")' } catch { ""ERREUR : `$_ `$(`$_.InvocationInfo.PositionMessage)"" } } *>&1 | Out-File -Encoding utf8 '$($result -replace "'", "''")'"
    $encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($inner))
    $test = [HiddenDesktop]::Start($name, "powershell.exe -NoProfile -ExecutionPolicy Bypass -EncodedCommand $encoded", $Root)
    $process = Get-Process -Id $test -ErrorAction SilentlyContinue
    if ($process -and -not $process.WaitForExit($TimeoutSeconds * 1000)) { Write-Output "ECHEC : test interrompu après $TimeoutSeconds s." }
    if (Test-Path $result) { Get-Content $result -Encoding utf8 }
    $log = Join-Path $logs 'logs\app.log'
    if (Test-Path $log) { Copy-Item $log (Join-Path $Out 'app.log') -Force }
}
finally {
    foreach ($id in $test, $app) { if ($id) { Stop-Process -Id $id -Force -ErrorAction SilentlyContinue; Wait-Process -Id $id -Timeout 5 -ErrorAction SilentlyContinue } }
    [HiddenDesktop]::Close($desktop)
    Remove-TestData
}
