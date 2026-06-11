using Google.Apis.Auth.OAuth2;
using Google.Apis.Drive.v3;
using Google.Apis.Services;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace MyCinema.Services
{
    public class GoogleDriveService : IGoogleDriveService
    {
        private readonly DriveService _service;
        private readonly GoogleCredential _credential; // <--- GUARDAMOS LA CREDENCIAL

        private const string FolderId = "1G5nsP0gbNcrnDKakXWroqm3OQ6uxBknF";
        private const string CredentialsPath = "mycinema-project-c6968ba22457.json";

        public GoogleDriveService()
        {
            using (var stream = new FileStream(CredentialsPath, FileMode.Open, FileAccess.Read))
            {
                _credential = GoogleCredential.FromStream(stream)
                    .CreateScoped(DriveService.Scope.DriveReadonly);
            }

            _service = new DriveService(new BaseClientService.Initializer()
            {
                HttpClientInitializer = _credential,
                ApplicationName = "MyCinema"
            });
        }

        public async Task<List<Google.Apis.Drive.v3.Data.File>> GetVideosAsync()
        {
            var request = _service.Files.List();
            request.Q = $"'{FolderId}' in parents and trashed = false";
            // Extraemos más campos por si acaso
            request.Fields = "files(id, name, thumbnailLink, size, mimeType, webContentLink)";

            var result = await request.ExecuteAsync();
            return result.Files.ToList();
        }

        // --- LA MAGIA PARA VLC ---
        public async Task<string> GetDirectStreamLinkAsync(string fileId)
        {
            // 1. Pedimos un token de acceso temporal fresco a Google
            var token = await _credential.UnderlyingCredential.GetAccessTokenForRequestAsync();

            // 2. Construimos la URL REST de la API para descargar (alt=media) y le inyectamos el token
            string directUrl = $"https://www.googleapis.com/drive/v3/files/{fileId}?alt=media&acknowledgeAbuse=true&access_token={token}";

            return directUrl;
        }
    }
}