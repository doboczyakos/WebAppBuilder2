using System.Linq.Expressions;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace WebAppBuilder.AspNetCore.Html
{
    public static partial class FieldExtensions
    {
        public static async Task<IHtmlContent> FieldsFor<TModel, TRendered>(this IHtmlHelper<TModel> htmlHelper, Expression<Func<TModel, TRendered>> expression)
            where TModel : class
            where TRendered : class
        {
            var builder = new HtmlContentBuilder();

            await new FieldHelper<TModel, TRendered>(expression).Fields(htmlHelper, builder);

            return builder;
        }

        public static async Task<IHtmlContent> FieldFor<TModel, TProperty>(this IHtmlHelper<TModel> htmlHelper, Expression<Func<TModel, TProperty>> expression)
            where TModel : class
        {
            var builder = new HtmlContentBuilder();
            
            await new FieldHelper<TModel, TProperty>(expression).Field(htmlHelper, builder);

            return builder;
        }

        public static IHtmlContent FullNameFor<TModel, TProperty>(this IHtmlHelper<TModel> htmlHelper, Expression<Func<TModel, TProperty>> expression)
            where TModel : class
        {
            return new HtmlString(new FieldHelper<TModel, TProperty>(expression).FullName(htmlHelper));
        }
    }
}
