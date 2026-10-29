using System.Text.RegularExpressions;

namespace WebAppBuilder.Designer.Core.SourceCode.Rules
{
    public static class RulesTypeCatalog
    {
        private static readonly (RulesType Type, Type ClrType, string? Keyword)[] Types =
        [
            (RulesType.Object, typeof(object), "object"),
            (RulesType.String, typeof(string), "string"),
            (RulesType.Boolean, typeof(bool), "bool"),
            (RulesType.Char, typeof(char), "char"),
            (RulesType.Byte, typeof(byte), "byte"),
            (RulesType.SByte, typeof(sbyte), "sbyte"),
            (RulesType.Int16, typeof(short), "short"),
            (RulesType.UInt16, typeof(ushort), "ushort"),
            (RulesType.Int32, typeof(int), "int"),
            (RulesType.UInt32, typeof(uint), "uint"),
            (RulesType.Int64, typeof(long), "long"),
            (RulesType.UInt64, typeof(ulong), "ulong"),
            (RulesType.Single, typeof(float), "float"),
            (RulesType.Double, typeof(double), "double"),
            (RulesType.Decimal, typeof(decimal), "decimal"),
            (RulesType.DateTime, typeof(DateTime), null),
            (RulesType.DateTimeOffset, typeof(DateTimeOffset), null),
            (RulesType.DateOnly, typeof(DateOnly), null),
            (RulesType.TimeOnly, typeof(TimeOnly), null),
            (RulesType.TimeSpan, typeof(TimeSpan), null),
            (RulesType.Guid, typeof(Guid), null),
            (RulesType.Math, typeof(Math), null),
            (RulesType.Regex, typeof(Regex), null),
            (RulesType.Enumerable, typeof(Enumerable), null),
            (RulesType.RulerList, typeof(RuLeR.Runtime.Lists.List), null),
            (RulesType.RulerListItem, typeof(RuLeR.Runtime.Lists.ListItem), null),
            (RulesType.RulerListItemBase, typeof(RuLeR.Runtime.Lists.ListItemBase), null)
        ];

        private static readonly Dictionary<RulesType, (Type ClrType, string? Keyword)> ByType = Types.ToDictionary(entry => entry.Type, entry => (entry.ClrType, entry.Keyword));
        private static readonly Dictionary<Type, RulesType> ByClrType = Types.ToDictionary(entry => entry.ClrType, entry => entry.Type);
        private static readonly Dictionary<string, RulesType> ByFullName = Types.ToDictionary(entry => FullName(entry.ClrType), entry => entry.Type);
        private static readonly Dictionary<string, RulesType> ByKeyword = Types.Where(entry => entry.Keyword != null).ToDictionary(entry => entry.Keyword!, entry => entry.Type);

        public static IEnumerable<RulesType> ClrTypes => Types.Select(entry => entry.Type);

        public static Type ClrType(RulesType type) => ByType[type].ClrType;

        public static string FullName(Type type) => type.Namespace + "." + type.Name.Split('`')[0];

        public static string FullName(RulesType type) => FullName(ClrType(type));

        public static string FullName(CollectionType collection) => FullName(collection == CollectionType.List ? typeof(List<>) : typeof(IEnumerable<>));

        public static string? Keyword(RulesType type) => ByType[type].Keyword;

        public static bool IsValueType(RulesType type) => type == RulesType.Enum || type != RulesType.Complex && ClrType(type).IsValueType;

        public static RulesType? Find(Type clrType) => ByClrType.TryGetValue(clrType, out var type) ? type : null;

        public static RulesType? FindByFullName(string fullName) => ByFullName.TryGetValue(fullName, out var type) ? type : null;

        public static RulesType? FindByKeyword(string keyword) => ByKeyword.TryGetValue(keyword, out var type) ? type : null;
    }
}
