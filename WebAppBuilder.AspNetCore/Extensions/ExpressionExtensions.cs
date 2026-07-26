using System.Linq.Expressions;
using System.Reflection;
using LinqKit;

namespace WebAppBuilder.AspNetCore.Extensions
{
    internal static class ExpressionExtensions
    {
        internal static LambdaExpression Concat<T, TResult>(this LambdaExpression parentExpression, Expression<Func<T, TResult>> expression)
        {
            return ExpressionConcatHelper.Get(parentExpression.Parameters[0].Type).Concat(parentExpression, expression);
        }

        abstract class ExpressionConcatHelper
        {
            internal abstract LambdaExpression Concat<TModel, TProperty>(LambdaExpression left, Expression<Func<TModel, TProperty>> right);

            public static ExpressionConcatHelper Get(Type originalModelType)
            {
                return (ExpressionConcatHelper)Activator.CreateInstance(typeof(ExpressionConcatHelper<>).MakeGenericType(originalModelType))!;
            }
        }

        class ExpressionConcatHelper<TOriginalModel> : ExpressionConcatHelper
        {
            internal override LambdaExpression Concat<TModel, TProperty>(LambdaExpression left, Expression<Func<TModel, TProperty>> right)
            {
                var typedLeft = (Expression<Func<TOriginalModel, TModel>>)left;
                return Linq.Expr((TOriginalModel m) => right.Invoke(typedLeft.Invoke(m))).Expand();
            }
        }

        internal static MemberInfo? GetMemberInfo(this LambdaExpression lambdaExpression)
        {
            if (lambdaExpression == null)
                return null;

            var body = lambdaExpression.Body;
            if (body.NodeType == ExpressionType.Convert)
                body = ((UnaryExpression)body).Operand;
            var memberExpression = body as MemberExpression;
            if (memberExpression != null && memberExpression.Expression?.Type != memberExpression.Member.DeclaringType)
            {
                var memberInfo = memberExpression.Expression?.Type.GetMember(memberExpression.Member.Name).FirstOrDefault(member => member.MemberType == memberExpression.Member.MemberType);
                if (memberInfo != null)
                    return memberInfo;
            }
            return memberExpression?.Member;
        }
    }
}
