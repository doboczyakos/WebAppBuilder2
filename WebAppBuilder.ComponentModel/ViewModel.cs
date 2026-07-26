namespace WebAppBuilder.ComponentModel
{
    public abstract class ViewModel
    {
        public required string Id { get; init; }

        public string? RowVersion { get; set; }
    }

    public abstract class ViewModel<TFormOperationContainer> : ViewModel
        where TFormOperationContainer : FormOperationContainer, new()
    {
    }
}
