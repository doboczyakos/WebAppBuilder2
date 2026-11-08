using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using WebAppBuilder.Designer.API.MinimalAPI;
using WebAppBuilder.Designer.Core;
using WebAppBuilder.Designer.Core.UserManagement;

namespace WebAppBuilder.Designer.API
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // Add services to the container.
            var authenticationConfigurationSection = builder.Configuration.GetSection(nameof(AuthenticationConfiguration));
            builder.Services.Configure<AuthenticationConfiguration>(authenticationConfigurationSection);
            builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(jwtBearerOptions =>
            {
                var authenticationConfiguration = authenticationConfigurationSection.Get<AuthenticationConfiguration>();

                if (!string.IsNullOrWhiteSpace(authenticationConfiguration?.CertificatePath))
                {
                    jwtBearerOptions.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuerSigningKey = true,
                        IssuerSigningKey = new X509SecurityKey(authenticationConfiguration.OpenCertificate()),
                        ValidateIssuer = false,
                        ValidateAudience = false
                    };
                }
                else
                {
                    throw new InvalidOperationException($"'{nameof(AuthenticationConfiguration)}.{nameof(AuthenticationConfiguration.CertificatePath)}' is required.");
                }
            });
            builder.Services.AddAuthorization();
            builder.Services.AddSingleton<ITokenProvider, JwtTokenProvider>();
            builder.Services.AddHttpContextAccessor();
            builder.Services.AddSingleton<ILoggedInUserIdProvider, LoggedInUserIdProvider>();

            builder.Services.Configure<JsonOptions>(opts =>
            {
                opts.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
            });

            builder.Services.AddCoreServices(builder.Configuration);

            builder.Services.AddEndpointsApiExplorer();
            builder.Services.AddSwaggerGen(c =>
            {
                c.SwaggerDoc("v1", new() { Title = "WebAppBuilder Designer API", Version = "v1.0" });

                c.AddSecurityDefinition("Bearer", new()
                {
                    Scheme = "Bearer",
                    BearerFormat = "JWT",
                    In = ParameterLocation.Header,
                    Description = "Please insert JWT with Bearer into field",
                    Name = "Authorization",
                    Type = SecuritySchemeType.ApiKey
                });

                c.AddSecurityRequirement(new ()
                {
                    {
                        new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } },
                        []
                    }
                });
            });

            var app = builder.Build();

            using (var scope = app.Services.CreateScope())
            {
                scope.ServiceProvider.GetRequiredService<WebAppBuilderDesignerDbContext>().Database.Migrate();
            }

            app.UseSwagger();
            app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "WebAppBuilder Designer API v1.0"));

            // Configure the HTTP request pipeline.

            //app.UseHttpsRedirection();

            app.UseAuthorization();

            app.MapServices();

            app.Run();
        }
    }
}
