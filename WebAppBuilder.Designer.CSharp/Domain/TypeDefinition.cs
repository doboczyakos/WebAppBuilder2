using System.Text.Json.Serialization;

namespace WebAppBuilder.Designer.CSharp.Domain
{
    [JsonPolymorphic(TypeDiscriminatorPropertyName = "definitionType")]
    [JsonDerivedType(typeof(BuiltInTypeDefinition), "builtIn")]
    [JsonDerivedType(typeof(EnumTypeDefinition), "enum")]
    [JsonDerivedType(typeof(ComplexTypeDefinition), "complex")]
    [JsonDerivedType(typeof(OperationTypeDefinition), "operation")]
    public abstract class TypeDefinition
    {
        public required string Name { get; init; }

        public override string ToString() => Name;
    }
}
