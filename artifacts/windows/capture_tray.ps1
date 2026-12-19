param([string]$OutFile = "C:\fun\btmic\artifacts\windows\tray_area.png")
# Снимок правого нижнего угла экрана (область уведомлений / трей) в физических пикселях.
Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
public static class TrayDpi {
  [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr v);
  public static void Go() { try { SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch { } }
}
'@
[TrayDpi]::Go()
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
$b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
$w = 900; $h = 120
$bmp = New-Object System.Drawing.Bitmap $w, $h
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.CopyFromScreen($b.Width - $w, $b.Height - $h, 0, 0, (New-Object System.Drawing.Size $w, $h))
$g.Dispose()
$bmp.Save($OutFile, [System.Drawing.Imaging.ImageFormat]::Png)
$bmp.Dispose()
"screen=$($b.Width)x$($b.Height) saved $OutFile"
