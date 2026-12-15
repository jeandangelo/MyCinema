namespace MyCinema.Core
{
    // Abrir una URL en el navegador (ej. el tráiler en YouTube).
    // Va detrás de una interfaz por la misma razón que IDialogService: el
    // ViewModel decide QUÉ abrir, pero CÓMO se abre (Process.Start, shell de
    // Windows) es un detalle de la plataforma que no debe vivir en él.
    public interface IEnlacesExternos
    {
        void Abrir(string url);
    }
}
