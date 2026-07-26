namespace WebAppBuilder.ComponentModel.Annotations
{
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public class MultiSelectTypeAttribute : Attribute
    {
        public MultiSelectType MultiSelectType { get; }
        public Orientation Orientation { get; }

        public MultiSelectTypeAttribute(MultiSelectType multiSelectType, Orientation orientation = Orientation.Default)
        {
            MultiSelectType = multiSelectType;
            Orientation = orientation;
        }
    }

    public enum MultiSelectType
    {
        Default,
        CheckBoxList
    }
}
