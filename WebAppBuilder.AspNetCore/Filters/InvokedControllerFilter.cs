using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace WebAppBuilder.AspNetCore.Filters
{
    internal class InvokedControllerFilter : IActionFilter
    {
        public void OnActionExecuted(ActionExecutedContext context) { }

        public void OnActionExecuting(ActionExecutingContext context)
        {
            context.HttpContext.Features.Set<IInvokedControllerFeature>(new InvokedControllerFeature(context.Controller as Controller));
        }
    }

    internal interface IInvokedControllerFeature
    {
        Controller? Controller { get; }
    }
    internal class InvokedControllerFeature : IInvokedControllerFeature
    {
        public InvokedControllerFeature(Controller? controller)
        {
            Controller = controller;
        }
        public Controller? Controller { get; }
    }
}
