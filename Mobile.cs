using System;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Cryptography;
using System.Text;
using System.Collections.Generic;

sealed class Mobile : IDisposable
{
    public static bool Private(IPAddress a)
    {
        var b = a.GetAddressBytes();
        return b.Length == 4 && (b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) ||
                                 (b[0] == 192 && b[1] == 168) || (b[0] == 100 && b[1] >= 64 && b[1] <= 127));
    }
    public static IEnumerable<string> Interfaces()
    {
        return NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up)
            .SelectMany(n => n.GetIPProperties().UnicastAddresses)
            .Where(u => Private(u.Address))
            .Select(u => u.Address.ToString())
            .Distinct()
            .OrderByDescending(s => s.StartsWith("100."));
    }
    public readonly string Host, Key;
    public volatile string Catalog = "{}";
    public volatile byte[] Image;
    public volatile bool Share;
    public long Requested;
    readonly TcpListener listener;
    readonly Action<string> command;
    readonly byte[] html;
    volatile bool closed;
    int clients;
    public Mobile(string ip, string page, Action<string> action)
    {
        if (!Interfaces().Contains(ip))
            throw new Exception("No hay una dirección de red privada disponible.");
        html = Encoding.UTF8.GetBytes(page);
        command = action;
        byte[] bytes = new byte[16];
        using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
        Key = BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
        listener = new TcpListener(IPAddress.Parse(ip), 18765);
        Host = ip + ":18765";
        listener.Start(10);
        Task.Run(Listen);
    }
    async Task Listen()
    {
        while (!closed)
        {
            try
            {
                TcpClient c = await listener.AcceptTcpClientAsync();
                if (Interlocked.Increment(ref clients) > 10)
                {
                    c.Dispose();
                    Interlocked.Decrement(ref clients);
                    continue;
                }
                _ = Task.Run(() =>
                             {
                                 try
                                 {
                                     using (c) Serve(c);
                                 }
                                 catch
                                 {
                                 }
                                 finally
                                 {
                                     Interlocked.Decrement(ref clients);
                                 }
                             });
            }
            catch
            {
                if (!closed)
                    await Task.Delay(200);
            }
        }
    }
    void Serve(TcpClient c)
    {
        if (!Private(((IPEndPoint)c.Client.RemoteEndPoint).Address))
            return;
        c.ReceiveTimeout = 3000;
        c.SendTimeout = 4000;
        using (var stream = c.GetStream())
        {
            var head = new StringBuilder();
            int end = 0;
            while (head.Length < 8192)
            {
                int b = stream.ReadByte();
                if (b < 0)
                    return;
                head.Append((char)b);
                end = (end << 8) | b;
                if (end == 0x0d0a0d0a)
                    break;
            }
            if (end != 0x0d0a0d0a)
                return;
            var lines = head.ToString().Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
            var first = lines[0].Split(' ');
            var h = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var line in lines.Skip(1))
            {
                int i = line.IndexOf(':');
                if (i > 0)
                    h.Add(line.Substring(0, i), line.Substring(i + 1).Trim());
            }
            if (h["Host"] != Host || closed || first.Length != 3)
                return;
            if (h.TryGetValue("Origin", out var origin) && origin != "http://" + Host)
                return;
            if (first[0] == "GET" && first[1] == "/")
            {
                Reply(stream, html, "text/html; charset=utf-8");
                return;
            }
            if (!h.TryGetValue("X-PCBoss", out var token) || token != Key)
            {
                Reply(stream, new byte[0], "text/plain", "403 Forbidden");
                return;
            }
            if (first[0] == "GET" && first[1] == "/state")
            {
                Reply(stream,
                      Encoding.UTF8.GetBytes("{\"canView\":" + (Share ? "true" : "false") +
                                             ",\"panel\":" + Catalog + "}"),
                      "application/json");
                return;
            }
            if (first[0] == "GET" && first[1] == "/view" && Share)
            {
                Interlocked.Exchange(ref Requested, DateTime.UtcNow.Ticks);
                var image = Image;
                Reply(stream, image ?? new byte[0], "image/jpeg", image == null ? "204 No Content" : "200 OK");
                return;
            }
            if (first[0] == "POST" && first[1] == "/command" && int.TryParse(h["Content-Length"], out int n) &&
                n > 0 && n <= 360)
            {
                var bytes = new byte[n];
                for (int i = 0; i < n; i++)
                {
                    int b = stream.ReadByte();
                    if (b < 0)
                        return;
                    bytes[i] = (byte)b;
                }
                var s = Encoding.UTF8.GetString(bytes);
                if (!closed && (s.StartsWith("open:") || s.StartsWith("voice:")))
                    command(s);
                Reply(stream, new byte[0], "text/plain");
                return;
            }
            Reply(stream, new byte[0], "text/plain", "404 Not Found");
        }
    }
    static void Reply(Stream s, byte[] data, string mime, string status = "200 OK")
    {
        byte[] header = Encoding.ASCII.GetBytes(
            "HTTP/1.1 " + status + "\r\nContent-Type: " + mime +
            ("\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nX-Frame-Options: " +
             "DENY\r\nReferrer-Policy: no-referrer\r\nConnection: close\r\nContent-Length: ") +
            data.Length + "\r\n\r\n");
        s.Write(header, 0, header.Length);
        s.Write(data, 0, data.Length);
    }
    public void Dispose()
    {
        closed = true;
        Share = false;
        Image = null;
        listener.Stop();
    }
}
