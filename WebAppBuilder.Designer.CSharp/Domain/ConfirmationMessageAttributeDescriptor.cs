namespace WebAppBuilder.Designer.CSharp.Domain
{
    public class ConfirmationMessageAttributeDescriptor : Attribute
    {
        public required string ResourceTypeName { get; set; }

        public required string Message { get; set; }
    }
}
