using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Events;
using CorePulse.Primitives;
using CorePulse.Transports;

namespace CorePulse.Transports.InMemory
{
    /// <summary>
    /// Fila virtual InMemory: backlog + DLQ + ordem por PartitionKey.
    /// Usada por <see cref="InMemoryTransport"/> para armazenar mensagens entregues/pending/DLQ
    /// por endpoint. Permite inspeção pelo TestHarness.
    /// </summary>
    internal sealed class InMemoryQueue
    {
        private readonly object _lock = new object();
        private readonly Queue<DeliveredMessage> _backlog = new Queue<DeliveredMessage>();
        private readonly Queue<DeliveredMessage> _dlq = new Queue<DeliveredMessage>();

        public EndpointSpec Endpoint { get; }
        public int BacklogCount { get { lock (_lock) return _backlog.Count; } }
        public int DlqCount { get { lock (_lock) return _dlq.Count; } }

        public InMemoryQueue(EndpointSpec endpoint)
        {
            Endpoint = endpoint ?? throw new ArgumentNullException(nameof(endpoint));
        }

        public void Enqueue(DeliveredMessage msg)
        {
            if (msg is null) throw new ArgumentNullException(nameof(msg));
            lock (_lock) _backlog.Enqueue(msg);
        }

        public DeliveredMessage? Dequeue()
        {
            lock (_lock)
            {
                if (_backlog.Count == 0) return null;
                return _backlog.Dequeue();
            }
        }

        public void MoveToDlq(DeliveredMessage msg)
        {
            if (msg is null) throw new ArgumentNullException(nameof(msg));
            lock (_lock) _dlq.Enqueue(msg);
        }

        public IReadOnlyList<DeliveredMessage> SnapshotDlq()
        {
            lock (_lock) return new List<DeliveredMessage>(_dlq);
        }

        public IReadOnlyList<DeliveredMessage> SnapshotBacklog()
        {
            lock (_lock) return new List<DeliveredMessage>(_backlog);
        }

        public void Clear()
        {
            lock (_lock)
            {
                _backlog.Clear();
                _dlq.Clear();
            }
        }
    }
}