using System;
using System.Threading;

namespace Suscripciones.App.Services;

/// <summary>
/// Garantiza una sola instancia. Si se abre una segunda, avisa a la primera para que muestre su ventana.
/// </summary>
public sealed class SingleInstance : IDisposable
{
    private const string MutexName = @"Local\Suscripciones.SingleInstance.v1";
    private const string EventName = @"Local\Suscripciones.ShowWindow.v1";

    private readonly Mutex _mutex;
    private readonly EventWaitHandle _showEvent;
    private readonly CancellationTokenSource _cts = new();
    private bool _owned;

    public SingleInstance()
    {
        _mutex = new Mutex(initiallyOwned: true, MutexName, out _owned);
        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, EventName);
    }

    public bool IsFirstInstance => _owned;

    /// <summary>Pide a la instancia que ya está en ejecución que se muestre.</summary>
    public void SignalExisting() => _showEvent.Set();

    /// <summary>Escucha (en un hilo de fondo) las peticiones de otras instancias.</summary>
    public void Listen(Action onShowRequested)
    {
        var thread = new Thread(() =>
        {
            var handles = new[] { _showEvent, _cts.Token.WaitHandle };
            while (WaitHandle.WaitAny(handles) == 0)
                onShowRequested();
        })
        {
            IsBackground = true,
            Name = "SingleInstanceListener"
        };
        thread.Start();
    }

    public void Dispose()
    {
        _cts.Cancel();
        if (_owned)
        {
            try { _mutex.ReleaseMutex(); } catch (ApplicationException) { }
            _owned = false;
        }
        _mutex.Dispose();
        _showEvent.Dispose();
        _cts.Dispose();
    }
}
