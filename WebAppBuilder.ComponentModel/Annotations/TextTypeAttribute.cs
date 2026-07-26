namespace WebAppBuilder.ComponentModel.Annotations
{
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public class TextTypeAttribute : Attribute
    {
        public TextType TextType { get; }

        public TextTypeAttribute(TextType textType)
        {
            TextType = textType;
        }
    }

    public enum TextType
    {
        Default,
        MultiLine,
        Password
    }
}
