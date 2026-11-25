using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace MiniHelldivers
{
    // TCP direct-connect prototype. No discovery service, relay or account dependency.
    internal sealed class LanLink : IDisposable
    {
        internal const int MaxPacket = 256 * 1024;
        private readonly TcpClient socket;
        private readonly object gate = new object();
        private readonly Queue<byte[]> incoming = new Queue<byte[]>(), outgoing = new Queue<byte[]>();
        private readonly SemaphoreSlim pending = new SemaphoreSlim(0, 1);
        private readonly CancellationTokenSource stop = new CancellationTokenSource();
        private byte[] latestWorld;
        private int inboxBytes, outboxBytes, closed;
        internal bool Closed => Volatile.Read(ref closed) != 0;
        internal LanLink(TcpClient socket)
        {
            this.socket = socket;
            socket.NoDelay = true;
            _ = Task.Run(ReadLoop);
            _ = Task.Run(WriteLoop);
        }
        internal byte[] Receive()
        {
            lock (gate)
            {
                if (incoming.Count == 0) return null;
                byte[] data = incoming.Dequeue(); inboxBytes -= data.Length; return data;
            }
        }
        internal void Send(byte[] data, bool replaceable = false)
        {
            if (Closed || data.Length == 0 || data.Length > MaxPacket) return;
            lock (gate)
            {
                if (replaceable) latestWorld = data;
                else
                {
                    if (outgoing.Count >= 128 || outboxBytes + data.Length > MaxPacket * 2) { Dispose(); return; }
                    outgoing.Enqueue(data); outboxBytes += data.Length;
                }
                if (pending.CurrentCount == 0) pending.Release();
            }
        }
        private async Task ReadLoop()
        {
            try
            {
                var stream = socket.GetStream();
                var header = new byte[4];
                while (!Closed)
                {
                    await ReadExact(stream, header, stop.Token).ConfigureAwait(false);
                    int length = IPAddress.NetworkToHostOrder(BitConverter.ToInt32(header, 0));
                    if (length < 1 || length > MaxPacket) break;
                    var data = new byte[length];
                    await ReadExact(stream, data, stop.Token).ConfigureAwait(false);
                    lock (gate)
                    {
                        if (incoming.Count >= 128 || inboxBytes + data.Length > MaxPacket * 12) break;
                        incoming.Enqueue(data); inboxBytes += length;
                    }
                }
            }
            catch (IOException) { }
            catch (SocketException) { }
            catch (InvalidOperationException) { }
            catch (OperationCanceledException) { }
            finally { Dispose(); }
        }
        private async Task WriteLoop()
        {
            try
            {
                var stream = socket.GetStream();
                while (!Closed)
                {
                    await pending.WaitAsync(stop.Token).ConfigureAwait(false);
                    while (!Closed)
                    {
                        byte[] data;
                        lock (gate)
                        {
                            if (outgoing.Count > 0) { data = outgoing.Dequeue(); outboxBytes -= data.Length; }
                            else { data = latestWorld; latestWorld = null; }
                        }
                        if (data == null) break;
                        byte[] header = BitConverter.GetBytes(IPAddress.HostToNetworkOrder(data.Length));
                        await stream.WriteAsync(header, 0, header.Length, stop.Token).ConfigureAwait(false);
                        await stream.WriteAsync(data, 0, data.Length, stop.Token).ConfigureAwait(false);
                    }
                }
            }
            catch (IOException) { }
            catch (SocketException) { }
            catch (InvalidOperationException) { }
            catch (OperationCanceledException) { }
            finally { Dispose(); }
        }
        private static async Task ReadExact(NetworkStream stream, byte[] buffer, CancellationToken token)
        {
            for (int offset = 0; offset < buffer.Length;)
            {
                int count = await stream.ReadAsync(buffer, offset, buffer.Length - offset, token).ConfigureAwait(false);
                if (count == 0) throw new EndOfStreamException();
                offset += count;
            }
        }
        public void Dispose()
        {
            if (Interlocked.Exchange(ref closed, 1) != 0) return;
            stop.Cancel(); socket.Close();
        }
    }
}
