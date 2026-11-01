namespace WebAppBuilder.Designer.Core.SourceCode.ViewModels
{
    public class ViewModelDescriptor : ComplexModelDescriptor
    {
        public required int ProjectId { get; init; }

        public string? Title { get; set; }

        public FormOperationDescriptor[] Operations { get; set; } = [];
    }

    public class ComplexModelDescriptor
    {
        public required string Name { get; init; }

        public FieldDescriptor[] Fields { get; set; } = [];
    }

    public class FieldDescriptor
    {
        public required string Name { get; set; }

        public string? OriginalName { get; set; }

        public required FieldType Type { get; set; }

        public required FieldProperties Properties { get; set; }

        public string? DefaultLabel { get; set; }
    }

    public class FieldType
    {
        public ControlType? ControlType { get; set; }

        public ComplexModelDescriptor? ComplexType { get; set; }
    }

    public class FieldProperties
    {
        public DateTimeType? DateTimeType { get; set; }

        public NumberType? NumberType { get; set; }

        public string[]? Options { get; set; }
    }

    public class FormOperationDescriptor
    {
        public string? Name { get; set; }

        public required Operation Operation { get; set; }

        public string? DefaultLabel { get; set; }

        public string? ConfirmationMessage { get; set; }
    }

    public enum ControlType
    {
        TextBox,
        TextArea,
        Password,
        NumericTextBox,
        Date,
        DateTime,
        Time,
        Duration,
        DropDownList,
        RadioButtons,
        CheckBox
    }

    public enum DateTimeType
    {
        Local,
        TimeZoneDependent
    }

    public enum NumberType
    {
        Float,
        Double,
        Decimal,
        SByte,
        Short,
        Int,
        Long,
        Byte,
        UShort,
        UInt,
        ULong
    }

    public enum Operation
    {
        Save,
        Cancel,
        Custom
    }
}
