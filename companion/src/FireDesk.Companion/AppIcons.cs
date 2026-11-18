using System.Drawing.Imaging;

namespace FireDesk.Companion;

public static class AppIcons
{
    /// PNG bytes of the exe's 32x32 shell icon, or null if the file is missing or has no icon.
    public static byte[]? Png(string exePath)
    {
        try
        {
            using var icon = System.Drawing.Icon.ExtractAssociatedIcon(exePath);
            if (icon == null) return null;
            using var bmp = icon.ToBitmap();
            using var ms = new MemoryStream();
            bmp.Save(ms, ImageFormat.Png);
            return ms.ToArray();
        }
        catch (Exception e) when (e is ArgumentException or IOException or System.ComponentModel.Win32Exception) { return null; }
    }
}
