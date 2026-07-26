using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace WebAppBuilder.AspNetCore.Html
{
    public abstract class FieldContentFactory
    {
        private readonly Func<IDictionary<string, object>, IHtmlContent> _contentFactory;

        internal FieldContentFactory(Func<IDictionary<string, object>, IHtmlContent> contentFactory)
        {
            _contentFactory = contentFactory ?? throw new ArgumentNullException(nameof(contentFactory));
        }

        public IHtmlContent Content(object? htmlAttributes = null)
        {
            return Content(HtmlHelper.AnonymousObjectToHtmlAttributes(htmlAttributes));
        }
        public IHtmlContent Content(IDictionary<string, object> htmlAttributes)
        {
            return _contentFactory(htmlAttributes ?? throw new ArgumentNullException(nameof(htmlAttributes)));
        }
    }

    public class FieldTemplateModel : FieldContentFactory
    {
        public string Name { get; }
        public string Id { get; }

        private readonly Lazy<string?> _label;
        public IHtmlContent Label => new HtmlString(_label.Value);

        public IHtmlContent Attributes { get; }

        internal FieldTemplateModel(Func<IDictionary<string, object>, IHtmlContent> contentFactory)
            : this(string.Empty, () => null, null, contentFactory)
        {
        }

        internal FieldTemplateModel(string name, Func<string?> labelFactory, string? attributes)
            : this(name, labelFactory, attributes, attr => HtmlString.Empty)
        {
        }

        internal FieldTemplateModel(string name, Func<string?> labelFactory, Func<IDictionary<string, object>, IHtmlContent> contentFactory)
            : this(name, labelFactory, null, contentFactory)
        {
        }

        internal FieldTemplateModel(string name, Func<string?> labelFactory, string? attributes, Func<IDictionary<string, object>, IHtmlContent> contentFactory)
            : base(contentFactory)
        {
            Name = name ?? string.Empty;
            Id = name ?? string.Empty;
            _label = new(labelFactory, false);
            Attributes = !string.IsNullOrWhiteSpace(attributes) ? new HtmlString(" " + attributes) : HtmlString.Empty;
        }
    }

    public class ComplexFieldContentFactory : FieldContentFactory
    {
        public bool IsPostfix { get; }

        internal ComplexFieldContentFactory(Func<IDictionary<string, object>, IHtmlContent> contentFactory, bool isPostfix)
            : base(contentFactory)
        {
            IsPostfix = isPostfix;
        }
    }

    public class ComplexFieldTemplateModel : FieldTemplateModel
    {
        public ComplexFieldContentFactory[] FieldContentFactories { get; }

        internal ComplexFieldTemplateModel(string name, Func<string?> labelFactory, params ComplexFieldContentFactory[] contentFactories)
            : base(name, labelFactory, attr => AggregatedContent(contentFactories, attr))
        {
            FieldContentFactories = contentFactories;
        }

        private static IHtmlContent AggregatedContent(ComplexFieldContentFactory[] contentFactories, IDictionary<string, object> htmlAttributes)
        {
            var contentBuilder = new HtmlContentBuilder();
            foreach (var fieldContentFactory in contentFactories)
            {
                contentBuilder.AppendLine(fieldContentFactory.Content(htmlAttributes));
            }
            return contentBuilder;
        }
    }

    public class FieldGroupTemplateModel : FieldTemplateModel
    {
        internal FieldGroupTemplateModel(string name, Func<string?> labelFactory, Func<IHtmlContent> contentFactory)
            : base(name, labelFactory, null, _ => contentFactory())
        {
        }
    }
}
