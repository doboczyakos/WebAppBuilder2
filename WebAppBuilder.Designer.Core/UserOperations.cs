using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using WebAppBuilder.Designer.Core.UserManagement.Model;

namespace WebAppBuilder.Designer.Core.UserManagement
{
    public record AuthenticateRequest(string UserName, string Password);
    public record UserRegistrationRequest(string Name, string UserName, string Password);
    public record CreateProjectRequest(int UserId, string Name, string RepositoryPath, string RepositoryUserName, string RepositoryUserEmail, string RepositoryUserPassword, string ViewModelsFolder, string RulesFolder, string ResourcesFile);

    public interface IUserOperations
    {
        Task<User> Authenticate(AuthenticateRequest authenticateRequest);
        Task<User> GetCurrentUser();
        Task<Project[]> GetProjects();
        Task<UserProject> GetProject(int id);

        Task RegisterUser(UserRegistrationRequest userRegistrationRequest);
        Task CreateProject(CreateProjectRequest createProjectRequest);
    }

    public class UserOperations : IUserOperations
    {
        private readonly WebAppBuilderDesignerDbContext _webAppBuilderDesignerDbContext;
        private readonly ILoggedInUserIdProvider _loggedInUserIdProvider;
        private readonly IPasswordEncryptor _passwordEncryptor;

        public UserOperations(WebAppBuilderDesignerDbContext webAppBuilderDesignerDbContext, ILoggedInUserIdProvider loggedInUserIdProvider, IPasswordEncryptor passwordEncryptor)
        {
            _webAppBuilderDesignerDbContext = webAppBuilderDesignerDbContext;
            _loggedInUserIdProvider = loggedInUserIdProvider;
            _passwordEncryptor = passwordEncryptor;
        }

        public async Task<User> Authenticate(AuthenticateRequest authenticateRequest)
        {
            var user = await _webAppBuilderDesignerDbContext.Users.AsNoTracking().SingleOrDefaultAsync(u => u.UserName == authenticateRequest.UserName) ?? throw new EntityNotFoundException<User>(authenticateRequest.UserName);
            if (string.Equals(user.PasswordHash, Convert.ToBase64String(SHA1.HashData(Encoding.Unicode.GetBytes(authenticateRequest.Password + user.Salt))), StringComparison.Ordinal))
            {
                user.PasswordHash = string.Empty;
                return user;
            }
            throw new EntityNotFoundException<User>(authenticateRequest.UserName);
        }

        public async Task<User> GetCurrentUser()
        {
            var userId = _loggedInUserIdProvider.Get();
            var user = (await _webAppBuilderDesignerDbContext.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId)) ?? throw new EntityNotFoundException<User>(userId);
            user.PasswordHash = string.Empty;
            return user;
        }

        public async Task CreateProject(CreateProjectRequest createProjectRequest)
        {
            var userProject = new UserProject
            {
                UserId = createProjectRequest.UserId,
                User = await _webAppBuilderDesignerDbContext.Users.SingleOrDefaultAsync(u => u.Id == createProjectRequest.UserId) ?? throw new EntityNotFoundException<User>(createProjectRequest.UserId),
                Project = new Project
                {
                    Name = createProjectRequest.Name,
                    RepositoryPath = createProjectRequest.RepositoryPath,
                    ViewModelsFolder = createProjectRequest.ViewModelsFolder,
                    RulesFolder = createProjectRequest.RulesFolder,
                    ResourcesFile = createProjectRequest.ResourcesFile
                },
                RepositoryUserName = createProjectRequest.RepositoryUserName,
                RepositoryUserEmail = createProjectRequest.RepositoryUserEmail,
                RepositoryUserPassword = _passwordEncryptor.Encrypt(createProjectRequest.RepositoryUserPassword)
            };

            _webAppBuilderDesignerDbContext.UserProjects.Add(userProject);

            await _webAppBuilderDesignerDbContext.SaveChangesAsync();
        }

        public async Task<UserProject> GetProject(int id)
        {
            var userId = _loggedInUserIdProvider.Get();
            return await _webAppBuilderDesignerDbContext.UserProjects.Where(up => up.ProjectId == id && up.UserId == userId).Include(up => up.Project).SingleOrDefaultAsync() ?? throw new EntityNotFoundException<Project>(id);
        }

        public async Task<Project[]> GetProjects()
        {
            var userId = _loggedInUserIdProvider.Get();
            return await _webAppBuilderDesignerDbContext.UserProjects.Where(up => up.UserId == userId).Select(up => up.Project).ToArrayAsync();
        }

        public async Task RegisterUser(UserRegistrationRequest userRegistrationRequest)
        {
            var salt = Guid.NewGuid().ToString("N");
            var passwordHash = Convert.ToBase64String(SHA1.HashData(Encoding.Unicode.GetBytes(userRegistrationRequest.Password + salt)));
            var user = new User
            {
                Name = userRegistrationRequest.Name,
                UserName = userRegistrationRequest.UserName,
                PasswordHash = passwordHash,
                Salt = salt
            };

            _webAppBuilderDesignerDbContext.Users.Add(user);

            await _webAppBuilderDesignerDbContext.SaveChangesAsync();
        }
    }
}
