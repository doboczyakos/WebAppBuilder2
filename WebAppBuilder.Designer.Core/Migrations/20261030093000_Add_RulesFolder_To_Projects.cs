using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WebAppBuilder.Designer.Core.Migrations
{
    /// <inheritdoc />
    public partial class Add_RulesFolder_To_Projects : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "RulesFolder",
                table: "Projects",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.Sql("UPDATE [dbo].[Projects] SET [RulesFolder] = [ViewModelsFolder]");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RulesFolder",
                table: "Projects");
        }
    }
}
