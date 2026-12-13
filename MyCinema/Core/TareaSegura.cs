using System;
using System.Threading.Tasks;

namespace MyCinema.Core
{
    // Lanzar una tarea "sin esperarla" de forma segura.
    //
    // EL PROBLEMA: en los constructores de los ViewModels no se puede usar
    // await, así que las cargas iniciales se lanzaban como `_ = LoadAsync();`.
    // El `_ =` descarta la Task... y con ella cualquier excepción. Si TMDB no
    // respondía o la base estaba ocupada, la pantalla quedaba vacía, sin aviso
    // y sin nada en crash.log (el evento UnobservedTaskException solo salta
    // cuando el recolector de basura pasa, o sea tarde o nunca).
    //
    // LA SOLUCIÓN: una sola autoridad para "qué pasa cuando algo en segundo
    // plano falla". En vez de copiar un try/catch en cada pantalla:
    //
    //     LoadAsync().SinEsperar("cargar la biblioteca", _dialogService);
    //
    // Regla del proyecto: no usar `_ = AlgoAsync();`, usar SinEsperar.
    public static class TareaSegura
    {
        // `async void` a propósito y SOLO aquí: es el único método que puede
        // "soltar" una tarea, porque nada se le escapa (atrapa todo adentro).
        //
        // Al hacer `await` dentro, la continuación vuelve al hilo de la UI
        // (el SynchronizationContext de WPF), así que mostrar el aviso es seguro.
        public static async void SinEsperar(
            this Task tarea,
            string queHacia,
            IDialogService avisar = null)
        {
            try
            {
                await tarea;
            }
            catch (Exception ex)
            {
                RegistroErrores.Registrar($"SinEsperar ({queHacia})", ex);

                // Sin servicio de diálogos (ej. tareas de fondo que no son
                // críticas) solo queda en el log.
                avisar?.ShowMessage(
                    $"No se pudo {queHacia}.\n\n{ex.Message}\n\n" +
                    "El detalle quedó en logs\\crash.log.");
            }
        }
    }
}
