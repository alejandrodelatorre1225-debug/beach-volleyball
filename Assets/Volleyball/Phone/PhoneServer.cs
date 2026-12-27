using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace Volleyball.Phone
{
    [Flags]
    public enum PhoneButtons { None = 0, Pass = 1, Hit = 2, Soft = 4, Dive = 8, Quick = 16, Switch = 32, Pause = 64 }

    /// <summary>What one phone is doing right now.</summary>
    public struct PhoneState
    {
        public int Id;
        /// <summary>-1 to 1. Y is up.</summary>
        public float X, Y;
        public PhoneButtons Held;
        /// <summary>Buttons that went down since the last time the game looked.</summary>
        public PhoneButtons Pressed;
    }

    /// <summary>
    /// Lets phones on the same Wi-Fi be controllers. It serves one web page, and the page sends presses back
    /// over a WebSocket. Only phones that scanned the code get in, because its address holds a random key.
    /// Uses plain sockets, since Windows only allows the built-in web server for administrators.
    /// </summary>
    public class PhoneServer : IDisposable
    {
        const int FirstPort = 8080, PortTries = 20, MaxPhones = 4, MaxRequest = 8192;
        const int SilenceMilliseconds = 4000;   // the page checks in twice a second

        class Phone
        {
            public PhoneState State;
            public NetworkStream Stream;
        }

        readonly object gate = new object();
        readonly List<Phone> phones = new List<Phone>();
        readonly List<TcpClient> clients = new List<TcpClient>();
        TcpListener listener;
        volatile bool closed;
        int nextId = 1;
        string key;

        /// <summary>The address to open on a phone.</summary>
        public string Address { get; private set; }

        public void Start(string host = null)
        {
            key = NewKey();
            for (int port = FirstPort; ; port++)
            {
                try
                {
                    listener = new TcpListener(IPAddress.Any, port);
                    listener.Start();
                    Address = $"http://{host ?? LocalAddress()}:{port}/?k={key}";
                    break;
                }
                catch (SocketException) when (port < FirstPort + PortTries) { }
            }
            new Thread(Accept) { IsBackground = true, Name = "Phone controllers" }.Start();
        }

        static string NewKey()
        {
            const string letters = "abcdefghjkmnpqrstuvwxyz23456789";
            var random = new byte[8];
            using (var source = RandomNumberGenerator.Create()) source.GetBytes(random);
            var text = new StringBuilder();
            foreach (byte b in random) text.Append(letters[b % letters.Length]);
            return text.ToString();
        }

        /// <summary>The address other devices on the Wi-Fi reach this computer at.</summary>
        static string LocalAddress()
        {
            try
            {
                // This sends nothing. It only asks which network card would be used to reach the internet.
                using (var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                {
                    socket.Connect("192.0.2.1", 9);
                    return ((IPEndPoint)socket.LocalEndPoint).Address.ToString();
                }
            }
            catch (SocketException)
            {
                throw new InvalidOperationException("This computer isn't connected to a network.");
            }
        }

        /// <summary>Copies what every connected phone is doing into the list, and clears the new presses.</summary>
        public void Read(List<PhoneState> into)
        {
            into.Clear();
            lock (gate)
            {
                foreach (Phone phone in phones)
                {
                    into.Add(phone.State);
                    phone.State.Pressed = PhoneButtons.None;
                }
            }
        }

        /// <summary>Shows a short line on a phone, such as which player it controls. The colour is like "#2e7bf0".</summary>
        public void Tell(int id, string text, string color)
        {
            NetworkStream stream = null;
            lock (gate)
                foreach (Phone phone in phones)
                    if (phone.State.Id == id) stream = phone.Stream;
            if (stream == null) return;
            try { SendText(stream, color + " " + text); }
            catch (Exception e) when (e is IOException || e is ObjectDisposedException) { }
        }

        public void Dispose()
        {
            closed = true;
            listener?.Stop();
            lock (gate)
            {
                foreach (TcpClient client in clients) client.Close();
                clients.Clear();
                phones.Clear();
            }
        }

        void Accept()
        {
            while (!closed)
            {
                TcpClient client;
                try { client = listener.AcceptTcpClient(); }
                catch (Exception e) when (e is SocketException || e is ObjectDisposedException || e is InvalidOperationException) { return; }
                lock (gate)
                {
                    if (closed || clients.Count >= MaxPhones * 4)
                    {
                        client.Close();
                        continue;
                    }
                    clients.Add(client);
                }
                new Thread(() => Serve(client)) { IsBackground = true, Name = "Phone" }.Start();
            }
        }

        void Serve(TcpClient client)
        {
            try
            {
                client.NoDelay = true;
                NetworkStream stream = client.GetStream();
                stream.ReadTimeout = SilenceMilliseconds;
                stream.WriteTimeout = SilenceMilliseconds;
                string request = ReadRequest(stream);
                if (request == null) return;
                string path = request.Split(' ')[1];
                bool knowsKey = path.EndsWith("?k=" + key, StringComparison.Ordinal);
                string handshake = Header(request, "Sec-WebSocket-Key");
                if (!knowsKey) Reply(stream, path == "/favicon.ico" ? "404 Not Found" : "403 Forbidden", "Scan the code in the game again. It changes each time.");
                else if (handshake == null) Reply(stream, "200 OK", PhonePage.Html);
                else Play(stream, handshake);
            }
            catch (Exception e) when (e is IOException || e is ObjectDisposedException || e is SocketException || e is IndexOutOfRangeException)
            {
                // The phone went away, or it wasn't a phone.
            }
            finally
            {
                lock (gate) clients.Remove(client);
                client.Close();
            }
        }

        static string ReadRequest(NetworkStream stream)
        {
            var text = new StringBuilder();
            while (text.Length < MaxRequest)
            {
                int b = stream.ReadByte();
                if (b < 0) return null;
                text.Append((char)b);
                if (b == '\n' && text.Length >= 4 && text.ToString(text.Length - 4, 4) == "\r\n\r\n") return text.ToString();
            }
            return null;
        }

        static string Header(string request, string name)
        {
            foreach (string line in request.Split('\n'))
                if (line.StartsWith(name + ":", StringComparison.OrdinalIgnoreCase)) return line.Substring(name.Length + 1).Trim();
            return null;
        }

        static void Reply(NetworkStream stream, string status, string body)
        {
            byte[] content = Encoding.UTF8.GetBytes(body);
            byte[] head = Encoding.ASCII.GetBytes($"HTTP/1.1 {status}\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {content.Length}\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n");
            stream.Write(head, 0, head.Length);
            stream.Write(content, 0, content.Length);
        }

        // ---------------------------------------------------------------- WebSocket (RFC 6455)

        void Play(NetworkStream stream, string handshake)
        {
            string answer;
            using (SHA1 sha = SHA1.Create())
                answer = System.Convert.ToBase64String(sha.ComputeHash(Encoding.ASCII.GetBytes(handshake + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
            byte[] reply = Encoding.ASCII.GetBytes($"HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: {answer}\r\n\r\n");
            stream.Write(reply, 0, reply.Length);

            Phone phone = null;
            lock (gate)
                if (phones.Count < MaxPhones)
                {
                    phone = new Phone { Stream = stream, State = new PhoneState { Id = nextId++ } };
                    phones.Add(phone);
                }
            if (phone == null) return;
            try
            {
                SendText(stream, "#ffc83d Connected");
                string message;
                while ((message = ReadText(stream)) != null) Take(phone, message);
            }
            finally
            {
                lock (gate) phones.Remove(phone);
            }
        }

        /// <summary>A message is the stick and buttons, such as "-40 100 3".</summary>
        void Take(Phone phone, string message)
        {
            string[] parts = message.Split(' ');
            if (parts.Length != 3 || !int.TryParse(parts[0], out int x) || !int.TryParse(parts[1], out int y) || !int.TryParse(parts[2], out int buttons)) return;
            lock (gate)
            {
                var held = (PhoneButtons)(buttons & 127);
                phone.State.X = Math.Max(-1, Math.Min(1, x / 100f));
                phone.State.Y = Math.Max(-1, Math.Min(1, y / 100f));
                phone.State.Pressed |= held & ~phone.State.Held;
                phone.State.Held = held;
            }
        }

        /// <summary>Reads one short text message. Returns null when the phone closes, or sends anything unexpected.</summary>
        static string ReadText(NetworkStream stream)
        {
            while (true)
            {
                int first = stream.ReadByte(), second = stream.ReadByte();
                if (first < 0 || second < 0) return null;
                int kind = first & 15, length = second & 127;
                bool masked = (second & 128) != 0, whole = (first & 128) != 0;
                if (!masked || !whole || length > 125 || kind == 8) return null;
                byte[] mask = ReadExactly(stream, 4), data = ReadExactly(stream, length);
                if (mask == null || data == null) return null;
                for (int i = 0; i < length; i++) data[i] ^= mask[i % 4];
                if (kind == 1) return Encoding.UTF8.GetString(data);
            }
        }

        static byte[] ReadExactly(NetworkStream stream, int count)
        {
            var data = new byte[count];
            for (int at = 0; at < count;)
            {
                int got = stream.Read(data, at, count - at);
                if (got <= 0) return null;
                at += got;
            }
            return data;
        }

        static void SendText(NetworkStream stream, string text)
        {
            byte[] data = Encoding.UTF8.GetBytes(text);
            var frame = new byte[data.Length + 2];
            frame[0] = 0x81;
            frame[1] = (byte)Math.Min(125, data.Length);
            Array.Copy(data, 0, frame, 2, frame[1]);
            stream.Write(frame, 0, frame[1] + 2);
        }
    }
}
