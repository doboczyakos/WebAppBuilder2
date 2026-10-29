using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Xml;
using LibGit2Sharp;
using LibGit2Sharp.Handlers;
using Microsoft.Extensions.Options;
using WebAppBuilder.Designer.Core.UserManagement;
using WebAppBuilder.Designer.Core.UserManagement.Model;
using WebAppBuilder.Designer.CSharp.Parsing;
using WebAppBuilder.Designer.CSharp.Domain;
using WebAppBuilder.Designer.Core.SourceCode.ViewModels;

namespace WebAppBuilder.Designer.Core.SourceCode
{
    public interface ISourceCodeOperations
    {
        Task<string[]> GetViewModels(int projectId);
        Task<ViewModelDescriptor> GetViewModel(int projectId, string name);
        Task SaveViewModel(ViewModelDescriptor viewModelDescriptor);
    }

    public class SourceCodeOperationsConfiguration
    {
        public required string WorkingDirectory { get; set; }
    }

    public class SourceCodeOperations : ISourceCodeOperations
    {
        private readonly IUserOperations _userOperations;
        private readonly IPasswordEncryptor _passwordEncryptor;
        private readonly SourceCodeOperationsConfiguration _sourceCodeOperationsConfiguration;
        private readonly ISourceCodeReader _sourceCodeReader;
        private readonly ISourceCodeWriter _sourceCodeWriter;

        public SourceCodeOperations(IUserOperations userOperations, IPasswordEncryptor passwordEncryptor, IOptions<SourceCodeOperationsConfiguration> sourceCodeOperationsConfiguration,
            ISourceCodeReader sourceCodeReader, ISourceCodeWriter sourceCodeWriter)
        {
            _userOperations = userOperations;
            _passwordEncryptor = passwordEncryptor;
            _sourceCodeOperationsConfiguration = sourceCodeOperationsConfiguration.Value;
            _sourceCodeReader = sourceCodeReader;
            _sourceCodeWriter = sourceCodeWriter;
        }

        public async Task<ViewModelDescriptor> GetViewModel(int projectId, string name)
        {
            var userProject = await _userOperations.GetProject(projectId);
            var workingDirectory = EnsureRepository(userProject, out _);
            var viewModelFilePath = Path.Combine(Path.Combine(workingDirectory, userProject.Project.ViewModelsFolder), $"{name}.cs");

            string code;
            using (var sr = new StreamReader(viewModelFilePath))
            {
                code = sr.ReadToEnd();
            }

            var resources = new string[] { Path.Combine(workingDirectory, userProject.Project.ResourcesFile) }.ToDictionary(resourceFileName =>
            {
                var resourceFile = new FileInfo(resourceFileName);
                return resourceFile.Name.Replace(resourceFile.Extension, string.Empty);
            },
            resourceFileName =>
            {
                var resourceXmlDocument = new XmlDocument();
                resourceXmlDocument.Load(resourceFileName);
                return resourceXmlDocument;
            });

            return _sourceCodeReader.ReadViewModel(projectId, name, code, resources);
        }

        public async Task<string[]> GetViewModels(int projectId)
        {
            var userProject = await _userOperations.GetProject(projectId);
            var workingDirectory = EnsureRepository(userProject, out _);
            var viewModelsDirectory = Path.Combine(workingDirectory, userProject.Project.ViewModelsFolder);

            var viewModelParser = new ViewModelParser();
            return Directory.GetFiles(viewModelsDirectory, "*.cs").Where(filePath => viewModelParser.Parse(ReadFile(filePath)) != null).Select(filePath => new FileInfo(filePath)).Select(fileInfo => fileInfo.Name.Replace(fileInfo.Extension, "")).ToArray();

            string ReadFile(string filePath)
            {
                using (var sr = new StreamReader(filePath))
                    return sr.ReadToEnd();
            }
        }

        public async Task SaveViewModel(ViewModelDescriptor viewModelDescriptor)
        {
            if (string.IsNullOrWhiteSpace(viewModelDescriptor.Name))
                throw new ValidationException($"{viewModelDescriptor}.{nameof(ViewModelDescriptor.Name)} is required");
            foreach (var field in viewModelDescriptor.Fields)
            {
                if (string.IsNullOrWhiteSpace(field.Name))
                    throw new ValidationException("field.Name is required");
            }
            foreach (var formOperation in viewModelDescriptor.Operations)
            {
                if (string.IsNullOrWhiteSpace(formOperation.Name))
                    throw new ValidationException("formOperation.Name is required");
            }

            var userProject = await _userOperations.GetProject(viewModelDescriptor.ProjectId);
            var workingDirectory = EnsureRepository(userProject, out var repository);
            var viewModelsFolder = Path.Combine(workingDirectory, userProject.Project.ViewModelsFolder);

            var projectFileXml = new XmlDocument();
            var projectFile = new FileInfo(GetProjectFilePath(viewModelsFolder));
            projectFileXml.Load(projectFile.FullName);
            var rootNameSpace = projectFileXml.DocumentElement?.SelectSingleNode("PropertyGroup/RootNamespace")?.InnerText ?? projectFile.Name.Replace(projectFile.Extension, string.Empty);
            var hasImplicitUsings = string.Equals(projectFileXml.DocumentElement?.SelectSingleNode("PropertyGroup/ImplicitUsings")?.InnerText, "enable", StringComparison.OrdinalIgnoreCase);
            var viewModelNamespace = $"{rootNameSpace}.{viewModelsFolder.Replace(projectFile.DirectoryName!, string.Empty).Trim('\\', '/').Replace("/", ".").Replace("\\", ".")}";

            var resourceFilePath = Path.Combine(workingDirectory, userProject.Project.ResourcesFile);
            var resourcesXml = new XmlDocument();
            resourcesXml.Load(resourceFilePath);
            var resourceFile = new FileInfo(resourceFilePath);
            var resourcesChanged = false;
            resourcesXml.NodeChanged += (sender, e) => { resourcesChanged = true; };
            resourcesXml.NodeInserted += (sender, e) => { resourcesChanged = true; };
            resourcesXml.NodeRemoved += (sender, e) => { resourcesChanged = true; };

            var viewModelFilePath = Path.Combine(viewModelsFolder, $"{viewModelDescriptor.Name}.cs");
            if (File.Exists(viewModelFilePath))
                File.Delete(viewModelFilePath);

            using (var streamWriter = new StreamWriter(viewModelFilePath, false, Encoding.UTF8))
            {
                _sourceCodeWriter.SaveViewModel(streamWriter, viewModelNamespace, hasImplicitUsings, viewModelDescriptor, resourcesXml, resourceFile.Name.Replace(resourceFile.Extension, string.Empty));
            }

            if (resourcesChanged)
            {
                if (File.Exists(resourceFilePath))
                    File.Delete(resourceFilePath);

                using var writer = new StreamWriter(resourceFilePath, false, Encoding.UTF8);
                resourcesXml.Save(writer);
            }

            CommitAndPush(await _userOperations.GetCurrentUser());

            static string GetProjectFilePath(string folder)
            {
                var projectFilePath = Directory.GetFiles(folder, "*.csproj").SingleOrDefault();
                while (projectFilePath == null)
                {
                    var parentFolder = Directory.GetParent(folder);
                    if (parentFolder == null)
                        throw new InvalidOperationException("Project file not found.");
                    folder = parentFolder.FullName;
                    projectFilePath = Directory.GetFiles(folder, "*.csproj").SingleOrDefault();
                }
                return projectFilePath;
            }

            void CommitAndPush(User user)
            {
                Commands.Stage(repository, userProject.Project.ViewModelsFolder);
                Commands.Stage(repository, userProject.Project.ResourcesFile);

                var author = new Signature(new Identity(user.Name, userProject.RepositoryUserEmail), DateTimeOffset.Now);
                repository.Commit("Modified in WebAppBuilder Designer", author, author);
                repository.Network.Push(repository.Head, new PushOptions
                {
                    CredentialsProvider = GetCredentialsProvider(userProject.RepositoryUserName, _passwordEncryptor.Decrypt(userProject.RepositoryUserPassword)),
                    OnPushStatusError = err => throw new Exception(err.Message)
                });
            }
        }

        private string EnsureRepository(UserProject userProject, out Repository repository)
        {
            var workingDirectory = Path.Combine(_sourceCodeOperationsConfiguration.WorkingDirectory, userProject.Project.Name);

            var isNew = false;
            var credentialsProvider = GetCredentialsProvider(userProject.RepositoryUserName, _passwordEncryptor.Decrypt(userProject.RepositoryUserPassword));
            if (!Directory.Exists(workingDirectory))
            {
                var cloneOptions = new CloneOptions();
                cloneOptions.FetchOptions.CredentialsProvider = credentialsProvider;
                Repository.Clone(userProject.Project.RepositoryPath, workingDirectory, cloneOptions);
                isNew = true;
            }

            repository = new Repository(workingDirectory);
            if (!isNew)
            {
                Commands.Pull(repository, new Signature(userProject.RepositoryUserName, userProject.RepositoryUserEmail, DateTimeOffset.Now), new PullOptions
                {
                    FetchOptions = new FetchOptions { CredentialsProvider = credentialsProvider }
                });
            }

            return workingDirectory;
        }

        private static CredentialsHandler GetCredentialsProvider(string userName, string password)
        {
            return new CredentialsHandler((_url, _user, _cred) => new UsernamePasswordCredentials
            {
                Username = userName,
                Password = password
            });
        }
    }
}
