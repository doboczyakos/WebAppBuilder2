using WebAppBuilder.ComponentModel;

namespace WebAppBuilder.Designer.CSharp.Domain
{
    public class BuiltInTypeDefinition : TypeDefinition
    {
        public required UIDataType UIDataType { get; init; }

        public required Type Type { get; init; }
    }
}
