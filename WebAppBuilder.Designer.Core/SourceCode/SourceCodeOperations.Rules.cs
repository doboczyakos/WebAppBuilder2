using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using LibGit2Sharp;
using WebAppBuilder.Designer.Core.UserManagement.Model;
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
            var rules = OpenRules(userProject, directory, name);
            var program = rules.Source == null ? RulesProgram.Empty : new RulesCSharpReader(rules.Model, rules.Resources, rules.Namespace).Read(rules.Source);
            var custom = new Regex(@"\bpartial\s+class\s+@?" + Regex.Escape(rules.ClassName + "Rules") + @"\b");
            var hasCustomRules = rules.Sources.Any(source => !string.Equals(source.Key, rules.RulesFile, StringComparison.OrdinalIgnoreCase) && custom.IsMatch(source.Value));
            return new(rules.ViewModel, rules.Model.ExternalDependencies, rules.Model.RuntimeTypes, program, Revision(rules.Source, rules.ResourcesFile), hasCustomRules);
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
            using var gate = await LockRepository(request.ProjectId);
            var userProject = await _userOperations.GetProject(request.ProjectId);
            var directory = EnsureRepository(userProject, out var repository);
            using var repositoryHandle = repository;
            var rules = OpenRules(userProject, directory, request.Name, request.Program);
            if (!string.Equals(request.ExpectedRevision, Revision(rules.Source, rules.ResourcesFile), StringComparison.OrdinalIgnoreCase))
                throw new RulesSourceConflictException("The rules changed since they were opened. Reopen the model before saving; export the draft to retain your edits.");
            if (repository.RetrieveStatus().IsDirty)
                throw new RulesSourceConflictException("The working repository has pending changes. They will not be included in a rules commit.");

            var source = new RulesCSharpGenerator(rules.Model, rules.Resources, rules.Namespace).Generate(request.Program);
            RulesSourceValidation.Validate(source, rules.Resources, rules.RulesFile, rules.Sources);
            var changed = source != rules.Source || rules.ResourcesChanged;
            if (changed)
                await Commit();

            var revision = Revision(source, rules.ResourcesFile);
            if (!changed && (repository.Head.TrackingDetails.AheadBy ?? 0) == 0)
                return new(revision, repository.Head.Tip.Sha, true, null);

            var pushed = true;
            try
            {
                repository.Network.Push(repository.Head, new PushOptions
                {
                    CredentialsProvider = GetCredentialsProvider(userProject.RepositoryUserName, _passwordEncryptor.Decrypt(userProject.RepositoryUserPassword)),
                    OnPushStatusError = _ => pushed = false
                });
            }
            catch (LibGit2SharpException)
            {
                pushed = false;
            }

            return new(revision, repository.Head.Tip.Sha, pushed, pushed ? null : "The rules are committed locally, but push failed. Retry Save to push the existing commit; no rules were discarded.");

            async Task Commit()
            {
                try
                {
                    Directory.CreateDirectory(Path.Combine(directory, userProject.Project.RulesFolder));
                    File.WriteAllText(rules.RulesFile, source, new UTF8Encoding(false));
                    if (rules.ResourcesChanged)
                    {
                        using var writer = new StreamWriter(rules.ResourcesFile, false, Encoding.UTF8);
                        rules.ResourcesXml.Save(writer);
                    }

                    Commands.Stage(repository, "*");
                    var user = await _userOperations.GetCurrentUser();
                    var author = new Signature(user.Name, userProject.RepositoryUserEmail, DateTimeOffset.Now);
                    repository.Commit("Modified rules in WebAppBuilder Designer", author, author);
                }
                catch
                {
                    repository.Reset(ResetMode.Hard);
                    repository.RemoveUntrackedFiles();
                    throw;
                }
            }
        }

        private RulesFiles OpenRules(UserProject userProject, string directory, string name, RulesProgram? program = null)
        {
            var folder = Path.GetFullPath(Path.Combine(directory, userProject.Project.ViewModelsFolder));
            var rulesFolder = Path.GetFullPath(Path.Combine(directory, userProject.Project.RulesFolder));
            var modelFile = Path.Combine(folder, name + ".cs");
            if (!File.Exists(modelFile))
                throw new FileNotFoundException("ViewModel source not found.");

            var modelSource = File.ReadAllText(modelFile);
            var parser = new ViewModelParser();
            var model = parser.Parse(modelSource) ?? throw new ValidationException("The selected source does not contain a ViewModel.");
            var modelNamespace = parser.GetNamespace(modelSource);
            var sources = ReadModelSources(folder, rulesFolder);
            var resourcesFile = Path.Combine(directory, userProject.Project.ResourcesFile);
            var resourcesXml = new XmlDocument();
            resourcesXml.Load(resourcesFile);
            var resourcesChanged = program != null && MergeResources(resourcesXml, program);
            var viewModel = MapViewModel();
            var rulesFile = Path.Combine(rulesFolder, name + ".Rules.g.cs");

            var rulesModel = new RulesModel(viewModel, ExternalDependencyReader.Read(sources, rulesFolder));
            var source = File.Exists(rulesFile) ? File.ReadAllText(rulesFile).ReplaceLineEndings("\n") : null;
            return new(viewModel, model.Name, rulesModel, ReadResources(resourcesXml, resourcesFile), FolderNamespace(rulesFolder), sources, rulesFile, source, resourcesFile, resourcesXml, resourcesChanged);

            ViewModelDescriptorForRules MapViewModel() => new()
            {
                Name = name,
                Namespace = modelNamespace,
                ClassName = model.Name,
                Fields = [.. model.Properties.Select(property => new FieldDescriptorForRules
                {
                    Name = property.Name,
                    Type = property.Type,
                    IsNullable = property.IsNullable,
                    IsCollection = property.IsCollection,
                    IsCollectionElementNullable = property.IsCollectionElementNullable,
                    CanWrite = property.CanWrite
                })]
            };
        }

        private record RulesFiles(ViewModelDescriptorForRules ViewModel, string ClassName, RulesModel Model, RulesResourceDescriptor Resources, string Namespace, Dictionary<string, string> Sources, string RulesFile, string? Source, string ResourcesFile, XmlDocument ResourcesXml, bool ResourcesChanged);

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

        private static bool MergeResources(XmlDocument resourcesXml, RulesProgram program)
        {
            var root = resourcesXml.DocumentElement ?? throw new ValidationException("The resource file has no root element.");
            var resources = program.Descendants().OfType<ResourceRuleExpression>().ToArray();
            var conflicting = resources.GroupBy(resource => resource.Key).FirstOrDefault(group => group.Select(resource => resource.Text).Distinct().Count() > 1);
            if (conflicting != null)
                throw new ValidationException($"The resource {conflicting.Key} is used with different texts.");

            var changed = false;
            foreach (var resource in resources.DistinctBy(resource => resource.Key))
            {
                var data = root.SelectSingleNode($"./data[@name='{resource.Key}']") as XmlElement;
                var value = data?.SelectSingleNode("value") as XmlElement;
                changed |= value?.InnerText != resource.Text;
                if (data == null)
                {
                    data = resourcesXml.CreateElement("data");
                    data.SetAttribute("name", resource.Key);
                    data.SetAttribute("xml:space", "preserve");
                    root.AppendChild(data);
                }
                if (value == null)
                {
                    value = resourcesXml.CreateElement("value");
                    data.AppendChild(value);
                }
                value.InnerText = resource.Text;
            }

            return changed;
        }

        private static string Revision(string? source, string resourcesFile)
        {
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            hash.AppendData(SHA256.HashData(Encoding.UTF8.GetBytes(source ?? string.Empty)));
            hash.AppendData(SHA256.HashData(File.ReadAllBytes(resourcesFile)));
            return Convert.ToHexString(hash.GetHashAndReset());
        }

        private static void ValidateModelName(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || !Regex.IsMatch(name, @"^[\p{L}_][\p{L}\p{N}_]*$"))
                throw new ValidationException("Invalid ViewModel name.");
        }

        private static async Task<IDisposable> LockRepository(int projectId)
        {
            var semaphore = RepositoryGates.GetOrAdd(projectId, _ => new SemaphoreSlim(1, 1));
            await semaphore.WaitAsync();
            return new RepositoryLease(semaphore);
        }

        private class RepositoryLease(SemaphoreSlim semaphore) : IDisposable
        {
            public void Dispose() => semaphore.Release();
        }
    }
}
