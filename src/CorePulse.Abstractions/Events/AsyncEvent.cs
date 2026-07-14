using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace CorePulse.Events
{
    /// <summary>
    /// Evento assíncrono com múltiplos handlers — invocados sequencialmente.
    /// Compat netstandard2.0 via <c>Microsoft.Bcl.AsyncInterfaces</c>.
    /// </summary>
    public sealed class AsyncEvent<TEventArgs>
    {
        private readonly List<Func<TEventArgs, Task>> _handlers = new List<Func<TEventArgs, Task>>();
        private readonly object _lock = new object();

        public void AddHandler(Func<TEventArgs, Task> handler)
        {
            if (handler is null) throw new ArgumentNullException(nameof(handler));
            lock (_lock) _handlers.Add(handler);
        }

        public void RemoveHandler(Func<TEventArgs, Task> handler)
        {
            if (handler is null) return;
            lock (_lock) _handlers.Remove(handler);
        }

        public async Task InvokeAsync(TEventArgs args)
        {
            List<Func<TEventArgs, Task>> snapshot;
            lock (_lock) snapshot = new List<Func<TEventArgs, Task>>(_handlers);

            foreach (var h in snapshot)
            {
                await h(args).ConfigureAwait(false);
            }
        }

        public int HandlerCount
        {
            get
            {
                lock (_lock) return _handlers.Count;
            }
        }

        public static AsyncEvent<TEventArgs> operator +(AsyncEvent<TEventArgs>? ev, Func<TEventArgs, Task> handler)
        {
            ev ??= new AsyncEvent<TEventArgs>();
            ev.AddHandler(handler);
            return ev;
        }

        public static AsyncEvent<TEventArgs> operator -(AsyncEvent<TEventArgs>? ev, Func<TEventArgs, Task> handler)
        {
            ev?.RemoveHandler(handler);
            return ev ?? new AsyncEvent<TEventArgs>();
        }
    }
}