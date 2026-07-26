namespace WebAppBuilder.Designer.CSharp.Domain
{
    public abstract class ClassDefinition : TypeDefinition
    {
        public DisplayAttributeDefinition? DisplayAttribute { get; init; }

        private ViewModelPropertyDefinition[] _properties = [];
        public ViewModelPropertyDefinition[] Properties { get => _properties; init => _properties = value; }
        internal void SetProperties(ViewModelPropertyDefinition[] value) => _properties = value;
    }
}
