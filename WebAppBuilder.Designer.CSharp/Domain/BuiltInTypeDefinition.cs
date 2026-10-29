using WebAppBuilder.ComponentModel;

namespace WebAppBuilder.Designer.CSharp.Domain
{
    public class BuiltInTypeDefinition : TypeDefinition
    {
        public required UIDataType? UIDataType { get; init; }

        public required Type Type { private get; init; }

        public string FullName => Type.FullName ?? Type.Name;
    }
}
