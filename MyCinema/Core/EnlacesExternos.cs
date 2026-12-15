using System;
using System.Diagnostics;

namespace MyCinema.Core
{
    public class EnlacesExternos : IEnlacesExternos
    {
        public void Abrir(string url)
        {
            // Solo http/https: nunca lanzar por el shell algo que no sea una web.
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
                return;

            // UseShellExecute = true: Windows abre la URL con el navegador
            // predeterminado (en .NET 8 el default es false y fallaría).
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        }
    }
}
