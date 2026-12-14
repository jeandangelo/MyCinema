using System;
using System.Threading;

namespace MyCinema.Core
{
    // Garantiza que MyCinema se abra UNA sola vez por usuario de Windows.
    //
    // Cómo funciona (dos objetos con nombre del sistema operativo):
    //  - Un Mutex: el primer proceso lo crea y lo retiene mientras vive. Si al
    //    arrancar el Mutex ya existe, es que hay otra MyCinema abierta.
    //  - Un EventWaitHandle: la segunda instancia lo "toca" antes de cerrarse
    //    y la primera, que lo está escuchando, trae su ventana al frente.
    //
    // El prefijo "Local\" los limita a la sesión de Windows actual.
    public sealed class InstanciaUnica : IDisposable
    {
        private const string NombreMutex = @"Local\MyCinema.InstanciaUnica";
        private const string NombreEvento = @"Local\MyCinema.Activar";

        private readonly Mutex _mutex;
        private readonly EventWaitHandle _evento;
        private RegisteredWaitHandle _espera;

        public bool EsPrimera { get; }

        public InstanciaUnica()
        {
            _mutex = new Mutex(true, NombreMutex, out bool creadoNuevo);
            EsPrimera = creadoNuevo;
            _evento = new EventWaitHandle(false, EventResetMode.AutoReset, NombreEvento);
        }

        // Solo la segunda instancia: pide a la primera que se muestre.
        public void AvisarALaPrimera() => _evento.Set();

        // Solo la primera instancia: ejecuta `alActivar` cada vez que otra
        // instancia intente abrirse. Corre en un hilo del pool, así que
        // quien lo use debe volver al hilo de UI (Dispatcher).
        public void EscucharActivaciones(Action alActivar)
        {
            _espera = ThreadPool.RegisterWaitForSingleObject(
                _evento, (_, __) => alActivar(), null, Timeout.Infinite, executeOnlyOnce: false);
        }

        public void Dispose()
        {
            _espera?.Unregister(null);
            if (EsPrimera) _mutex.ReleaseMutex();
            _mutex.Dispose();
            _evento.Dispose();
        }
    }
}
