using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using LibGit2Sharp;
using WebAppBuilder.Designer.Core.UserManagement.Model;
using WebAppBuilder.Designer.CSharp.Domain;
using WebAppBuilder.Designer.CSharp.Parsing;
using WebAppBuilder.Designer.Core.SourceCode.Rules;

namespace WebAppBuilder.Designer.Core.SourceCode
{
    public partial class SourceCodeOperations
    {
        private static readonly ConcurrentDictionary<int, SemaphoreSlim> RepositoryGates = new();

        public async Task<RulesDocument> GetRules(int projectId, string name)
        {
            ValidateModelName(name);
            using var gate = await LockRepository(projectId);
            var userProject = await _userOperations.GetProject(projectId);
            var directory = EnsureRepository(userProject, out var repository);
            using var repositoryHandle = repository;
            var folder = Path.GetFullPath(Path.Combine(directory, userProject.Project.ViewModelsFolder));
            var rulesFolder = Path.GetFullPath(Path.Combine(directory, userProject.Project.RulesFolder));
            var modelFile = Path.Combine(folder, name + ".cs");

            if (!File.Exists(modelFile))
            {
                throw new FileNotFoundException("ViewModel source not found.");
            }

            var modelSource = File.ReadAllText(modelFile);
            var parser = new ViewModelParser();
            var model = parser.Parse(modelSource)
                ?? throw new ValidationException("The selected source does not contain a ViewModel.");
            var sources = ReadModelSources(folder, rulesFolder);
            var dependencies = ExternalDependencyReader.Read(sources, rulesFolder);
            var modelNamespace = parser.GetNamespace(modelSource);
            var (resourcesXml, resourceFilePath) = LoadResources(userProject, directory);
            var resources = ReadResources(resourcesXml, resourceFilePath);
            var viewModel = MapViewModel(name, modelNamespace, model);
            var typeSystem = new RulesModel(viewModel, dependencies);
            var file = Path.Combine(rulesFolder, name + ".Rules.g.cs");
            var exists = File.Exists(file);
            var source = exists ? File.ReadAllText(file) : string.Empty;
            var program = exists ? new RulesCSharpReader(typeSystem, resources, modelNamespace).Read(source) : RulesProgram.Empty;
            var rulesClass = model.Name + "Rules";
            var hasCustomRules = sources.Any(pair =>
                !string.Equals(pair.Key, file, StringComparison.OrdinalIgnoreCase) &&
                Regex.IsMatch(pair.Value, @"\bpartial\s+class\s+@?" + Regex.Escape(rulesClass) + @"\b"));
            return new(viewModel, dependencies, typeSystem.RuntimeTypes, program, Revision(source), hasCustomRules);
        }

        public async Task<string[]> GetRuleReferences(int projectId, string name)
        {
            ValidateModelName(name);
            using var gate = await LockRepository(projectId);
            var userProject = await _userOperations.GetProject(projectId);
            var directory = EnsureRepository(userProject, out var repository);
            using var repositoryHandle = repository;
            var folder = Path.GetFullPath(Path.Combine(directory, userProject.Project.ViewModelsFolder));
            var rulesFolder = Path.GetFullPath(Path.Combine(directory, userProject.Project.RulesFolder));
            var file = Path.Combine(rulesFolder, name + ".Rules.g.cs");
            return File.Exists(file) ? RulesSourceReferences.Referenced(ReadModelSources(folder, rulesFolder), file) : [];
        }

        public async Task<SaveRulesResult> SaveRules(SaveRulesRequest request)
        {
            ValidateModelName(request.Name);
            ArgumentNullException.ThrowIfNull(request.Program);
            RulesProgramValidation.Validate(request.Program);

            if (request.ExpectedRevision == null || !Regex.IsMatch(request.ExpectedRevision, "^[A-Fa-f0-9]{64}$"))
            {
                throw new ValidationException("The loaded rules revision is required.");
            }

            using var gate = await LockRepository(request.ProjectId);
            var userProject = await _userOperations.GetProject(request.ProjectId);
            var directory = EnsureRepository(userProject, out var repository);
            using var repositoryHandle = repository;
            var folder = Path.GetFullPath(Path.Combine(directory, userProject.Project.ViewModelsFolder));
            var rulesFolder = Path.GetFullPath(Path.Combine(directory, userProject.Project.RulesFolder));
            var modelFile = Path.Combine(folder, request.Name + ".cs");

            if (!File.Exists(modelFile))
            {
                throw new FileNotFoundException("ViewModel source not found.");
            }

            var modelSource = File.ReadAllText(modelFile);
            var parser = new ViewModelParser();
            var model = parser.Parse(modelSource)
                ?? throw new ValidationException("The selected source does not contain a ViewModel.");
            var sources = ReadModelSources(folder, rulesFolder);
            var dependencies = ExternalDependencyReader.Read(sources, rulesFolder);
            var modelNamespace = parser.GetNamespace(modelSource);
            var (resourcesXml, resourceFilePath) = LoadResources(userProject, directory);
            var oldResources = File.ReadAllBytes(resourceFilePath);
            var resourcesChanged = MergeMessages(resourcesXml, request.Program);
            var resources = ReadResources(resourcesXml, resourceFilePath);
            var viewModel = MapViewModel(request.Name, modelNamespace, model);
            var typeSystem = new RulesModel(viewModel, dependencies);
            var file = Path.Combine(rulesFolder, request.Name + ".Rules.g.cs");
            var existed = File.Exists(file);
            var oldSource = existed ? File.ReadAllText(file) : string.Empty;

            ValidateExistingSource();

            if (repository.RetrieveStatus().IsDirty)
            {
                throw new RulesSourceConflictException("The working repository has pending changes. They will not be included in a rules commit.");
            }

            var source = new RulesCSharpGenerator(typeSystem, resources, modelNamespace).Generate(request.Program);
            RulesSourceValidation.Validate(source, resources, file, sources);
            var relative = Path.GetRelativePath(directory, file).Replace('\\', '/');
            var resourcesRelative = Path.GetRelativePath(directory, resourceFilePath).Replace('\\', '/');

            if (oldSource != source || resourcesChanged)
            {
                try
                {
                    Directory.CreateDirectory(rulesFolder);
                    WriteAtomically(file, source);

                    if (resourcesChanged)
                    {
                        using (var writer = new StreamWriter(resourceFilePath, false, Encoding.UTF8))
                        {
                            resourcesXml.Save(writer);
                        }

                        Commands.Stage(repository, resourcesRelative);
                    }

                    Commands.Stage(repository, relative);
                    var user = await _userOperations.GetCurrentUser();
                    var author = new Signature(user.Name, userProject.RepositoryUserEmail, DateTimeOffset.Now);
                    repository.Commit("Modified rules in WebAppBuilder Designer", author, author);
                }
                catch
                {
                    RestorePreviousSource();

                    if (resourcesChanged)
                    {
                        File.WriteAllBytes(resourceFilePath, oldResources);
                        Commands.Unstage(repository, resourcesRelative);
                    }

                    Commands.Unstage(repository, relative);
                    throw;
                }
            }

            if (oldSource == source && !resourcesChanged && (repository.Head.TrackingDetails.AheadBy ?? 0) == 0)
                return new(Revision(source), repository.Head.Tip.Sha, true, null);

            string? pushError = null;

            try
            {
                repository.Network.Push(repository.Head, new PushOptions
                {
                    CredentialsProvider = GetCredentialsProvider(
                        userProject.RepositoryUserName,
                        _passwordEncryptor.Decrypt(userProject.RepositoryUserPassword)),
                    OnPushStatusError = _ => pushError = "Push rejected."
                });
            }
            catch (Exception error) when (error is LibGit2SharpException or InvalidOperationException or ArgumentException or NotSupportedException)
            {
                pushError = "Push failed.";
            }

            return new(Revision(source), repository.Head.Tip.Sha, pushError == null,
                pushError == null ? null :
                    "The rules are committed locally, but push failed. Retry Save to push the existing commit; no rules were discarded.");

            void ValidateExistingSource()
            {
                if (!string.Equals(request.ExpectedRevision, Revision(oldSource), StringComparison.OrdinalIgnoreCase))
                {
                    throw new RulesSourceConflictException(
                        "The rules changed since they were opened. Reopen the model before saving; export the draft to retain your edits.");
                }

                if (!existed)
                {
                    return;
                }

                try
                {
                    new RulesCSharpReader(typeSystem, resources, modelNamespace).Read(oldSource);
                }
                catch (ArgumentException error)
                {
                    throw new RulesSourceConflictException(error.Message);
                }
            }

            void RestorePreviousSource()
            {
                if (existed)
                {
                    WriteAtomically(file, oldSource);
                }
                else if (File.Exists(file))
                {
                    File.Delete(file);
                }
            }
        }

        private static ViewModelDescriptorForRules MapViewModel(string name, string modelNamespace, ViewModelDefinition model) => new()
        {
            Name = name,
            Namespace = modelNamespace,
            ClassName = model.Name,
            Fields = model.Properties.Select(property => new FieldDescriptorForRules
            {
                Name = property.Name,
                Type = property.Type,
                IsNullable = property.IsNullable,
                IsCollection = property.IsCollection,
                IsCollectionElementNullable = property.IsCollectionElementNullable,
                CanWrite = property.CanWrite
            }).ToArray()
        };

        private static (XmlDocument Xml, string Path) LoadResources(UserProject userProject, string directory)
        {
            var path = Path.Combine(directory, userProject.Project.ResourcesFile);
            var xml = new XmlDocument();
            xml.Load(path);
            return (xml, path);
        }

        private static RulesResourceDescriptor ReadResources(XmlDocument resourcesXml, string resourceFilePath)
        {
            var resourceFile = new FileInfo(resourceFilePath);
            var typeId = FolderNamespace(resourceFile.DirectoryName!) + "." + resourceFile.Name.Replace(resourceFile.Extension, string.Empty);
            var entries = resourcesXml.DocumentElement?.SelectNodes("./data[@name and not(@type) and not(@mimetype)]")?.Cast<XmlElement>()
                .Select(data => new RulesResourceEntry(data.GetAttribute("name"), data.SelectSingleNode("value")?.InnerText ?? string.Empty))
                .Where(entry => Regex.IsMatch(entry.Key, @"^[\p{L}_][\p{L}\p{N}_]*$"))
                .ToArray() ?? [];
            return new(typeId, entries);
        }

        private static bool MergeMessages(XmlDocument resourcesXml, RulesProgram program)
        {
            var root = resourcesXml.DocumentElement ?? throw new ValidationException("The resource file has no root element.");
            var messages = RulesProgramValidation.Expressions(program).OfType<MessageRuleExpression>().ToArray();
            var conflicting = messages
                .GroupBy(message => message.Key, StringComparer.Ordinal)
                .FirstOrDefault(group => group.Select(message => message.Text).Distinct(StringComparer.Ordinal).Count() > 1);

            if (conflicting != null)
            {
                throw new ValidationException($"The message {conflicting.Key} is used with different texts.");
            }

            var changed = false;

            foreach (var message in messages.DistinctBy(message => message.Key, StringComparer.Ordinal))
            {
                if (root.SelectSingleNode($"./data[@name='{message.Key}']") is not XmlElement data)
                {
                    data = resourcesXml.CreateElement("data");
                    data.SetAttribute("name", message.Key);
                    data.SetAttribute("xml:space", "preserve");
                    root.AppendChild(data);
                    changed = true;
                }

                if (data.SelectSingleNode("value") is not XmlElement value)
                {
                    value = resourcesXml.CreateElement("value");
                    data.AppendChild(value);
                    changed = true;
                }

                if (!string.Equals(value.InnerText, message.Text, StringComparison.Ordinal))
                {
                    value.InnerText = message.Text;
                    changed = true;
                }
            }

            return changed;
        }

        private static string Revision(string source)
        {
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(source)));
        }

        private static void WriteAtomically(string file, string source)
        {
            var temporary = file + "." + Guid.NewGuid().ToString("N") + ".tmp";

            try
            {
                File.WriteAllText(temporary, source, new UTF8Encoding(false));
                File.Move(temporary, file, true);
            }
            finally
            {
                if (File.Exists(temporary))
                {
                    File.Delete(temporary);
                }
            }
        }

        private static void ValidateModelName(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || !Regex.IsMatch(name, @"^[\p{L}_][\p{L}\p{N}_]*$"))
            {
                throw new ValidationException("Invalid ViewModel name.");
            }
        }

        private static async Task<IDisposable> LockRepository(int projectId)
        {
            var semaphore = RepositoryGates.GetOrAdd(projectId, _ => new SemaphoreSlim(1, 1));
            await semaphore.WaitAsync();
            return new RepositoryLease(semaphore);
        }

        private class RepositoryLease(SemaphoreSlim semaphore) : IDisposable
        {
            public void Dispose()
            {
                semaphore.Release();
            }
        }
    }
}
