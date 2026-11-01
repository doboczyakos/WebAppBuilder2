using FluentAssertions;
using WebAppBuilder.Designer.CSharp.Domain;
using WebAppBuilder.Designer.CSharp.Parsing;
using WebAppBuilder.Designer.Core.SourceCode.Rules;

namespace WebAppBuilder.Designer.Test
{
    [TestFixture]
    public class ViewModelMetadataTests
    {
        private const string Source = """
            using System;
            using System.Collections.Generic;
            using System.ComponentModel.DataAnnotations;
            using WebAppBuilder.ComponentModel;
            namespace Demo;

            public enum Status { New, Done }

            public class Person
            {
                [Display] public string? Name { get; set; }
                [Display] public int Age { get; set; }
                [Display] public List<Person> Children { get; set; } = new();
            }

            public class TestModel : ViewModel
            {
                [Display] public string? Name { get; set; }
                [Display] public decimal Amount { get; set; }
                [Display] public Status? State { get; set; }
                [Display] public List<Person> People { get; set; } = new();
                [Display] public List<int?> Numbers { get; set; } = new();
                [Display] public Guid CorrelationId { get; set; }
                [Display] public string ReadOnly => "value";
            }
            """;

        [Test]
        public void GivenAViewModelWithCollectionsAndNullables_WhenParsed_ThenCollectionAndNullabilityShouldBeReturned()
        {
            var viewModelParser = new ViewModelParser();

            var viewModel = viewModelParser.Parse(Source)!;

            var people = viewModel.Properties.Single(p => p.Name == "People");
            people.IsCollection.Should().BeTrue();
            people.Type.Should().BeOfType<ComplexTypeDefinition>();
            people.IsCollectionElementNullable.Should().BeFalse();
            var numbers = viewModel.Properties.Single(p => p.Name == "Numbers");
            numbers.IsCollection.Should().BeTrue();
            numbers.IsCollectionElementNullable.Should().BeTrue();
            viewModel.Properties.Single(p => p.Name == "State").IsNullable.Should().BeTrue();
            viewModel.Properties.Single(p => p.Name == "ReadOnly").CanWrite.Should().BeFalse();
        }

        [Test]
        public void GivenAViewModelDescriptorForRules_WhenUsedByRules_ThenTheSameFieldsAndCanonicalTypesShouldBeAvailable()
        {
            var descriptor = RulesCSharpReaderTests.Descriptor(new ViewModelParser().Parse(Source)!);
            var rules = new RulesModel(descriptor, []);
            var person = new RulesTypeReference(RulesType.Complex, Name: "Person");
            rules.ModelType.Should().Be(new RulesTypeReference(RulesType.Complex, Name: "TestModel"));
            rules.Fields(rules.ModelType).Should().BeSameAs(descriptor.Fields);
            var people = descriptor.Fields.Single(field => field.Name == "People");
            rules.Reference(people).Should().Be(person.In(CollectionType.List));
            rules.Fields(person).Should().BeSameAs(((ComplexTypeDefinition)people.Type).Properties);
            rules.EnumValues(new(RulesType.Enum, Name: "Status")).Should().Equal("New", "Done");
            var children = rules.Fields(person).Single(field => field.Name == "Children");
            rules.Reference(children).Should().Be(rules.Reference(people));
            var numbers = descriptor.Fields.Single(field => field.Name == "Numbers");
            rules.Reference(numbers).Should().Be(new RulesTypeReference(RulesType.Int32, Collection: CollectionType.List, IsElementNullable: true));
        }

        [TestCase("ICollection<Person>")]
        [TestCase("Person[]")]
        public void GivenAViewModelWithACollectionOtherThanList_WhenParsed_ThenItShouldBeRejected(string type)
        {
            var source = Source.Replace("List<Person> People", type + " People");

            var parse = () => new ViewModelParser().Parse(source);

            parse.Should().Throw<InvalidOperationException>().WithMessage("Invalid type");
        }
    }
}
