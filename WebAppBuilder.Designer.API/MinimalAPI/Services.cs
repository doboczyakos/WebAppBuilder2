using System.ComponentModel.DataAnnotations;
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

            app.MapGet("/ViewModel/{projectId}/{name}", (int projectId, string name, ISourceCodeOperations sourceCodeOperations) =>
                Respond(() => sourceCodeOperations.GetViewModel(projectId, name)))
            .RequireAuthorization()
            .WithOpenApi();

            app.MapGet("/Rules/References/{projectId}/{name}", (int projectId, string name, ISourceCodeOperations sourceCodeOperations) =>
                Respond(() => sourceCodeOperations.GetRuleReferences(projectId, name)))
            .RequireAuthorization()
            .WithOpenApi();

            app.MapGet("/Rules/{projectId}/{name}", (int projectId, string name, ISourceCodeOperations sourceCodeOperations) =>
                Respond(() => sourceCodeOperations.GetRules(projectId, name)))
            .RequireAuthorization()
            .WithOpenApi();

            app.MapPost("/Rules", (SaveRulesRequest saveRulesRequest, ISourceCodeOperations sourceCodeOperations) =>
                Respond(() => sourceCodeOperations.SaveRules(saveRulesRequest)))
            .RequireAuthorization()
            .WithOpenApi();

            app.MapPost("/ViewModel", async (ViewModelDescriptor viewModelDescriptor, ISourceCodeOperations sourceCodeOperations) =>
            {
                try
                {
                    await sourceCodeOperations.SaveViewModel(viewModelDescriptor);
                    return Results.NoContent();
                }
                catch (ValidationException ex)
                {
                    return Results.BadRequest(new { message = ex.Message });
                }
            })
            .RequireAuthorization()
            .WithOpenApi();
        }

        private static async Task<IResult> Respond<T>(Func<Task<T>> operation)
        {
            try
            {
                return Results.Ok(await operation());
            }
            catch (RulesSourceConflictException ex)
            {
                return Results.Conflict(new { message = ex.Message });
            }
            catch (Exception ex) when (ex is ValidationException or ArgumentException)
            {
                return Results.BadRequest(new { message = ex.Message });
            }
            catch (FileNotFoundException)
            {
                return Results.NotFound();
            }
        }
    }
}
