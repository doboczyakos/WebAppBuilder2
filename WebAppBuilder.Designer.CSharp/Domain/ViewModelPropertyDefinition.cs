namespace WebAppBuilder.Designer.CSharp.Domain
{
    public class ViewModelPropertyDefinition
    {
        public required DisplayAttributeDefinition DisplayAttribute { get; init; }

        public Attribute[] Attributes { get; init; } = [];

        public required string Name { get; init; }

        public required TypeDefinition Type { get; init; }

        public override string ToString() => $"{Type} {Name}";
    }
}
