namespace WebAppBuilder.ComponentModel
{
    public abstract class FormOperation
    {
        protected FormOperation()
        {
        }
    }

    public class CancelFormOperation : FormOperation { }

    public class SaveFormOperation : FormOperation { }
}
