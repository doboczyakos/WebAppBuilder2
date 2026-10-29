using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WebAppBuilder.Designer.Core.SourceCode;
using WebAppBuilder.Designer.Core.SourceCode.ViewModels;
using WebAppBuilder.Designer.Core.UserManagement;

namespace WebAppBuilder.Designer.Core
{
    public static class ServiceCollectionExtensions
    {
        public static IServiceCollection AddCoreServices(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddDbContext<WebAppBuilderDesignerDbContext>(options => options.UseSqlServer(configuration.GetConnectionString(nameof(WebAppBuilderDesignerDbContext))));
            services.AddScoped<IUserOperations, UserOperations>();
            services.AddSingleton<IPasswordEncryptor, PasswordEncryptor>();

            var sourceCodeOperationsConfigurationSection = configuration.GetSection(nameof(SourceCodeOperationsConfiguration));
            services.Configure<SourceCodeOperationsConfiguration>(sourceCodeOperationsConfigurationSection);
            services.AddScoped<ISourceCodeOperations, SourceCodeOperations>();

            services.AddSingleton<ISourceCodeReader, SourceCodeReader>();
            services.AddSingleton<ISourceCodeWriter, SourceCodeWriter>();

            return services;
        }
    }
}
