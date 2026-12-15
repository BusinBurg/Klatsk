using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Screenshoter
{
    // Одна копия программы. Вторая передаёт команду первой и выходит:
    // так работают `screenshoter --area` и системные сочетания в Wayland.
    sealed class Ipc : IDisposable
    {
        readonly Socket server;
        readonly string path;
        readonly CancellationTokenSource stop = new CancellationTokenSource();
        public event Action<string> Command;

        Ipc(Socket s, string p) { server = s; path = p; }

        public static string SocketPath
        {
            get
            {
                string dir = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
                if (Os.IsMac || string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
                    dir = Os.IsMac ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Caches", "Screenshoter")
                                   : Path.GetTempPath();
                Directory.CreateDirectory(dir);
                return Path.Combine(dir, "screenshoter-" + Environment.UserName + ".sock");
            }
        }

        // Отправить команду работающей копии; false — её нет
        public static bool Send(string command, string sock = null)
        {
            sock = sock ?? SocketPath;
            if (!File.Exists(sock)) return false;
            try
            {
                using (Socket s = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified))
                {
                    s.Connect(new UnixDomainSocketEndPoint(sock));
                    s.Send(Encoding.UTF8.GetBytes(command + "\n"));
                    s.Shutdown(SocketShutdown.Send);
                    byte[] buf = new byte[16];
                    s.ReceiveTimeout = 2000;
                    try { s.Receive(buf); } catch (SocketException) { }
                    return true;
                }
            }
            catch (SocketException) { return false; }
        }

        // Стать главной копией; null — уже есть другая
        public static Ipc Listen(string sock = null)
        {
            sock = sock ?? SocketPath;
            if (Send("ping", sock)) return null;
            try { if (File.Exists(sock)) File.Delete(sock); } catch (IOException) { }   // остался от упавшей копии
            Socket s = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            s.Bind(new UnixDomainSocketEndPoint(sock));
            s.Listen(8);
            Ipc ipc = new Ipc(s, sock);
            _ = ipc.Loop();
            return ipc;
        }

        // Асинхронное ожидание: на macOS закрытие сокета не прерывает блокирующий Accept
        // в другом потоке, и программа зависала бы при выходе
        async Task Loop()
        {
            while (true)
            {
                Socket c;
                try { c = await server.AcceptAsync(stop.Token); }
                catch (Exception) { return; }
                _ = Task.Run(() =>
                {
                    using (c)
                    {
                        try
                        {
                            c.ReceiveTimeout = 2000;
                            byte[] buf = new byte[256];
                            int n = c.Receive(buf);
                            string cmd = Encoding.UTF8.GetString(buf, 0, n).Trim();
                            c.Send(Encoding.UTF8.GetBytes("ok\n"));
                            if (cmd.Length > 0 && cmd != "ping") Command?.Invoke(cmd);
                        }
                        catch (Exception) { }
                    }
                });
            }
        }

        public void Dispose()
        {
            try { stop.Cancel(); } catch (Exception) { }
            try { server.Dispose(); } catch (Exception) { }
            try { File.Delete(path); } catch (Exception) { }
        }
    }
}
