namespace WebAppBuilder.Designer.CSharp.Domain
{
    public abstract class PropertyDefinition
    {
        public required string Name { get; init; }

        public required TypeDefinition Type { get; init; }

        public bool IsNullable { get; init; }

        public bool IsCollection { get; init; }

        public bool IsCollectionElementNullable { get; init; }

        public bool CanWrite { get; init; }

        public override string ToString() => $"{Type} {Name}";
    }
}
