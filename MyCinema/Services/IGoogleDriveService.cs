using System.Collections.Generic;
using System.Threading.Tasks;
using Google.Apis.Drive.v3.Data;

namespace MyCinema.Services
{
    public interface IGoogleDriveService
    {
        Task<List<File>> GetVideosAsync();
        Task<string> GetDirectStreamLinkAsync(string fileId);
    }
}