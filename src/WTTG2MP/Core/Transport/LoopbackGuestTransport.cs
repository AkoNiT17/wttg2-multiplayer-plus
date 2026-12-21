using System;
using System.Collections.Generic;
using WTTG2MP.Core.Protocol;

namespace WTTG2MP.Core.Transport
{
    /// <summary>
    /// The solo test's transport: a host whose one guest lives in the same process (one player switches between the hacker and
    /// the director). Listening opens one connection at once and sends the guest's Hello; the guest answers every Ping with a
    /// Pong (the host's heartbeat), and <see cref="GuestSend"/> queues the guest's own messages (Ready, the director's plays).
    /// Everything the host sends to the guest is decoded and queued for <see cref="TakeForGuest"/>; the session layer's own
    /// messages (Welcome, Ping, phase changes) are not passed on. No threads: events wait for <see cref="Poll"/>.
    /// </summary>
    public sealed class LoopbackGuestTransport : ITransport
    {
        public const int GuestConnection = 1;

        enum Kind { Connected, Data, Disconnected }

        struct Evt { public Kind K; public byte[] P; public string R; }

        readonly Queue<Evt> events = new Queue<Evt>();
        readonly Queue<IMessage> toGuest = new Queue<IMessage>();
        readonly HelloMsg hello;
        bool listening;
        bool open;

        /// <param name="hello">The guest's Hello (the same mod version, game build and mode as the host).</param>
        public LoopbackGuestTransport(HelloMsg hello)
        {
            if (hello == null) throw new ArgumentNullException("hello");
            this.hello = hello;
        }

        public event Action<int> Connected;
        public event Action<int, string> Disconnected;
        public event Action<int, byte[]> Received;

        public bool IsListening { get { return listening; } }
        public int ListenPort { get { return 0; } }
        /// <summary>The in-process guest's connection is open.</summary>
        public bool GuestOpen { get { return open; } }
        /// <summary>Messages the host sent to the guest and nobody took yet.</summary>
        public int Pending { get { return toGuest.Count; } }

        public void Listen(int port)
        {
            listening = true;
            open = true;
            events.Enqueue(new Evt { K = Kind.Connected });
            events.Enqueue(new Evt { K = Kind.Data, P = Codec.Encode(hello) });
        }

        public int Connect(string host, int port)
        {
            throw new NotSupportedException("the loopback transport only hosts");
        }

        /// <summary>The host sends to the in-process guest.</summary>
        public void Send(int connectionId, byte[] payload)
        {
            if (!open || connectionId != GuestConnection || payload == null || payload.Length == 0) return;
            MsgType type;
            IMessage msg;
            try
            {
                msg = Codec.Decode(payload, out type);
            }
            catch (ProtocolException)
            {
                return;
            }
            if (msg == null) return;
            switch (type)
            {
                case MsgType.Ping:
                    var ping = (PingMsg)msg;
                    GuestSend(new PongMsg { Seq = ping.Seq, EchoMs = ping.SentMs });
                    return;
                case MsgType.Welcome:
                case MsgType.Reject:
                case MsgType.Pong:
                case MsgType.PhaseChanged:
                case MsgType.Bye:
                    return;
            }
            toGuest.Enqueue(msg);
            while (toGuest.Count > 4096) toGuest.Dequeue(); // nobody takes them: keep the newest
        }

        /// <summary>The in-process guest sends to the host; false when the connection is closed.</summary>
        public bool GuestSend(IMessage msg)
        {
            if (!open || msg == null) return false;
            events.Enqueue(new Evt { K = Kind.Data, P = Codec.Encode(msg) });
            return true;
        }

        /// <summary>The next message the host sent to the guest, null when there is none.</summary>
        public IMessage TakeForGuest()
        {
            return toGuest.Count > 0 ? toGuest.Dequeue() : null;
        }

        public void Disconnect(int connectionId, string reason)
        {
            if (!open || connectionId != GuestConnection) return;
            open = false;
            toGuest.Clear();
            events.Enqueue(new Evt { K = Kind.Disconnected, R = reason });
        }

        public int Poll(int maxEvents)
        {
            int n = 0;
            while (n < maxEvents && events.Count > 0)
            {
                Evt e = events.Dequeue();
                n++;
                switch (e.K)
                {
                    case Kind.Connected:
                        if (Connected != null) Connected(GuestConnection);
                        break;
                    case Kind.Data:
                        if (Received != null) Received(GuestConnection, e.P);
                        break;
                    case Kind.Disconnected:
                        if (Disconnected != null) Disconnected(GuestConnection, e.R);
                        break;
                }
            }
            return n;
        }

        public void Close()
        {
            listening = false;
            open = false;
            events.Clear();
            toGuest.Clear();
        }

        public void Dispose()
        {
            Close();
        }
    }
}
