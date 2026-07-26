using static RuLeR.RuLeR;

namespace WebAppBuilder.ComponentModel.Conventions
{
    public static class RuLeRConventionRegistration
    {
        private static readonly Lazy<object?> _registerLazy = new(() => { AddConventions(); return null; });

        public static void Register() => _ = _registerLazy.Value;

        private static void AddConventions()
        {
            AddConvention<EnumListConvention>();
        }
    }
}
