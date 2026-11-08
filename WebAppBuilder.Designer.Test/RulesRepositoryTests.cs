using System.ComponentModel.DataAnnotations;
using System.Xml;
using FluentAssertions;
using LibGit2Sharp;
using Microsoft.Extensions.Options;
using NSubstitute;
using WebAppBuilder.Designer.Core;
using WebAppBuilder.Designer.Core.SourceCode;
using WebAppBuilder.Designer.Core.UserManagement;
using WebAppBuilder.Designer.Core.UserManagement.Model;
using WebAppBuilder.Designer.Core.SourceCode.Rules;
using WebAppBuilder.Designer.Core.SourceCode.ViewModels;

namespace WebAppBuilder.Designer.Test
{
    [TestFixture]
    [NonParallelizable]
    public class RulesRepositoryTests
    {
        private string _folder = null!;
        private SourceCodeOperations _operations = null!;
        private ISourceCodeWriter _writer = null!;
        private RulesProgram _program = null!;
        private string WorkingRepository => Path.Combine(_folder, "work", "DemoProject");

        [SetUp]
        public void Setup()
        {
            _folder = Path.Combine(Path.GetTempPath(), "wab-rules-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
            var data = Path.Combine(TestContext.CurrentContext.TestDirectory, "TestData", "RulesRoundTrip");
            _program = new RulesProgram(
            [
                new FieldRuleStatement(
                    new ReferenceRuleExpression(new(RulesType.Int32), "model", ["Value8"]),
                    [new SetValueRuleOperation(new ConstantRuleExpression(new(RulesType.Int32), "5"))])
            ]);

            var remote = Path.Combine(_folder, "remote.git");
            Repository.Init(remote, true);
            var seed = Path.Combine(_folder, "seed");
            Repository.Init(seed);
            Directory.CreateDirectory(Path.Combine(seed, "Models"));
            File.Copy(Path.Combine(data, "Model.cs.txt"), Path.Combine(seed, "Models", "RoundTripModel.cs"));
            File.Copy(Path.Combine(TestContext.CurrentContext.TestDirectory, "TestData", "Resource.resx"), Path.Combine(seed, "Resources.resx"));
            File.WriteAllText(Path.Combine(seed, "Demo.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><RootNamespace>Demo</RootNamespace></PropertyGroup></Project>");

            using (var repository = new Repository(seed))
            {
                Commands.Stage(repository, "*");
                var signature = new Signature("Test", "test@example.invalid", DateTimeOffset.Now);
                repository.Commit("Initial fixture", signature, signature);
                repository.Network.Remotes.Add("origin", remote);
                repository.Branches.Update(repository.Head,
                    branch => branch.Remote = "origin",
                    branch => branch.UpstreamBranch = repository.Head.CanonicalName);
                repository.Network.Push(repository.Head);
            }

            var user = new User
            {
                Id = 1,
                Name = "Test",
                UserName = "test",
                PasswordHash = "",
                Salt = ""
            };
            var project = new Project
            {
                Id = 1,
                Name = "DemoProject",
                RepositoryPath = remote,
                ViewModelsFolder = "Models",
                RulesFolder = "Rules",
                ResourcesFile = "Resources.resx"
            };
            var membership = new UserProject
            {
                UserId = 1,
                User = user,
                ProjectId = 1,
                Project = project,
                RepositoryUserName = "test",
                RepositoryUserEmail = "test@example.invalid",
                RepositoryUserPassword = ""
            };
            var users = Substitute.For<IUserOperations>();
            users.GetProject(1).Returns(membership);
            users.GetCurrentUser().Returns(user);
            var passwords = Substitute.For<IPasswordEncryptor>();
            passwords.Decrypt(Arg.Any<string>()).Returns("");
            var configuration = Options.Create(new SourceCodeOperationsConfiguration
            {
                WorkingDirectory = Path.Combine(_folder, "work")
            });
            _writer = Substitute.For<ISourceCodeWriter>();
            _operations = new(users, passwords, configuration, new SourceCodeReader(), _writer);
        }

        [TearDown]
        public void TearDown()
        {
            if (!Directory.Exists(_folder))
                return;

            foreach (var file in Directory.EnumerateFiles(_folder, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }

            Directory.Delete(_folder, true);
        }

        [Test]
        public async Task GivenARulesProgram_WhenSavedAndReloaded_ThenTheGeneratedSourceShouldBeCommittedAndReadBack()
        {
            var before = await _operations.GetRules(1, "RoundTripModel");

            var saved = await _operations.SaveRules(new(1, "RoundTripModel", _program, before.Revision));
            var after = await _operations.GetRules(1, "RoundTripModel");

            saved.Pushed.Should().BeTrue();
            after.Revision.Should().Be(saved.Revision);
            after.Program.Statements.Length.Should().Be(1);
            var rule = (FieldRuleStatement)after.Program.Statements[0];
            ((ReferenceRuleExpression)rule.Field).Path.Should().Equal("Value8");
            var assignment = (SetValueRuleOperation)rule.Operations[0];
            ((ConstantRuleExpression)assignment.Value).Value.Should().Be("5");

            var rules = Path.Combine(WorkingRepository, "Rules");
            File.Exists(Path.Combine(rules, "RoundTripModel.Rules.g.cs")).Should().BeTrue();
            Directory.GetFiles(rules, "*.json").Should().BeEmpty();
            Directory.GetFiles(Path.Combine(WorkingRepository, "Models"), "*.g.cs").Should().BeEmpty();
            using var repository = new Repository(WorkingRepository);
            repository.RetrieveStatus().IsDirty.Should().BeFalse();
        }

        [Test]
        public async Task GivenARulesProgramWithAMessage_WhenSavedAndReloaded_ThenTheResourceShouldBeCommittedAndReadBack()
        {
            var before = await _operations.GetRules(1, "RoundTripModel");
            var message = new ResourceRuleExpression(new(RulesType.String), "Value8Range", "Value8 must be between 1 and 9.");
            var range = new RangeRuleOperation(new ConstantRuleExpression(new(RulesType.Int32), "1"), new ConstantRuleExpression(new(RulesType.Int32), "9"), message);
            var program = new RulesProgram([new FieldRuleStatement(new ReferenceRuleExpression(new(RulesType.Int32), "model", ["Value8"]), [range])]);

            var saved = await _operations.SaveRules(new(1, "RoundTripModel", program, before.Revision));
            var after = await _operations.GetRules(1, "RoundTripModel");

            saved.Pushed.Should().BeTrue();
            ((RangeRuleOperation)((FieldRuleStatement)after.Program.Statements[0]).Operations[0]).Message.Should().Be(message);
            File.ReadAllText(Path.Combine(WorkingRepository, "Resources.resx")).Should().Contain("Value8Range");
            using var repository = new Repository(WorkingRepository);
            repository.RetrieveStatus().IsDirty.Should().BeFalse();
        }

        [Test]
        public async Task GivenAStaleRevision_WhenSaved_ThenAConflictShouldBeReportedAndTheRulesKept()
        {
            var before = await _operations.GetRules(1, "RoundTripModel");
            await _operations.SaveRules(new(1, "RoundTripModel", _program, before.Revision));

            var save = () => _operations.SaveRules(new(1, "RoundTripModel", RulesProgram.Empty, before.Revision));

            await save.Should().ThrowAsync<RulesSourceConflictException>();
            (await _operations.GetRules(1, "RoundTripModel")).Program.Statements.Length.Should().Be(1);
        }

        [Test]
        public async Task GivenAMessageTextChangedSinceLoading_WhenSavedWithTheOldRevision_ThenAConflictShouldBeReported()
        {
            var loaded = await _operations.GetRules(1, "RoundTripModel");
            var first = await _operations.SaveRules(new(1, "RoundTripModel", Ranged("Old text."), loaded.Revision));
            await _operations.SaveRules(new(1, "RoundTripModel", Ranged("New text."), first.Revision));

            var save = () => _operations.SaveRules(new(1, "RoundTripModel", Ranged("Old text."), first.Revision));

            await save.Should().ThrowAsync<RulesSourceConflictException>();
            ((RangeRuleOperation)((FieldRuleStatement)(await _operations.GetRules(1, "RoundTripModel")).Program.Statements[0]).Operations[0]).Message.Should().Be(new ResourceRuleExpression(new(RulesType.String), "Value8Range", "New text."));

            static RulesProgram Ranged(string text) => new(
            [
                new FieldRuleStatement(
                    new ReferenceRuleExpression(new(RulesType.Int32), "model", ["Value8"]),
                    [new RangeRuleOperation(new ConstantRuleExpression(new(RulesType.Int32), "1"), new ConstantRuleExpression(new(RulesType.Int32), "9"), new ResourceRuleExpression(new(RulesType.String), "Value8Range", text))])
            ]);
        }

        [Test]
        public async Task GivenRulesUsingAProperty_WhenItsTypeChanges_ThenTheViewModelSaveShouldBeRejected()
        {
            var loaded = await _operations.GetRules(1, "RoundTripModel");
            await _operations.SaveRules(new(1, "RoundTripModel", _program, loaded.Revision));
            var modelFile = Path.Combine(WorkingRepository, "Models", "RoundTripModel.cs");
            var rulesFile = Path.Combine(WorkingRepository, "Rules", "RoundTripModel.Rules.g.cs");
            var model = File.ReadAllText(modelFile);
            var rules = File.ReadAllText(rulesFile);
            _writer.When(writer => writer.SaveViewModel(Arg.Any<StreamWriter>(), Arg.Any<string>(), Arg.Any<bool>(), Arg.Any<ViewModelDescriptor>(), Arg.Any<XmlDocument>(), Arg.Any<string>()))
                .Do(call => call.Arg<StreamWriter>().Write(model.Replace("System.Int32 Value8", "System.String Value8")));
            var viewModel = new ViewModelDescriptor
            {
                ProjectId = 1,
                Name = "RoundTripModel",
                Fields = [new FieldDescriptor { Name = "Value8", OriginalName = "Value8", Type = new FieldType(), Properties = new FieldProperties() }]
            };

            var save = () => _operations.SaveViewModel(viewModel);

            await save.Should().ThrowAsync<ValidationException>();
            File.ReadAllText(modelFile).Should().Be(model);
            File.ReadAllText(rulesFile).Should().Be(rules);
        }

        [Test]
        public async Task GivenADirtyWorkingRepository_WhenSaved_ThenAConflictShouldBeReported()
        {
            var before = await _operations.GetRules(1, "RoundTripModel");
            File.WriteAllText(Path.Combine(WorkingRepository, "unrelated.txt"), "do not commit");

            var save = () => _operations.SaveRules(new(1, "RoundTripModel", _program, before.Revision));

            await save.Should().ThrowAsync<RulesSourceConflictException>();
        }

        [Test]
        public async Task GivenRulesCheckedOutWithCrlfLineEndings_WhenSavedUnchanged_ThenNothingShouldBeCommittedAndTheRevisionKept()
        {
            var loaded = await _operations.GetRules(1, "RoundTripModel");
            var committed = await _operations.SaveRules(new(1, "RoundTripModel", _program, loaded.Revision));
            var rulesFile = Path.Combine(WorkingRepository, "Rules", "RoundTripModel.Rules.g.cs");
            using (var repository = new Repository(WorkingRepository))
            {
                repository.Config.Set("core.autocrlf", true);
                File.Delete(rulesFile);
                repository.CheckoutPaths("HEAD", ["Rules/RoundTripModel.Rules.g.cs"], new CheckoutOptions { CheckoutModifiers = CheckoutModifiers.Force });
            }
            var reloaded = await _operations.GetRules(1, "RoundTripModel");

            var saved = await _operations.SaveRules(new(1, "RoundTripModel", _program, reloaded.Revision));

            saved.CommitId.Should().Be(committed.CommitId);
            saved.Revision.Should().Be(reloaded.Revision);
            File.ReadAllText(rulesFile).Should().Contain("\r\n");
        }

        [TestCase("")]
        [TestCase("foreign source")]
        public async Task GivenACorruptGeneratedSource_WhenRulesAreLoaded_ThenItShouldBeRejected(string invalidSource)
        {
            await _operations.GetRules(1, "RoundTripModel");
            Directory.CreateDirectory(Path.Combine(WorkingRepository, "Rules"));
            File.WriteAllText(Path.Combine(WorkingRepository, "Rules", "RoundTripModel.Rules.g.cs"), invalidSource);

            var load = () => _operations.GetRules(1, "RoundTripModel");

            await load.Should().ThrowAsync<ArgumentException>();
        }

        [Test]
        public async Task GivenATraversalName_WhenRulesAreLoaded_ThenItShouldBeRejectedBeforeAccessingTheRepository()
        {
            var load = () => _operations.GetRules(1, "../Other");

            await load.Should().ThrowAsync<ValidationException>();
        }
    }
}
