using MyCinema.Models;

namespace MyCinema.Core
{
    public class SessionService : ISessionService
    {
        public UserProfile CurrentProfile { get; set; }
        public UserProfile PendingProfile { get; set; }
    }
}