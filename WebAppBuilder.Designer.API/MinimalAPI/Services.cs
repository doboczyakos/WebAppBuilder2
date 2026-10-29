using WebAppBuilder.Designer.CSharp.Domain;
using WebAppBuilder.Designer.Core.SourceCode;
using WebAppBuilder.Designer.Core.SourceCode.Rules;
using WebAppBuilder.Designer.Core.SourceCode.ViewModels;
using WebAppBuilder.Designer.Core.UserManagement;
using WebAppBuilder.Designer.Core.UserManagement.Model;

namespace WebAppBuilder.Designer.API.MinimalAPI
{
    public static class Services
    {
        public static void MapServices(this WebApplication app)
        {
            app.MapPost("/Authenticate", async (AuthenticateRequest authenticateRequest, IUserOperations userOperations, ITokenProvider tokenProvider) =>
            {
                try
                {
                    var user = await userOperations.Authenticate(authenticateRequest);
                    return Results.Json(new { user.UserName, user.Name, Token = tokenProvider.Create(user.Id, []) });
                }
                catch (EntityNotFoundException<User>)
                {
                    return Results.BadRequest();
                }
            })
            .WithOpenApi();

            app.MapGet("/Projects", async (IUserOperations userOperations) =>
            {
                return (await userOperations.GetProjects()).Select(p => new
                {
                    p.Id,
                    p.Name
                });
            })
            .RequireAuthorization()
            .WithOpenApi();

            app.MapPost("/Project/Create", async (CreateProjectRequest createProjectRequest, IUserOperations userOperations) =>
            {
                await userOperations.CreateProject(createProjectRequest);
            })
            .WithOpenApi();

            app.MapPost("/User/Register", async (UserRegistrationRequest userRegistrationRequest, IUserOperations userOperations) =>
            {
                await userOperations.RegisterUser(userRegistrationRequest);
            })
            .WithOpenApi();

            app.MapGet("/ViewModels/{projectId}", async (int projectId, ISourceCodeOperations sourceCodeOperations) =>
            {
                return await sourceCodeOperations.GetViewModels(projectId);
            })
            .RequireAuthorization()
            .WithOpenApi();

            app.MapGet("/ViewModel/{projectId}/{name}", async (int projectId, string name, ISourceCodeOperations sourceCodeOperations) =>
            {
                return await sourceCodeOperations.GetViewModel(projectId, name);
            })
            .RequireAuthorization()
            .WithOpenApi();

            app.MapPost("/ViewModel", async (ViewModelDescriptor viewModelDescriptor, ISourceCodeOperations sourceCodeOperations) =>
            {
                await sourceCodeOperations.SaveViewModel(viewModelDescriptor);
            })
            .RequireAuthorization()
            .WithOpenApi();
        }
    }
}
