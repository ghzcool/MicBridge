param([string]$Exe = "C:\fun\btmic\dist\windows\MicBridge.exe", [int]$ProcessId = 0)
# Показывает панель работающего экземпляра (--show) и нажимает «Выход» (для корректного завершения без ghost-иконки).
$ErrorActionPreference = "Stop"
function Get-TargetProc {
    if ($ProcessId -gt 0) { return Get-Process -Id $ProcessId -ErrorAction SilentlyContinue }
    $all = @(Get-Process -Name MicBridge -ErrorAction SilentlyContinue)
    $byPath = $all | Where-Object { $_.Path -eq $Exe } | Select-Object -First 1
    if ($byPath) { return $byPath }
    return $all | Select-Object -First 1
}
Add-Type -TypeDefinition @'
using System; using System.Text; using System.Runtime.InteropServices;
public static class ExitWin {
  public delegate bool EnumProc(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr value);
  [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc p, IntPtr l);
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder sb, int n);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int X, int Y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
  public struct RECT { public int L,T,R,B; }
  public static IntPtr Find(uint target, string title) {
    IntPtr found = IntPtr.Zero;
    EnumWindows((h,l) => { uint pid; GetWindowThreadProcessId(h, out pid); if (pid == target && IsWindowVisible(h)) { var t = new StringBuilder(256); GetWindowText(h, t, 256); if (t.ToString() == title) { found = h; return false; } } return true; }, IntPtr.Zero);
    return found;
  }
  public static void Click(int x, int y) { SetCursorPos(x, y); System.Threading.Thread.Sleep(80); mouse_event(0x0002, 0, 0, 0, UIntPtr.Zero); System.Threading.Thread.Sleep(60); mouse_event(0x0004, 0, 0, 0, UIntPtr.Zero); }
}
'@
try { [ExitWin]::SetProcessDpiAwarenessContext([IntPtr]::new(-4)) | Out-Null } catch { }
for ($attempt = 0; $attempt -lt 5; $attempt++) {
    $proc = Get-TargetProc
    if (-not $proc) { break }
    $h = [ExitWin]::Find([uint32]$proc.Id, "MicBridge")
    if ($h -eq [IntPtr]::Zero) {
        Start-Process -FilePath $Exe -ArgumentList '--show' -WindowStyle Hidden
        Start-Sleep -Milliseconds 2600
        $proc = Get-TargetProc
        if (-not $proc) { break }
        $h = [ExitWin]::Find([uint32]$proc.Id, "MicBridge")
        if ($h -eq [IntPtr]::Zero) { continue }
    }
    $r = New-Object ExitWin+RECT
    [void][ExitWin]::GetWindowRect($h, [ref]$r)
    $scale = ($r.R - $r.L) / 400.0
    $x = [int][math]::Round($r.L + 200 * $scale)
    $y = [int][math]::Round($r.T + (($r.B - $r.T) - 37 * $scale))
    [ExitWin]::Click($x, $y)
    Start-Sleep -Milliseconds 800
}
Start-Sleep -Milliseconds 1000
"processes left: " + @(Get-Process -Name MicBridge -ErrorAction SilentlyContinue).Count
