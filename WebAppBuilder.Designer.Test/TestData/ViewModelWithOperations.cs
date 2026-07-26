using WebAppBuilder.ComponentModel;
using WebAppBuilder.ComponentModel.Annotations;

namespace WebAppBuilder.Designer.Test.TestData
{
    public class ViewModelWithOperations : ViewModel<ViewModelWithOperationsOperations>
    {
    }

    public class ViewModelWithOperationsOperations : FormOperationContainer
    {
        [Display(ResourceType = typeof(Resource), Name = nameof(Resource.ViewModelWithOperationsOperations_Save))]
        [ConfirmationMessage(ResourceType = typeof(Resource), Message = nameof(Resource.ViewModelWithOperationsOperations_SaveConfirmation))]
        public SaveFormOperation? Save { get; }

        [Display(ResourceType = typeof(Resource), Name = nameof(Resource.ViewModelWithOperationsOperations_Cancel))]
        public CancelFormOperation? Cancel { get; }
    }
}
