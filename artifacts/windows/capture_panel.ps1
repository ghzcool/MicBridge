param(
    [string]$OutFile = "C:\fun\btmic\artifacts\windows\panel.png",
    [string]$ProcessName = "MicBridge",
    [int]$ProcessId = 0,
    [string]$WindowTitle = "MicBridge",
    [string]$ShowExe = "C:\fun\btmic\windows\MicBridge.Windows\bin\Release\net8.0-windows\MicBridge.exe",
    [switch]$PrintWindowOnly,
    [switch]$ShowFirst
)
# Снимок панели MicBridge. Процесс переводится в Per-Monitor-V2 DPI-aware, чтобы координаты окна
# и пиксели экрана были физическими (на мониторе с масштабированием 200%).
Add-Type -TypeDefinition @'
using System; using System.Text; using System.Runtime.InteropServices;
public static class PanelWin {
  public delegate bool EnumProc(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr value);
  [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc p, IntPtr l);
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder sb, int n);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint flags);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  public struct RECT { public int L,T,R,B; }
  public static void MakeDpiAware() { try { SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch { } }
  public static IntPtr Find(uint target, string title) {
    IntPtr found = IntPtr.Zero;
    EnumWindows((h,l) => {
      uint pid; GetWindowThreadProcessId(h, out pid);
      if (pid == target && IsWindowVisible(h)) {
        var t = new StringBuilder(256); GetWindowText(h, t, 256);
        if (t.ToString() == title) { found = h; return false; }
      }
      return true;
    }, IntPtr.Zero);
    return found;
  }
  public static bool IsForeground(IntPtr h) { return GetForegroundWindow() == h; }
}
'@
[PanelWin]::MakeDpiAware()
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
if ($ShowFirst) {
    # Просим работающий экземпляр показать панель (второй процесс с --show сигналит именованному событию)
    Start-Process -FilePath $ShowExe -ArgumentList '--show' -WindowStyle Hidden
    Start-Sleep -Milliseconds 2500
}
if ($ProcessId -gt 0) { $proc = Get-Process -Id $ProcessId -ErrorAction Stop } else { $proc = Get-Process -Name $ProcessName -ErrorAction Stop | Select-Object -First 1 }
$h = [PanelWin]::Find([uint32]$proc.Id, $WindowTitle)
if ($h -eq [IntPtr]::Zero) { Write-Error "Видимое окно '$WindowTitle' процесса $ProcessName не найдено"; exit 2 }
$r = New-Object PanelWin+RECT
[void][PanelWin]::GetWindowRect($h, [ref]$r)
$w = $r.R - $r.L; $hh = $r.B - $r.T
$bmp = New-Object System.Drawing.Bitmap $w, $hh
$g = [System.Drawing.Graphics]::FromImage($bmp)
$mode = "screen"
if (-not $PrintWindowOnly -and [PanelWin]::IsForeground($h)) {
    $g.CopyFromScreen($r.L, $r.T, 0, 0, (New-Object System.Drawing.Size $w, $hh))
} else {
    $hdc = $g.GetHdc()
    [void][PanelWin]::PrintWindow($h, $hdc, 2)
    $g.ReleaseHdc($hdc)
    $mode = "printwindow"
}
$g.Dispose()
$bmp.Save($OutFile, [System.Drawing.Imaging.ImageFormat]::Png)
$bmp.Dispose()
"saved $OutFile ($w x $hh at $($r.L),$($r.T), mode=$mode)"
