using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.Routing;

namespace WebAppBuilder.AspNetCore.Extensions
{
    internal static class RenderingExtensions
    {
        internal static IUrlHelper CreateUrlHelper<TModel>(this IHtmlHelper<TModel> htmlHelper) => htmlHelper.ViewContext.CreateUrlHelper();

        internal static IUrlHelper CreateUrlHelper(this ActionContext context)
        {
            return context.HttpContext.RequestServices.GetRequiredService<IUrlHelperFactory>()
                .GetUrlHelper(new ActionContext(context.HttpContext, context.RouteData, context.ActionDescriptor));
        }
    }
}
