namespace WebAppBuilder.AspNetCore.ViewFeatures
{
    public class RenderingConfiguration
    {
        public string? FormLayout { get; private set; }
        public string SubmitButtonCssClasses { get; internal set; } = "btn btn-primary";
        public string CancelButtonCssClasses { get; internal set; } = "btn btn-secondary";
        public FieldTemplateConfiguration FieldTemplates { get; private set; }

        internal RenderingConfiguration()
            : this(null, null, null)
        {
        }

        private RenderingConfiguration(RenderingConfiguration from)
        {
            FormLayout = from.FormLayout;
            FieldTemplates = from.FieldTemplates;
        }

        public RenderingConfiguration(string? formLayout, string? fieldTemplateName, string? complexFieldTemplateName)
        {
            FormLayout = formLayout;
            FieldTemplates = new FieldTemplateConfiguration(fieldTemplateName, complexFieldTemplateName);
        }

        public RenderingConfiguration WithFormLayout(string formLayout)
        {
            return new RenderingConfiguration(this) { FormLayout = formLayout };
        }

        public RenderingConfiguration WithFieldTemplateName(string fieldTemplateName)
        {
            return new RenderingConfiguration(this) { FieldTemplates = FieldTemplates.WithFieldTemplateName(fieldTemplateName) };
        }
        public RenderingConfiguration WithComplexFieldTemplateName(string complexFieldTemplateName)
        {
            return new RenderingConfiguration(this) { FieldTemplates = FieldTemplates.WithComplexFieldTemplateName(complexFieldTemplateName) };
        }
        public RenderingConfiguration WithFieldGroupTemplateName(string fieldGroupTemplateName)
        {
            return new RenderingConfiguration(this) { FieldTemplates = FieldTemplates.WithFieldGroupTemplateName(fieldGroupTemplateName) };
        }

        public RenderingConfiguration WithoutFieldTemplates() => new RenderingConfiguration(this) { FieldTemplates = new FieldTemplateConfiguration(null) };

        internal RenderingConfiguration WithFieldTemplates(FieldTemplateConfiguration fieldTemplates) => new RenderingConfiguration(this) { FieldTemplates = fieldTemplates };
    }

    public class FieldTemplateConfiguration
    {
        public string? FieldTemplateName { get; }
        public string? ComplexFieldTemplateName { get; }
        public string? FieldGroupTemplateName { get; }

        public FieldTemplateConfiguration(string? fieldTemplateName, string? complexFieldTemplateName = null, string? fieldGroupTemplateName = null)
        {
            FieldTemplateName = fieldTemplateName;
            ComplexFieldTemplateName = complexFieldTemplateName ?? fieldTemplateName;
            FieldGroupTemplateName = fieldGroupTemplateName;
        }

        internal FieldTemplateConfiguration WithFieldTemplateName(string fieldTemplateName)
        {
            return new FieldTemplateConfiguration(fieldTemplateName, ComplexFieldTemplateName, FieldGroupTemplateName);
        }

        internal FieldTemplateConfiguration WithComplexFieldTemplateName(string complexFieldTemplateName)
        {
            return new FieldTemplateConfiguration(FieldTemplateName, complexFieldTemplateName, FieldGroupTemplateName);
        }

        internal FieldTemplateConfiguration WithFieldGroupTemplateName(string fieldGroupTemplateName)
        {
            return new FieldTemplateConfiguration(FieldTemplateName, ComplexFieldTemplateName, fieldGroupTemplateName);
        }
    }
}
