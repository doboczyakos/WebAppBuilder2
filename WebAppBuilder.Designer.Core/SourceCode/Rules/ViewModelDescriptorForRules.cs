using WebAppBuilder.Designer.CSharp.Domain;

namespace WebAppBuilder.Designer.Core.SourceCode.Rules
{
    public class ViewModelDescriptorForRules : ComplexModelDescriptorForRules
    {
        public string Namespace { get; init; } = string.Empty;

        public string? ClassName { get; init; }
    }

    public class ComplexModelDescriptorForRules
    {
        public required string Name { get; init; }

        public bool CanConstruct { get; init; } = true;

        public FieldDescriptorForRules[] Fields { get; set; } = [];
    }

    public class FieldDescriptorForRules : PropertyDefinition
    {
        public CollectionType? CollectionType { get; init; }
    }
}
