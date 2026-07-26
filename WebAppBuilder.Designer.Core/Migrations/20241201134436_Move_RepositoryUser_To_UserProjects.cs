using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WebAppBuilder.Designer.Core.Migrations
{
    /// <inheritdoc />
    public partial class Move_RepositoryUser_To_UserProjects : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                 name: "RepositoryUserEmail",
                 table: "UserProjects",
                 type: "nvarchar(max)",
                 nullable: false,
                 defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "RepositoryUserName",
                table: "UserProjects",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "RepositoryUserPassword",
                table: "UserProjects",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.Sql(@"UPDATE [dbo].[UserProjects] SET
                  [RepositoryUserEmail] = [Projects].[RepositoryUserEmail],
                  [RepositoryUserName] = [Projects].[RepositoryUserName],
                  [RepositoryUserPassword] = [Projects].[RepositoryUserPassword]
                FROM [dbo].[Projects]
                WHERE [ProjectId] = [Projects].[Id]");

            migrationBuilder.DropColumn(
                name: "RepositoryUserEmail",
                table: "Projects");

            migrationBuilder.DropColumn(
                name: "RepositoryUserName",
                table: "Projects");

            migrationBuilder.DropColumn(
                name: "RepositoryUserPassword",
                table: "Projects");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RepositoryUserEmail",
                table: "UserProjects");

            migrationBuilder.DropColumn(
                name: "RepositoryUserName",
                table: "UserProjects");

            migrationBuilder.DropColumn(
                name: "RepositoryUserPassword",
                table: "UserProjects");

            migrationBuilder.AddColumn<string>(
                name: "RepositoryUserEmail",
                table: "Projects",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "RepositoryUserName",
                table: "Projects",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "RepositoryUserPassword",
                table: "Projects",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");
        }
    }
}
