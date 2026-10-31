using System.Text.Json;
using System.Text.Json.Serialization;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using WebAppBuilder.Designer.CSharp.Domain;
using WebAppBuilder.Designer.CSharp.Parsing;
using WebAppBuilder.Designer.Core.SourceCode.Rules;

namespace WebAppBuilder.Designer.Test
{
    [TestFixture]
    public class RulesCSharpReaderTests
    {
        private static string Folder => Path.Combine(TestContext.CurrentContext.TestDirectory, "TestData", "RulesRoundTrip");
        private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true, Converters = { new JsonStringEnumConverter() } };
        private static readonly RulesResourceDescriptor MessageResources = new("Demo.Resource", ReadPrograms()
            .SelectMany(item => item.Program.Descendants())
            .OfType<ResourceRuleExpression>()
            .DistinctBy(message => message.Key)
            .Select(message => new RulesResourceEntry(message.Key, message.Text))
            .ToArray());

        public static IEnumerable<TestCaseData> ProgramCases()
            => ReadPrograms().Select(item => new TestCaseData(item.Program).SetArgDisplayNames(item.Name));

        [TestCaseSource(nameof(ProgramCases))]
        public void GivenAnEditorIndependentProgram_WhenGeneratedAndRead_ThenItShouldCompileAndStayStable(RulesProgram program)
        {
            var (typeSystem, sources) = Fixture();
            var generatedFile = Path.Combine(Folder, "RoundTripModel.Rules.g.cs");

            AssertStableRoundTrip(program, typeSystem, sources, generatedFile);
        }

        [TestCase(RulesType.SByte, "Value4")]
        [TestCase(RulesType.Byte, "Value5")]
        [TestCase(RulesType.Int16, "Value6")]
        [TestCase(RulesType.UInt16, "Value7")]
        [TestCase(RulesType.Int32, "Value8")]
        [TestCase(RulesType.UInt32, "Value9")]
        [TestCase(RulesType.Int64, "Value10")]
        [TestCase(RulesType.UInt64, "Value11")]
        [TestCase(RulesType.Single, "Value12")]
        [TestCase(RulesType.Double, "Value13")]
        [TestCase(RulesType.Decimal, "Value14")]
        public void GivenANumericLiteralConvertedToANumericType_WhenGeneratedAndRead_ThenItShouldCompileAndStayStable(RulesType type, string fieldName)
        {
            var (typeSystem, sources) = Fixture();
            var generatedFile = Path.Combine(Folder, "RoundTripModel.Rules.g.cs");
            var field = new ReferenceRuleExpression(new(type), "model", [fieldName]);
            var value = new ConvertRuleExpression(new(type), new ConstantRuleExpression(new(RulesType.Int32), "10"));
            var program = new RulesProgram([new FieldRuleStatement(field, [new SetValueRuleOperation(value)])]);

            AssertStableRoundTrip(program, typeSystem, sources, generatedFile);
        }

        [Test]
        public void GivenAListPassedToAnEnumerableDependencyParameter_WhenGeneratedAndRead_ThenItShouldCompileAndStayStable()
        {
            var (typeSystem, sources) = Fixture("namespace Demo.Rules.Dependencies { public interface INumbers { int Sum(IEnumerable<int> values); } }");
            var generatedFile = Path.Combine(Folder, "RoundTripModel.Rules.g.cs");
            var field = new ReferenceRuleExpression(new(RulesType.Int32), "model", ["Value8"]);
            var numbers = new ReferenceRuleExpression(new(RulesType.Int32, Collection: CollectionType.List), "model", ["Numbers"]);
            var method = new RuleMethodReference(null, "Sum", RuleDispatch.External, [new(RulesType.Int32, Collection: CollectionType.Generic)], [], "Demo.Rules.Dependencies.INumbers");
            var call = new CallRuleExpression(new(RulesType.Int32), method, null, [numbers]);
            var program = new RulesProgram([new FieldRuleStatement(field, [new MinRuleOperation(call)])]);

            AssertStableRoundTrip(program, typeSystem, sources, generatedFile);
        }

        [Test]
        public void GivenAnUnknownField_WhenGenerated_ThenItShouldBeRejected()
        {
            var (typeSystem, _) = Fixture();
            var field = new ReferenceRuleExpression(new(RulesType.Int32), "model", ["DoesNotExist"]);
            var program = new RulesProgram([new FieldRuleStatement(field, [])]);

            var generate = () => new RulesCSharpGenerator(typeSystem, MessageResources, "Demo").Generate(program);

            generate.Should().Throw<ArgumentException>();
        }

        [Test]
        public void GivenANumericLiteralContainingSourceCode_WhenGenerated_ThenItShouldBeRejected()
        {
            var (typeSystem, _) = Fixture();
            var field = new ReferenceRuleExpression(new(RulesType.Int32), "model", ["Value8"]);
            var value = new ConstantRuleExpression(new(RulesType.Int32), "0); System.Console.WriteLine(1)");
            var program = new RulesProgram([new FieldRuleStatement(field, [new SetValueRuleOperation(value)])]);

            var generate = () => new RulesCSharpGenerator(typeSystem, MessageResources, "Demo").Generate(program);

            generate.Should().Throw<ArgumentException>();
        }

        [Test]
        public void GivenAMethodOutsideTheCatalogue_WhenGenerated_ThenItShouldBeRejected()
        {
            var (typeSystem, _) = Fixture();
            var field = new ReferenceRuleExpression(new(RulesType.String), "model", ["Value1"]);
            var method = new RuleMethodReference(RulesType.String, "Intern", RuleDispatch.Static, [new(RulesType.String)], []);
            var call = new CallRuleExpression(new(RulesType.String), method, null, [new ConstantRuleExpression(new(RulesType.String), "secret.txt")]);
            var program = new RulesProgram([new FieldRuleStatement(field, [new SetValueRuleOperation(call)])]);

            var generate = () => new RulesCSharpGenerator(typeSystem, MessageResources, "Demo").Generate(program);

            generate.Should().Throw<ArgumentException>();
        }

        [Test]
        public void GivenAGeneratedSource_WhenReadAndSerialized_ThenTheContractShouldContainNoEditorStateOrSourceCode()
        {
            var (typeSystem, _) = Fixture();
            var source = Source("if else");
            var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);

            var program = new RulesCSharpReader(typeSystem, MessageResources, "Demo").Read(source);
            var json = JsonSerializer.Serialize(program, options);
            var restored = JsonSerializer.Deserialize<RulesProgram>(json, options)!;

            restored.Statements.Length.Should().Be(1);
            restored.Statements[0].Should().BeOfType<IfRuleStatement>();
            json.Should().NotContain("ruler_");
            json.Should().NotContain("workspace");
            json.Should().NotContain("extraState");
            json.Should().NotContain("global::");
        }

        [Test]
        public void GivenAModelWithCollections_WhenTheTypeSystemIsCreated_ThenCollectionFieldsShouldHaveAListType()
        {
            var (typeSystem, _) = Fixture();

            var people = typeSystem.Fields(typeSystem.ModelType)
                .Single(field => field.Name == "People");

            typeSystem.ModelType.IsNullable.Should().BeFalse();
            people.IsCollection.Should().BeTrue();
            people.Type.Name.Should().Be("Person");

            typeSystem.Reference(people)
                .Should().Be(new RulesTypeReference(RulesType.Complex, Collection: CollectionType.List, Name: "Person"));
        }

        [Test]
        public void GivenDependenciesWithAsyncMethods_WhenTheTypeSystemIsCreated_ThenTaskResultsShouldBeExposed()
        {
            var (typeSystem, _) = Fixture();

            var method = typeSystem.ExternalDependencies[0].Methods.Single(item => item.Name == "ComputeAsync");

            typeSystem.ExternalDependencies.Length.Should().Be(4);
            method.IsAsync.Should().BeTrue();
            method.ReturnType.Should().Be(new RulesTypeReference(RulesType.Int32));
        }

        [TestCase("ICollection<int>", CollectionType.Generic)]
        [TestCase("IList<int>", CollectionType.Generic)]
        [TestCase("HashSet<int>", CollectionType.Generic)]
        [TestCase("int[]", CollectionType.Generic)]
        [TestCase("List<int>", CollectionType.List)]
        public void GivenADependencyMethodWithACollectionResult_WhenTheDependenciesAreRead_ThenTheResultShouldBeACollection(string type, CollectionType collection)
        {
            var source = $"namespace Demo {{ public interface IDependency {{ {type} Get(); }} }}";
            var sources = new Dictionary<string, string> { [Path.Combine(Folder, "IDependency.cs")] = source };

            var dependency = ExternalDependencyReader.Read(sources, Folder).Single();

            var method = dependency.Methods.Should().ContainSingle().Subject;
            var expected = new RulesTypeReference(RulesType.Int32, Collection: collection);
            method.ReturnType.Should().Be(expected);
        }

        [TestCase("IEnumerable<int>", CollectionType.Generic)]
        [TestCase("List<int>", CollectionType.List)]
        public void GivenADependencyMethodWithACollectionParameter_WhenTheDependenciesAreRead_ThenTheParameterShouldBeACollection(string type, CollectionType collection)
        {
            var source = $"namespace Demo {{ public interface IDependency {{ int Get({type} values); }} }}";
            var sources = new Dictionary<string, string> { [Path.Combine(Folder, "IDependency.cs")] = source };

            var dependency = ExternalDependencyReader.Read(sources, Folder).Single();

            var method = dependency.Methods.Should().ContainSingle().Subject;
            method.Parameters.Single().Type.Should().Be(new RulesTypeReference(RulesType.Int32, Collection: collection));
        }

        [TestCase("System.IO.Stream Get(int value);")]
        [TestCase("int Get(System.IO.Stream value);")]
        [TestCase("int Get(ICollection<int> values);")]
        [TestCase("int Get(IList<int> values);")]
        [TestCase("int Get(HashSet<int> values);")]
        [TestCase("int Get(int[] values);")]
        public void GivenADependencyMethodWithAnUnsupportedType_WhenTheDependenciesAreRead_ThenTheMethodShouldBeLeftOut(string method)
        {
            var source = $"namespace Demo {{ public interface IDependency {{ int Compute(int value); {method} }} }}";
            var sources = new Dictionary<string, string> { [Path.Combine(Folder, "IDependency.cs")] = source };

            var dependency = ExternalDependencyReader.Read(sources, Folder).Single();

            dependency.Methods.Should().ContainSingle().Which.Name.Should().Be("Compute");
        }

        [TestCase("attribute")]
        [TestCase("namespace")]
        [TestCase("body")]
        [TestCase("property")]
        [TestCase("directive")]
        public void GivenAHandEditedOrForeignGeneratedSource_WhenRead_ThenItShouldBeRejected(string change)
        {
            var (typeSystem, _) = Fixture();
            var source = Source("empty");
            source = change switch
            {
                "attribute" => source.Replace($"[GeneratedCode(\"{RulesCSharpReader.GeneratedTool}\", \"1\")]", "[Obsolete]"),
                "namespace" => source.Replace("namespace Demo", "namespace Other"),
                "body" => source.Replace("BuildGenerated(rules);", "System.Console.WriteLine(\"unexpected\");"),
                "property" => source.Replace("        public override void Build", "        public int Extra { get; set; }\n        public override void Build"),
                _ => source + "\n#if DEBUG\n#endif"
            };

            var read = () => new RulesCSharpReader(typeSystem, MessageResources, "Demo").Read(source);

            read.Should().Throw<ArgumentException>();
        }

        [Test]
        public void GivenAGeneratedSourceWithCrlfLineEndings_WhenRead_ThenItShouldBeAccepted()
        {
            var (typeSystem, _) = Fixture();
            var source = Source("if else");

            var program = new RulesCSharpReader(typeSystem, MessageResources, "Demo").Read(source.ReplaceLineEndings("\r\n"));

            new RulesCSharpGenerator(typeSystem, MessageResources, "Demo").Generate(program).Should().Be(source);
        }

        [Test]
        public void GivenAnUnsupportedExpression_WhenRead_ThenItShouldBeRejected()
        {
            var (typeSystem, _) = Fixture();
            var source = Source("legacy trim").Replace(".Trim()", ".ToUpper()");

            var read = () => new RulesCSharpReader(typeSystem, MessageResources, "Demo").Read(source);

            read.Should().Throw<ArgumentException>();
        }

        [Test]
        public void GivenAMaxReferencingTheCurrentModel_WhenGenerated_ThenItShouldBeRejected()
        {
            var (typeSystem, _) = Fixture();
            var field = new ReferenceRuleExpression(new(RulesType.Int32), "model", ["Value8"]);
            var program = new RulesProgram([new FieldRuleStatement(field, [new MaxRuleOperation(field)])]);

            var generate = () => new RulesCSharpGenerator(typeSystem, MessageResources, "Demo").Generate(program);

            generate.Should().Throw<ArgumentException>();
        }

        [Test]
        public void GivenARangeMinimumReferencingTheCurrentModel_WhenGenerated_ThenItShouldBeRejected()
        {
            var (typeSystem, _) = Fixture();
            var field = new ReferenceRuleExpression(new(RulesType.Int32), "model", ["Value8"]);
            var program = new RulesProgram([new FieldRuleStatement(field, [new RangeRuleOperation(field, new ConstantRuleExpression(new(RulesType.Int32), "9"))])]);

            var generate = () => new RulesCSharpGenerator(typeSystem, MessageResources, "Demo").Generate(program);

            generate.Should().Throw<ArgumentException>();
        }

        [Test]
        public void GivenARuleTargetingTheModelInsideForEach_WhenGenerated_ThenItShouldBeRejected()
        {
            var (typeSystem, _) = Fixture();
            var people = new ReferenceRuleExpression(new(RulesType.Complex, Collection: CollectionType.List, Name: "Person"), "model", ["People"]);
            var field = new ReferenceRuleExpression(new(RulesType.Int32), "model", ["Value8"]);
            var program = new RulesProgram([new ForEachRuleStatement("person", people, [new FieldRuleStatement(field, [])])]);

            var generate = () => new RulesCSharpGenerator(typeSystem, MessageResources, "Demo").Generate(program);

            generate.Should().Throw<ArgumentException>();
        }

        [Test]
        public void GivenAnErrorMessageReferencingTheCurrentModel_WhenGenerated_ThenItShouldBeRejected()
        {
            var (typeSystem, _) = Fixture();
            var message = new ReferenceRuleExpression(new(RulesType.String), "model", ["Value1"]);
            var condition = new ConstantRuleExpression(new(RulesType.Boolean), "true");
            var program = new RulesProgram([new IfRuleStatement(condition, [new ErrorRuleStatement(message, [message])], [])]);

            var generate = () => new RulesCSharpGenerator(typeSystem, MessageResources, "Demo").Generate(program);

            generate.Should().Throw<ArgumentException>();
        }

        [Test]
        public void GivenAValidationMessageThatIsNotAResource_WhenGenerated_ThenItShouldBeRejected()
        {
            var (typeSystem, _) = Fixture();
            var field = new ReferenceRuleExpression(new(RulesType.Int32), "model", ["Value8"]);
            var message = new ConstantRuleExpression(new(RulesType.String), "Out of range");
            var range = new RangeRuleOperation(new ConstantRuleExpression(new(RulesType.Int32), "1"), new ConstantRuleExpression(new(RulesType.Int32), "9"), message);
            var program = new RulesProgram([new FieldRuleStatement(field, [range])]);

            var generate = () => new RulesCSharpGenerator(typeSystem, MessageResources, "Demo").Generate(program);

            generate.Should().Throw<ArgumentException>();
        }

        [Test]
        public void GivenAMessageWithAnUnknownKey_WhenGenerated_ThenItShouldBeRejected()
        {
            var (typeSystem, _) = Fixture();
            var field = new ReferenceRuleExpression(new(RulesType.Int32), "model", ["Value8"]);
            var message = new ResourceRuleExpression(new(RulesType.String), "Missing", "Missing text");
            var range = new RangeRuleOperation(new ConstantRuleExpression(new(RulesType.Int32), "1"), new ConstantRuleExpression(new(RulesType.Int32), "9"), message);
            var program = new RulesProgram([new FieldRuleStatement(field, [range])]);

            var generate = () => new RulesCSharpGenerator(typeSystem, MessageResources, "Demo").Generate(program);

            generate.Should().Throw<ArgumentException>();
        }

        [Test]
        public void GivenAGeneratedSourceWithAMissingMessageResource_WhenRead_ThenItShouldBeRejected()
        {
            var (typeSystem, _) = Fixture();
            var source = Source("RANGE with message");

            var read = () => new RulesCSharpReader(typeSystem, new("Demo.Resource", []), "Demo").Read(source);

            read.Should().Throw<ArgumentException>();
        }

        private static (RulesModel TypeSystem, Dictionary<string, string> Sources) Fixture(string? dependency = null)
        {
            var modelFile = Path.Combine(Folder, "RoundTripModel.cs");
            var source = File.ReadAllText(Path.Combine(Folder, "Model.cs.txt"));
            var sources = new Dictionary<string, string> { [modelFile] = source };
            if (dependency != null)
                sources[Path.Combine(Folder, "IDependency.cs")] = dependency;
            var model = new ViewModelParser().Parse(source)!;
            var dependencies = ExternalDependencyReader.Read(sources, Folder);
            return (new RulesModel(Descriptor(model), dependencies), sources);
        }

        internal static ViewModelDescriptorForRules Descriptor(ViewModelDefinition viewModel) => new()
        {
            Name = viewModel.Name,
            Namespace = "Demo",
            ClassName = viewModel.Name,
            Fields = viewModel.Properties.Select(property => new FieldDescriptorForRules
            {
                Name = property.Name,
                Type = property.Type,
                IsNullable = property.IsNullable,
                IsCollection = property.IsCollection,
                IsCollectionElementNullable = property.IsCollectionElementNullable,
                CanWrite = property.CanWrite
            }).ToArray()
        };

        private static ProgramCase[] ReadPrograms()
            => JsonSerializer.Deserialize<ProgramCase[]>(File.ReadAllText(Path.Combine(Folder, "programs.json")), Options)!;

        private static string Source(string name)
        {
            var (typeSystem, _) = Fixture();
            return new RulesCSharpGenerator(typeSystem, MessageResources, "Demo").Generate(ReadPrograms().Single(item => item.Name == name).Program);
        }

        private static void AssertStableRoundTrip(RulesProgram program, RulesModel typeSystem, Dictionary<string, string> sources, string generatedFile)
        {
            var generator = new RulesCSharpGenerator(typeSystem, MessageResources, "Demo");
            var firstSource = generator.Generate(program);
            RulesSourceValidation.Validate(firstSource, MessageResources, generatedFile, sources);
            var read = new RulesCSharpReader(typeSystem, MessageResources, "Demo").Read(firstSource);
            var secondSource = generator.Generate(read);
            RulesSourceValidation.Validate(secondSource, MessageResources, generatedFile, sources);

            var first = CSharpSyntaxTree.ParseText(firstSource).GetRoot();
            var second = CSharpSyntaxTree.ParseText(secondSource).GetRoot();
            first.IsEquivalentTo(second).Should().BeTrue("the regenerated source should be equivalent to the first one, but it was:{0}{1}", Environment.NewLine, secondSource);

            sources[generatedFile] = secondSource;
            AssertCompiles(RulesSourceValidation.WithResources(sources, MessageResources));
        }

        private static void AssertCompiles(Dictionary<string, string> sources)
        {
            using var stream = new MemoryStream();
            var emit = RulesCompilation.Create(sources).Emit(stream);
            emit.Success.Should().BeTrue("the generated source should compile, but:{0}{1}", Environment.NewLine, string.Join(Environment.NewLine, emit.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)));
        }

        public record ProgramCase(string Name, RulesProgram Program);
    }
}
