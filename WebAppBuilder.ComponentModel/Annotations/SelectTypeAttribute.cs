namespace WebAppBuilder.ComponentModel.Annotations
{
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public class SelectTypeAttribute : Attribute
    {
        public SelectType SelectType { get; }
        public Orientation Orientation { get; }

        public SelectTypeAttribute(SelectType selectType, Orientation orientation = Orientation.Default)
        {
            SelectType = selectType;
            Orientation = orientation;
        }
    }

    public enum SelectType
    {
        Default,
        RadioButtons
    }
}
