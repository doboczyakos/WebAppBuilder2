using System.Transactions;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WebAppBuilder.Designer.Core;
using WebAppBuilder.Designer.Core.UserManagement;
using WebAppBuilder.Designer.Core.UserManagement.Model;

namespace WebAppBuilder.Designer.Test
{
    [TestFixture]
    public class UserOperationsTests
    {
        private ServiceProvider _serviceProvider = null!;
        private IServiceScope? _serviceScope;
        protected IServiceProvider ServiceProvider => _serviceScope?.ServiceProvider ?? _serviceProvider;

        private IDisposable? _transaction;

        [OneTimeSetUp]
        public void FixtureSetup()
        {
            var services = new ServiceCollection();

            var configuration = new ConfigurationBuilder()
               .SetBasePath(Directory.GetCurrentDirectory())
               .AddJsonFile("appsettings.json")
               .Build();

            services.Configure<MemoryCacheOptions>(configuration.GetSection(nameof(MemoryCacheOptions)));

            services.AddCoreServices(configuration);

            services.AddScoped<ILoggedInUserIdProvider, LoggedInUserIdProviderMock>();

            _serviceProvider = services.BuildServiceProvider(new ServiceProviderOptions
            {
                ValidateOnBuild = true,
                ValidateScopes = true
            });

            using (var serviceScope = _serviceProvider.CreateScope())
            {
                var dbContext = serviceScope.ServiceProvider.GetRequiredService<WebAppBuilderDesignerDbContext>();
                dbContext.Database.Migrate();
            }
        }

        [SetUp]
        public void Setup()
        {
            _serviceScope = _serviceProvider.CreateScope();
            _transaction = new TransactionScope(TransactionScopeAsyncFlowOption.Enabled);
        }

        [TearDown]
        public void TearDown()
        {
            _transaction?.Dispose();
            _serviceScope?.Dispose();
        }

        [OneTimeTearDown]
        public void FixtureTearDown()
        {
            _serviceProvider?.Dispose();
        }

        [Test]
        public async Task GivenARegisteredUser_WhenAuthenticate_ThenUserShouldBeReturned()
        {
            var userOperations = ServiceProvider.GetRequiredService<IUserOperations>();

            await userOperations.RegisterUser(new("Test User", "test", "Pass9876"));

            var user = await userOperations.Authenticate(new("test", "Pass9876"));

            user.Should().NotBeNull();
            user.Name.Should().Be("Test User");
            user.PasswordHash.Should().BeEmpty();
        }

        [Test]
        public async Task GivenARegisteredUser_WhenGetCurrentUser_ThenUserShouldBeReturned()
        {
            var userOperations = ServiceProvider.GetRequiredService<IUserOperations>();

            await userOperations.RegisterUser(new("Test User", "test", "Pass9876"));

            var user = await userOperations.GetCurrentUser();

            user.Should().NotBeNull();
            user.Name.Should().Be("Test User");
            user.PasswordHash.Should().BeEmpty();
        }

        [Test]
        public async Task GivenARegisteredUserAndProjects_WhenGetProjects_ThenProjectsShouldBeReturned()
        {
            var userOperations = ServiceProvider.GetRequiredService<IUserOperations>();

            await userOperations.RegisterUser(new("Test User", "test", "Pass9876"));
            var user = await userOperations.Authenticate(new("test", "Pass9876"));
            await userOperations.CreateProject(new CreateProjectRequest(user.Id, "Test project 1", "http://github.com/test", "test", "test@test.hu", "Pass1234", "/Models", "/Rules", "Resource.resx"));
            await userOperations.CreateProject(new CreateProjectRequest(user.Id, "Test project 2", "http://github.com/test", "test", "test@test.hu", "Pass1234", "/Models", "/Rules", "Resource.resx"));

            var projects = (await userOperations.GetProjects()).OrderBy(p => p.Id).ToArray();

            projects.Length.Should().Be(2);
            projects[0].Name.Should().Be("Test project 1");
            projects[1].Name.Should().Be("Test project 2");
        }

        [Test]
        public async Task GivenARegisteredUserAndProjects_WhenGetProjects_ThenGetProjectShouldReturnTheSame()
        {
            var userOperations = ServiceProvider.GetRequiredService<IUserOperations>();

            await userOperations.RegisterUser(new("Test User", "test", "Pass9876"));
            var user = await userOperations.Authenticate(new("test", "Pass9876"));
            await userOperations.CreateProject(new CreateProjectRequest(user.Id, "Test project 1", "http://github.com/test", "test", "test@test.hu", "Pass1234", "/Models", "/Rules", "Resource.resx"));
            await userOperations.CreateProject(new CreateProjectRequest(user.Id, "Test project 2", "http://github.com/test", "test", "test@test.hu", "Pass1234", "/Models", "/Rules", "Resource.resx"));

            var projects = (await userOperations.GetProjects()).OrderBy(p => p.Id).ToArray();

            foreach (var p in projects)
            {
                var userProject = await userOperations.GetProject(p.Id);
                userProject.Project.Should().BeEquivalentTo(p);
            }
        }

        [Test]
        public async Task GivenProjectsForNotCurrentUser_WhenGetProjects_ThenProjectsShouldNotBeReturned()
        {
            var userOperations = ServiceProvider.GetRequiredService<IUserOperations>();

            await userOperations.RegisterUser(new("Test User", "test", "Pass9876"));

            var user = await userOperations.Authenticate(new("test", "Pass9876"));
            await userOperations.CreateProject(new CreateProjectRequest(user.Id, "Test project 1", "http://github.com/test", "test", "test@test.hu", "Pass1234", "/Models", "/Rules", "Resource.resx"));
            await userOperations.CreateProject(new CreateProjectRequest(user.Id, "Test project 2", "http://github.com/test", "test", "test@test.hu", "Pass1234", "/Models", "/Rules", "Resource.resx"));

            var projects = (await userOperations.GetProjects()).OrderBy(p => p.Id).ToArray();

            await userOperations.RegisterUser(new("Test User2", "test2", "Pass9876"));

            (await userOperations.GetProjects()).Should().BeEmpty();

            foreach (var p in projects)
            {
                await userOperations.Awaiting(uo => uo.GetProject(p.Id)).Should().ThrowAsync<EntityNotFoundException<Project>>();
            }
        }

        [Test]
        public async Task GivenAnAuthenticatedUser_WhenCreateProject_ThenTheUserShouldStillAuthenticate()
        {
            var userOperations = ServiceProvider.GetRequiredService<IUserOperations>();

            await userOperations.RegisterUser(new("Test User", "test", "Pass9876"));
            var user = await userOperations.Authenticate(new("test", "Pass9876"));

            await userOperations.CreateProject(new CreateProjectRequest(user.Id, "Test project 1", "http://github.com/test", "test", "test@test.hu", "Pass1234", "/Models", "/Rules", "Resource.resx"));

            using var laterRequest = _serviceProvider.CreateScope();
            await laterRequest.ServiceProvider.GetRequiredService<IUserOperations>().Awaiting(uo => uo.Authenticate(new("test", "Pass9876"))).Should().NotThrowAsync();
        }

        [Test]
        public async Task GivenTheCurrentUser_WhenCreateProject_ThenTheUserShouldStillAuthenticate()
        {
            var userOperations = ServiceProvider.GetRequiredService<IUserOperations>();

            await userOperations.RegisterUser(new("Test User", "test", "Pass9876"));
            var user = await userOperations.GetCurrentUser();

            await userOperations.CreateProject(new CreateProjectRequest(user.Id, "Test project 1", "http://github.com/test", "test", "test@test.hu", "Pass1234", "/Models", "/Rules", "Resource.resx"));

            using var laterRequest = _serviceProvider.CreateScope();
            await laterRequest.ServiceProvider.GetRequiredService<IUserOperations>().Awaiting(uo => uo.Authenticate(new("test", "Pass9876"))).Should().NotThrowAsync();
        }
    }

    class LoggedInUserIdProviderMock : ILoggedInUserIdProvider
    {
        private readonly WebAppBuilderDesignerDbContext _webAppBuilderDesignerDbContext;

        public LoggedInUserIdProviderMock(WebAppBuilderDesignerDbContext webAppBuilderDesignerDbContext)
        {
            _webAppBuilderDesignerDbContext = webAppBuilderDesignerDbContext;
        }

        public int Get() => _webAppBuilderDesignerDbContext.Users.Select(u => u.Id).Max();
    }
}
