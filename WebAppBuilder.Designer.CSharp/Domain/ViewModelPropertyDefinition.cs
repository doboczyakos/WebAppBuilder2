using System.Text.Json.Serialization;

namespace WebAppBuilder.Designer.CSharp.Domain
{
    public class ViewModelPropertyDefinition : PropertyDefinition
    {
        public required DisplayAttributeDefinition DisplayAttribute { get; init; }

        [JsonIgnore]
        public Attribute[] Attributes { get; init; } = [];
    }
}
