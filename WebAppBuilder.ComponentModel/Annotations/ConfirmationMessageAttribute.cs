namespace WebAppBuilder.ComponentModel.Annotations
{
    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Class, AllowMultiple = false)]
    public class ConfirmationMessageAttribute : Attribute
    {
        public Type? ResourceType { get; set; }
        public required string Message { get; set; }

        public string? GetMessage() => new DisplayAttribute { ResourceType = ResourceType, Name = Message }.GetName();
    }
}
