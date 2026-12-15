using System;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;

#pragma warning disable CS0618 // старый API буфера обмена работает во всех версиях 11.x

namespace Screenshoter
{
    // Картинка в буфер обмена. Системные утилиты надёжнее: буфер остаётся и после закрытия окна.
    static class ClipboardImage
    {
        // null — получилось; иначе текст ошибки
        public static async Task<string> SetPng(byte[] png, TopLevel owner)
        {
            if (Os.IsMac)
            {
                string f = Temp(png);
                try
                {
                    int code = await Task.Run(() => Os.RunWait("/usr/bin/osascript",
                        new[] { "-e", "set the clipboard to (read (POSIX file \"" + f + "\") as «class PNGf»)" }, 10000));
                    if (code == 0) return null;
                }
                finally { try { File.Delete(f); } catch (Exception) { } }
            }
            else if (Os.IsLinux)
            {
                // wl-copy и xclip остаются в фоне и отдают картинку, пока буфер не займут
                if (Os.IsWayland && Os.HasCommand("wl-copy") && await Pipe("wl-copy", new[] { "--type", "image/png" }, png)) return null;
                if (Os.HasCommand("xclip") && await Pipe("xclip", new[] { "-selection", "clipboard", "-t", "image/png", "-i" }, png)) return null;
                // Запасной путь — буфер самой программы (XWayland передаёт его и в Wayland)
                if (await Avalonia(png, owner)) return null;
                return Tr.F("x.ClipTool", Os.IsWayland ? "wl-clipboard" : "xclip");
            }
            return await Avalonia(png, owner) ? null : L.T("ov.ClipBusy");
        }

        static string Temp(byte[] png)
        {
            string f = Path.Combine(Path.GetTempPath(), "screenshoter-clip-" + Guid.NewGuid().ToString("N") + ".png");
            File.WriteAllBytes(f, png);
            return f;
        }

        static Task<bool> Pipe(string exe, string[] args, byte[] data)
        {
            return Task.Run(() =>
            {
                try
                {
                    System.Diagnostics.ProcessStartInfo i = new System.Diagnostics.ProcessStartInfo(exe)
                    {
                        UseShellExecute = false,
                        RedirectStandardInput = true,
                        RedirectStandardOutput = false,
                        RedirectStandardError = false
                    };
                    foreach (string a in args) i.ArgumentList.Add(a);
                    System.Diagnostics.Process p = System.Diagnostics.Process.Start(i);
                    if (p == null) return false;
                    p.StandardInput.BaseStream.Write(data, 0, data.Length);
                    p.StandardInput.Close();
                    // Утилита уходит в фон сама; если упала сразу — значит, не получилось
                    if (p.WaitForExit(1500)) return p.ExitCode == 0;
                    return true;
                }
                catch (Exception) { return false; }
            });
        }

        static async Task<bool> Avalonia(byte[] png, TopLevel owner)
        {
            try
            {
                IClipboard c = owner?.Clipboard;
                if (c == null) return false;
                DataObject d = new DataObject();
                d.Set("image/png", png);
                d.Set("public.png", png);
                await c.SetDataObjectAsync(d);
                return true;
            }
            catch (Exception) { return false; }
        }
    }
}
