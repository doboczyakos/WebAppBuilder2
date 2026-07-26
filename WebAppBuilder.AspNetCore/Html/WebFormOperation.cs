namespace WebAppBuilder.AspNetCore.Html
{
    public class WebFormOperation
    {
        public FormButtonOperation Operation { get; }
        public string? Url { get; init; }
        public string Text { get; }
        public string? ConfirmationMessage { get; init; }
        public string? AdditionalCssClass { get; init; }

        internal WebFormOperation(FormButtonOperation operation, string text)
        {
            Operation = operation;
            Text = text;
        }
    }

    public enum FormButtonOperation
    {
        Submit,
        Cancel,
        Navigate
    }
}
