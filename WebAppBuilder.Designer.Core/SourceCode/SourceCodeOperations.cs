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
using WebAppBuilder.Designer.Core.SourceCode.Rules;
using WebAppBuilder.Designer.Core.SourceCode.ViewModels;

namespace WebAppBuilder.Designer.Core.SourceCode
{
    public interface ISourceCodeOperations
    {
        Task<string[]> GetViewModels(int projectId);
        Task<ViewModelDescriptor> GetViewModel(int projectId, string name);
        Task<RulesDocument> GetRules(int projectId, string name);
        Task<string[]> GetRuleReferences(int projectId, string name);
        Task<SaveRulesResult> SaveRules(SaveRulesRequest request);
        Task SaveViewModel(ViewModelDescriptor viewModelDescriptor);
    }

    public class SourceCodeOperationsConfiguration
    {
        public required string WorkingDirectory { get; set; }
    }

    public partial class SourceCodeOperations : ISourceCodeOperations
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
            ValidateModelName(name);
            using var gate = await LockRepository(projectId);
            var userProject = await _userOperations.GetProject(projectId);
            var workingDirectory = EnsureRepository(userProject, out var repository);
            using var repositoryHandle = repository;
            var viewModelFilePath = Path.Combine(workingDirectory, userProject.Project.ViewModelsFolder, $"{name}.cs");
            if (!File.Exists(viewModelFilePath))
                throw new FileNotFoundException("ViewModel source not found.");

            var code = File.ReadAllText(viewModelFilePath);
            var resources = new[] { Path.Combine(workingDirectory, userProject.Project.ResourcesFile) }.ToDictionary(resourceFileName =>
            {
                var resourceFile = new FileInfo(resourceFileName);
                return resourceFile.Name.Replace(resourceFile.Extension, string.Empty);
            }, resourceFileName =>
            {
                var resourceXmlDocument = new XmlDocument();
                resourceXmlDocument.Load(resourceFileName);
                return resourceXmlDocument;
            });

            return _sourceCodeReader.ReadViewModel(projectId, name, code, resources);
        }

        public async Task<string[]> GetViewModels(int projectId)
        {
            using var gate = await LockRepository(projectId);
            var userProject = await _userOperations.GetProject(projectId);
            var workingDirectory = EnsureRepository(userProject, out var repository);
            using var repositoryHandle = repository;
            var viewModelsDirectory = Path.Combine(workingDirectory, userProject.Project.ViewModelsFolder);
            var parser = new ViewModelParser();
            return Directory.GetFiles(viewModelsDirectory, "*.cs")
                .Select(path => (Path: path, Model: TryParse(path)))
                .Where(item => item.Model != null && IsFormDesignerCompatible(item.Model))
                .Select(item => Path.GetFileNameWithoutExtension(item.Path))
                .Order(StringComparer.Ordinal)
                .ToArray();

            ViewModelDefinition? TryParse(string path)
            {
                try
                {
                    return parser.Parse(File.ReadAllText(path));
                }
                catch (InvalidOperationException)
                {
                    return null;
                }
            }
        }

        private static bool IsFormDesignerCompatible(ViewModelDefinition model) => model.Properties.All(property => IsSupported(property, new HashSet<string>(StringComparer.Ordinal)));

        private static bool IsSupported(ViewModelPropertyDefinition property, HashSet<string> ancestors) => !property.IsCollection && property.Type switch
        {
            BuiltInTypeDefinition builtIn => builtIn.UIDataType.HasValue,
            EnumTypeDefinition => true,
            ComplexTypeDefinition complex => !ancestors.Contains(complex.Name) && complex.Properties.All(nested => IsSupported(nested, new HashSet<string>(ancestors, StringComparer.Ordinal) { complex.Name })),
            _ => false
        };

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

            ValidateModelName(viewModelDescriptor.Name);
            using var gate = await LockRepository(viewModelDescriptor.ProjectId);
            var userProject = await _userOperations.GetProject(viewModelDescriptor.ProjectId);
            var workingDirectory = EnsureRepository(userProject, out var repository);
            using var repositoryHandle = repository;
            var viewModelsFolder = Path.Combine(workingDirectory, userProject.Project.ViewModelsFolder);
            var rulesFolder = Path.Combine(workingDirectory, userProject.Project.RulesFolder);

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
            resourcesXml.NodeChanged += (_, _) => resourcesChanged = true;
            resourcesXml.NodeInserted += (_, _) => resourcesChanged = true;
            resourcesXml.NodeRemoved += (_, _) => resourcesChanged = true;

            var viewModelFilePath = Path.Combine(viewModelsFolder, $"{viewModelDescriptor.Name}.cs");
            var rulesFilePath = Path.Combine(rulesFolder, $"{viewModelDescriptor.Name}.Rules.g.cs");
            var previousSource = File.Exists(viewModelFilePath) ? File.ReadAllText(viewModelFilePath) : null;
            var renamedRules = previousSource != null && File.Exists(rulesFilePath) ? RenameRules(previousSource, viewModelDescriptor, viewModelsFolder, rulesFolder, rulesFilePath) : null;
            var rulesSource = renamedRules ?? (File.Exists(rulesFilePath) ? File.ReadAllText(rulesFilePath) : null);

            byte[] viewModelFileContent;
            using (var memoryStream = new MemoryStream())
            {
                using (var streamWriter = new StreamWriter(memoryStream, Encoding.UTF8))
                    _sourceCodeWriter.SaveViewModel(streamWriter, viewModelNamespace, hasImplicitUsings, viewModelDescriptor, resourcesXml, resourceFile.Name.Replace(resourceFile.Extension, string.Empty));
                viewModelFileContent = memoryStream.ToArray();
            }

            if (rulesSource != null)
            {
                var sources = ReadModelSources(viewModelsFolder, rulesFolder);
                sources[viewModelFilePath] = Encoding.UTF8.GetString(viewModelFileContent).TrimStart('﻿');
                _ = new ViewModelParser().Parse(sources[viewModelFilePath]) ?? throw new ValidationException("The saved source does not contain a ViewModel");

                try
                {
                    RulesSourceValidation.Validate(rulesSource, ReadResources(resourcesXml, resourceFilePath), rulesFilePath, sources);
                }
                catch (ArgumentException error)
                {
                    throw new ValidationException("The rules are not valid with the changed ViewModel: " + error.Message);
                }
            }

            File.WriteAllBytes(viewModelFilePath, viewModelFileContent);
            if (renamedRules != null)
                File.WriteAllText(rulesFilePath, renamedRules, new UTF8Encoding(false));

            if (resourcesChanged)
            {
                using var writer = new StreamWriter(resourceFilePath, false, Encoding.UTF8);
                resourcesXml.Save(writer);
            }

            Commands.Stage(repository, userProject.Project.ViewModelsFolder);
            if (renamedRules != null)
                Commands.Stage(repository, Path.GetRelativePath(workingDirectory, rulesFilePath).Replace('\\', '/'));
            Commands.Stage(repository, userProject.Project.ResourcesFile);
            var user = await _userOperations.GetCurrentUser();
            var author = new Signature(new Identity(user.Name, userProject.RepositoryUserEmail), DateTimeOffset.Now);
            repository.Commit("Modified in WebAppBuilder Designer", author, author);
            repository.Network.Push(repository.Head, new PushOptions
            {
                CredentialsProvider = GetCredentialsProvider(userProject.RepositoryUserName, _passwordEncryptor.Decrypt(userProject.RepositoryUserPassword)),
                OnPushStatusError = err => throw new Exception(err.Message)
            });
        }

        private static string? RenameRules(string previousSource, ViewModelDescriptor viewModelDescriptor, string viewModelsFolder, string rulesFolder, string rulesFilePath)
        {
            var previous = new ViewModelParser().Parse(previousSource);
            if (previous == null)
                return null;

            var (renamed, deleted) = PropertyChanges(previous, viewModelDescriptor);
            var sources = ReadModelSources(viewModelsFolder, rulesFolder);
            var referenced = RulesSourceReferences.Referenced(sources, rulesFilePath);
            var blocked = deleted.Where(referenced.Contains).ToArray();
            if (blocked.Length > 0)
                throw new ValidationException($"Rules reference {string.Join(", ", blocked)}; remove the rules first");

            return renamed.Keys.Any(referenced.Contains) ? RulesSourceReferences.Rename(sources, rulesFilePath, renamed) : null;
        }

        private static (Dictionary<string, string> Renamed, List<string> Deleted) PropertyChanges(ViewModelDefinition previous, ViewModelDescriptor viewModelDescriptor)
        {
            var renamed = new Dictionary<string, string>(StringComparer.Ordinal);
            var deleted = new List<string>();
            Compare(previous.Name, previous.Properties, viewModelDescriptor.Fields);
            return (renamed, deleted);

            void Compare(string owner, ViewModelPropertyDefinition[] properties, FieldDescriptor[] fields)
            {
                var kept = fields.Select(field => field.OriginalName ?? field.Name).ToHashSet(StringComparer.Ordinal);
                foreach (var property in properties)
                    if (!kept.Contains(property.Name))
                        deleted.Add($"{owner}.{property.Name}");

                foreach (var field in fields)
                {
                    if (field.OriginalName != null && field.OriginalName != field.Name)
                        renamed[$"{owner}.{field.OriginalName}"] = field.Name;

                    var property = properties.FirstOrDefault(candidate => candidate.Name == (field.OriginalName ?? field.Name));
                    if (field.Type.ComplexType != null && property?.Type is ComplexTypeDefinition complex)
                        Compare(complex.Name, complex.Properties, field.Type.ComplexType.Fields);
                }
            }
        }

        private static Dictionary<string, string> ReadModelSources(params string[] folders)
        {
            var sources = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var folder in folders.Where(Directory.Exists))
                foreach (var path in Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories))
                    if (!Path.GetRelativePath(folder, path).Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj" or ".git"))
                        sources[path] = File.ReadAllText(path);
            return sources;
        }

        private static string GetProjectFilePath(string folder)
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

        private static string FolderNamespace(string folder)
        {
            var existing = new DirectoryInfo(folder);
            while (!existing.Exists)
                existing = existing.Parent!;
            var projectFile = new FileInfo(GetProjectFilePath(existing.FullName));
            var projectFileXml = new XmlDocument();
            projectFileXml.Load(projectFile.FullName);
            var rootNamespace = projectFileXml.DocumentElement?.SelectSingleNode("PropertyGroup/RootNamespace")?.InnerText ?? projectFile.Name.Replace(projectFile.Extension, string.Empty);
            var relative = Path.GetFullPath(folder).Replace(projectFile.DirectoryName!, string.Empty).Trim(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar).Replace(Path.DirectorySeparatorChar, '.');
            return relative.Length == 0 ? rootNamespace : rootNamespace + "." + relative;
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
