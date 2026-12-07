// AirMouseReceiver.cs - Native Windows Receiver for AirMouse
// Copyright (c) 2026 Jashed. All rights reserved.

using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace AirMouseReceiver
{
    internal static class NativeInput
    {
        [DllImport("user32.dll")]
        public static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll")]
        public static extern bool SetCursorPos(int X, int Y);

        [DllImport("user32.dll")]
        public static extern void mouse_event(uint dwFlags, int dx, int dy, int dwData, UIntPtr dwExtraInfo);

        [DllImport("user32.dll")]
        public static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

        [DllImport("user32.dll")]
        public static extern bool LockWorkStation();

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT { public int X; public int Y; }

        public const uint MOUSEEVENTF_MOVE = 0x0001;
        public const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
        public const uint MOUSEEVENTF_LEFTUP = 0x0004;
        public const uint MOUSEEVENTF_RIGHTDOWN = 0x0008;
        public const uint MOUSEEVENTF_RIGHTUP = 0x0010;
        public const uint MOUSEEVENTF_MIDDLEDOWN = 0x0020;
        public const uint MOUSEEVENTF_MIDDLEUP = 0x0040;
        public const uint MOUSEEVENTF_WHEEL = 0x0800;
        public const uint KEYEVENTF_KEYUP = 0x0002;
    }

    internal class Program
    {
        private static int _wsPort = 8765;
        private static string _pin = "900919";

        static void Main(string[] args)
        {
            Console.Title = "AirMouse Receiver - Copyright Jashed";
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "--port") int.TryParse(args[i + 1], out _wsPort);
                if (args[i] == "--pin") _pin = args[i + 1];
            }

            string localIp = GetLocalIPv4();
            Console.WriteLine("AirMouse Windows Receiver");
            Console.WriteLine("Copyright (c) 2026 Jashed");
            Console.WriteLine("Listening on ws://" + localIp + ":" + _wsPort + "/ws");
            Console.WriteLine("Pair URI: airmouse://pair?host=" + localIp + "&port=" + _wsPort + "&pin=" + _pin);
            Console.WriteLine("Press Ctrl+C to stop.");

            var listener = new TcpListener(IPAddress.Any, _wsPort);
            listener.Start();

            while (true)
            {
                TcpClient client = listener.AcceptTcpClient();
                var thread = new Thread(() => HandleClient(client));
                thread.IsBackground = true;
                thread.Start();
            }
        }

        private static void HandleClient(TcpClient client)
        {
            using (client)
            using (NetworkStream stream = client.GetStream())
            {
                string header = ReadHttpHeader(stream);
                var match = Regex.Match(header, "Sec-WebSocket-Key: (.*)");
                if (!match.Success) return;

                string key = match.Groups[1].Value.Trim();
                byte[] hash = SHA1.Create().ComputeHash(
                    Encoding.UTF8.GetBytes(key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")
                );
                string accept = Convert.ToBase64String(hash);

                string response =
                    "HTTP/1.1 101 Switching Protocols\r\n" +
                    "Connection: Upgrade\r\n" +
                    "Upgrade: websocket\r\n" +
                    "Sec-WebSocket-Accept: " + accept + "\r\n\r\n";
                byte[] respBytes = Encoding.UTF8.GetBytes(response);
                stream.Write(respBytes, 0, respBytes.Length);
                Console.WriteLine("Client connected from " + client.Client.RemoteEndPoint);

                while (client.Connected)
                {
                    string message = ReadWebSocketFrame(stream);
                    if (message == null) break;
                    DispatchCommand(message);
                }
            }
        }

        private static void DispatchCommand(string json)
        {
            string type = ExtractString(json, "type");
            if (type == "move" || type == "gyro")
            {
                int dx = (int)Math.Round(ExtractDouble(json, "dx"));
                int dy = (int)Math.Round(ExtractDouble(json, "dy"));
                NativeInput.POINT p;
                if (NativeInput.GetCursorPos(out p))
                {
                    NativeInput.SetCursorPos(p.X + dx, p.Y + dy);
                }
            }
            else if (type == "click")
            {
                string button = ExtractString(json, "button");
                if (button == "right")
                {
                    NativeInput.mouse_event(NativeInput.MOUSEEVENTF_RIGHTDOWN, 0, 0, 0, UIntPtr.Zero);
                    NativeInput.mouse_event(NativeInput.MOUSEEVENTF_RIGHTUP, 0, 0, 0, UIntPtr.Zero);
                }
                else if (button == "middle")
                {
                    NativeInput.mouse_event(NativeInput.MOUSEEVENTF_MIDDLEDOWN, 0, 0, 0, UIntPtr.Zero);
                    NativeInput.mouse_event(NativeInput.MOUSEEVENTF_MIDDLEUP, 0, 0, 0, UIntPtr.Zero);
                }
                else
                {
                    NativeInput.mouse_event(NativeInput.MOUSEEVENTF_LEFTDOWN, 0, 0, 0, UIntPtr.Zero);
                    NativeInput.mouse_event(NativeInput.MOUSEEVENTF_LEFTUP, 0, 0, 0, UIntPtr.Zero);
                }
            }
            else if (type == "scroll")
            {
                int deltaY = (int)Math.Round(ExtractDouble(json, "dy"));
                NativeInput.mouse_event(NativeInput.MOUSEEVENTF_WHEEL, 0, 0, -deltaY * 120, UIntPtr.Zero);
            }
            else if (type == "media")
            {
                string action = ExtractString(json, "action");
                byte vk = 0;
                if (action == "play_pause") vk = 0xB3;
                else if (action == "next") vk = 0xB0;
                else if (action == "prev") vk = 0xB1;
                else if (action == "vol_up") vk = 0xAF;
                else if (action == "vol_down") vk = 0xAE;
                else if (action == "mute") vk = 0xAD;
                if (vk != 0) TapKey(vk);
            }
            else if (type == "system")
            {
                string action = ExtractString(json, "action");
                if (action == "lock") NativeInput.LockWorkStation();
            }
            else if (type == "key")
            {
                string k = ExtractString(json, "key");
                if (k.Length == 1)
                {
                    char c = char.ToUpperInvariant(k[0]);
                    if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')) TapKey((byte)c);
                    else if (c == ' ') TapKey(0x20);
                }
                else if (k == "Enter") TapKey(0x0D);
                else if (k == "Backspace") TapKey(0x08);
                else if (k == "Tab") TapKey(0x09);
                else if (k == "Escape") TapKey(0x1B);
            }
        }

        private static void TapKey(byte vk)
        {
            NativeInput.keybd_event(vk, 0, 0, UIntPtr.Zero);
            NativeInput.keybd_event(vk, 0, NativeInput.KEYEVENTF_KEYUP, UIntPtr.Zero);
        }

        private static string ReadHttpHeader(NetworkStream stream)
        {
            var sb = new StringBuilder();
            byte[] buf = new byte[1];
            while (stream.Read(buf, 0, 1) > 0)
            {
                sb.Append((char)buf[0]);
                if (sb.Length >= 4 && sb.ToString(sb.Length - 4, 4) == "\r\n\r\n") break;
            }
            return sb.ToString();
        }

        private static string ReadWebSocketFrame(NetworkStream stream)
        {
            int b1 = stream.ReadByte();
            int b2 = stream.ReadByte();
            if (b1 < 0 || b2 < 0) return null;
            int opcode = b1 & 0x0F;
            if (opcode == 0x08) return null;

            bool masked = (b2 & 0x80) != 0;
            long len = b2 & 0x7F;
            if (len == 126)
            {
                byte[] ext = ReadExact(stream, 2);
                len = (ext[0] << 8) | ext[1];
            }
            else if (len == 127)
            {
                byte[] ext = ReadExact(stream, 8);
                len = 0;
                for (int i = 0; i < 8; i++) len = (len << 8) | ext[i];
            }

            byte[] mask = masked ? ReadExact(stream, 4) : new byte[4];
            byte[] payload = ReadExact(stream, (int)len);
            if (masked)
            {
                for (int i = 0; i < payload.Length; i++) payload[i] ^= mask[i % 4];
            }
            return Encoding.UTF8.GetString(payload);
        }

        private static byte[] ReadExact(NetworkStream stream, int count)
        {
            byte[] data = new byte[count];
            int offset = 0;
            while (offset < count)
            {
                int read = stream.Read(data, offset, count - offset);
                if (read <= 0) throw new IOException("Stream closed");
                offset += read;
            }
            return data;
        }

        private static string ExtractString(string json, string key)
        {
            var m = Regex.Match(json, "\"" + key + "\"\\s*:\\s*\"([^\"]*)\"");
            return m.Success ? m.Groups[1].Value : string.Empty;
        }

        private static double ExtractDouble(string json, string key)
        {
            var m = Regex.Match(json, "\"" + key + "\"\\s*:\\s*(-?\\d+(?:\\.\\d+)?)");
            double val;
            return m.Success && double.TryParse(m.Groups[1].Value, out val) ? val : 0;
        }

        private static string GetLocalIPv4()
        {
            foreach (var ip in Dns.GetHostEntry(Dns.GetHostName()).AddressList)
            {
                if (ip.AddressFamily == AddressFamily.InterNetwork) return ip.ToString();
            }
            return "127.0.0.1";
        }
    }
}
