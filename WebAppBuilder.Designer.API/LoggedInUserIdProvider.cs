using WebAppBuilder.Designer.Core;

namespace WebAppBuilder.Designer.API
{
    public class LoggedInUserIdProvider : ILoggedInUserIdProvider
    {
        private readonly IHttpContextAccessor _httpContextAccessor;

        public LoggedInUserIdProvider(IHttpContextAccessor httpContextAccessor)
        {
            _httpContextAccessor = httpContextAccessor;
        }

        public int Get() => int.Parse(_httpContextAccessor.HttpContext?.User.Identity?.Name ?? "-1");
    }
}
