namespace WebAppBuilder.Designer.CSharp.Domain
{
    public abstract class TypeDefinition
    {
        public required string Name { get; init; }

        public override string ToString() => Name;
    }
}
