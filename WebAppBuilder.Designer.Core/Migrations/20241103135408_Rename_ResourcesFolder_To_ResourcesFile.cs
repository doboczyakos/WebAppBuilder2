using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WebAppBuilder.Designer.Core.Migrations
{
    /// <inheritdoc />
    public partial class Rename_ResourcesFolder_To_ResourcesFile : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "ResourcesFolder",
                table: "Projects",
                newName: "ResourcesFile");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "ResourcesFile",
                table: "Projects",
                newName: "ResourcesFolder");
        }
    }
}
