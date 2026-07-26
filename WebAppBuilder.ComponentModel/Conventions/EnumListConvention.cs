using System.Reflection;
using RuLeR;
using RuLeR.Runtime.Lists;
using WebAppBuilder.ComponentModel.Annotations;

namespace WebAppBuilder.ComponentModel.Conventions
{
    public class EnumListConvention : RuLeRConvention
    {
        protected override void ConfigureField<TEntity, TBaseProperty, TProperty>(ConventionFieldRuleBuilder<TEntity, TBaseProperty, TProperty> field)
        {
            field.OfEnumPropertyType().WithRule(r => r.WithList(() => GetEnumList<TProperty>()));
        }

        private static List GetEnumList<TProperty>()
        {
            var type = Nullable.GetUnderlyingType(typeof(TProperty)) ?? typeof(TProperty);
            var enumValues = Enum.GetValues(type).Cast<Enum>();

            return new List { Items = enumValues.Select(e => new ListItem { Value = e.ToString(), TextFactory = GetDisplayNameFactory(e) }).ToArray() };

            static TextFactory GetDisplayNameFactory(Enum enumValue)
            {
                var fieldInfo = enumValue.GetType().GetField(enumValue.ToString());
                var displayAttribute = fieldInfo?.GetCustomAttribute<DisplayAttribute>();
                return new(() => displayAttribute?.GetName() ?? enumValue.ToString());
            }
        }

        class TextFactory
        {
            private readonly Func<string> _textFactory;
            internal TextFactory(Func<string> textFactory) => _textFactory = textFactory;
            public override string ToString() => _textFactory();
        }
    }
}
