using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.Sockets;
using System.Threading;

namespace TheShift.Network
{
    /// <summary>
    /// One TCP link to another player. A reader thread splits the stream into messages and queues them for the main
    /// thread; a writer thread sends queued frames so a slow peer never stalls the game.
    /// </summary>
    public sealed class LanConnection
    {
        private readonly TcpClient _client;
        private readonly NetworkStream _stream;
        private readonly ConcurrentQueue<byte[]> _incoming = new ConcurrentQueue<byte[]>();
        private readonly BlockingCollection<byte[]> _outgoing = new BlockingCollection<byte[]>(new ConcurrentQueue<byte[]>());
        private volatile bool _closed;

        public bool Closed => _closed;
        public string Error { get; private set; }

        public LanConnection(TcpClient client)
        {
            _client = client;
            _client.NoDelay = true;
            _stream = client.GetStream();
            new Thread(ReadLoop) { IsBackground = true, Name = "LAN read" }.Start();
            new Thread(WriteLoop) { IsBackground = true, Name = "LAN write" }.Start();
        }

        public void Send(byte[] frame)
        {
            if (_closed)
            {
                return;
            }
            try
            {
                _outgoing.Add(frame);
            }
            catch (InvalidOperationException)
            {
                // Closed between the check and the add.
            }
        }

        public bool TryReceive(out byte[] message)
        {
            return _incoming.TryDequeue(out message);
        }

        public void Close()
        {
            if (_closed)
            {
                return;
            }
            _closed = true;
            _outgoing.CompleteAdding();
            try
            {
                _client.Close();
            }
            catch (Exception)
            {
                // Already gone.
            }
        }

        private void ReadLoop()
        {
            var header = new byte[4];
            try
            {
                while (!_closed)
                {
                    ReadExactly(header, 4);
                    int length = header[0] | (header[1] << 8) | (header[2] << 16) | (header[3] << 24);
                    if (length < 1 || length > LanProtocol.MaxMessageBytes)
                    {
                        throw new InvalidDataException($"Bad message length {length}");
                    }
                    var message = new byte[length];
                    ReadExactly(message, length);
                    _incoming.Enqueue(message);
                }
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        private void ReadExactly(byte[] buffer, int count)
        {
            int read = 0;
            while (read < count)
            {
                int n = _stream.Read(buffer, read, count - read);
                if (n <= 0)
                {
                    throw new EndOfStreamException("Connection closed");
                }
                read += n;
            }
        }

        private void WriteLoop()
        {
            try
            {
                foreach (byte[] frame in _outgoing.GetConsumingEnumerable())
                {
                    _stream.Write(frame, 0, frame.Length);
                }
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        private void Fail(Exception e)
        {
            if (!_closed)
            {
                Error = e.Message;
            }
            Close();
        }
    }
}
