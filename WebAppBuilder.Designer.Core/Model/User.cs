namespace WebAppBuilder.Designer.Core.UserManagement.Model
{
    public class User : EntityBase
    {
        public required string Name { get; set; }

        public required string UserName { get; set; }

        public required string PasswordHash { get; set; }

        public required string Salt { get; set; }
    }

    public class UserProject
    {
        public required int UserId { get; set; }
        public required User User { get; set; }

        public int ProjectId { get; set; }
        public required Project Project { get; set; }

        public required string RepositoryUserName { get; set; }

        public required string RepositoryUserEmail { get; set; }

        public required string RepositoryUserPassword { get; set; }
    }
}
