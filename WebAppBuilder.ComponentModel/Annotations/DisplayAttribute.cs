using System.Runtime.CompilerServices;

namespace WebAppBuilder.ComponentModel.Annotations
{
    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Class, AllowMultiple = false)]
    public class DisplayAttribute : Attribute
    {
        public string? Name { get; set; }
        public string? Description { get; set; }
        public int Order { get; set; }
        public Type? ResourceType { get; set; }

        public DisplayAttribute([CallerLineNumber]int order = 0)
        {
            Order = order;
        }

        public string? GetDescription() => new System.ComponentModel.DataAnnotations.DisplayAttribute { Description = Description, ResourceType = ResourceType }.GetDescription();
        public string? GetName() => new System.ComponentModel.DataAnnotations.DisplayAttribute { Name = Name, ResourceType = ResourceType }.GetName();
    }
}
