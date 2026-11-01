namespace WebAppBuilder.Designer.Core.UserManagement.Model
{
    public class Project : EntityBase
    {
        public required string Name { get; set; }

        public required string RepositoryPath { get; set; }

        public required string ViewModelsFolder { get; set; }

        public required string RulesFolder { get; set; }

        public required string ResourcesFile { get; set; }
    }
}
