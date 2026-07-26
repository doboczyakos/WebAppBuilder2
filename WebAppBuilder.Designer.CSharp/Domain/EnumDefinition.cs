namespace WebAppBuilder.Designer.CSharp.Domain
{
    public class EnumTypeDefinition : TypeDefinition
    {
        public required EnumDefinition EnumDefinition { get; init; }
    }

    public class EnumDefinition
    {
        public required string Name { get; init; }

        public required string[] Members { get; init; }
    }
}
