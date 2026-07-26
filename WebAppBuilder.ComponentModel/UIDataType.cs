namespace WebAppBuilder.ComponentModel
{
    public enum UIDataType
    {
        Bool,
        Date,
        DateTime,
        Time,
        Duration,
        Float,
        Int,
        String,
        UInt,
        File
    }

    public static class UIDataTypeHelper
    {
        public static UIDataType? GetUIDataTypeOrNull(Type type, Func<Type, UIDataType?> getUIDataTypeOrNullExternal)
        {
            if (type == typeof(string))
                return UIDataType.String;
            if (type == typeof(char))
                return UIDataType.String;

            type = Nullable.GetUnderlyingType(type) ?? type;

            if (type == typeof(Guid))
                return UIDataType.String;
            if (type == typeof(bool))
                return UIDataType.Bool;
            if (IsInteger(type))
                return UIDataType.Int;
            if (type.IsEnum)
                return UIDataType.String;
            if (type == typeof(DateTime) || type == typeof(DateTimeOffset))
                return UIDataType.DateTime;
            if (type == typeof(DateOnly))
                return UIDataType.Date;
            if (type == typeof(TimeSpan))
                return UIDataType.Duration;
            if (type == typeof(TimeOnly))
                return UIDataType.Time;
            if (IsFloat(type))
                return UIDataType.Float;
            if (IsUnsignedInteger(type))
                return UIDataType.UInt;

            var uiDataTypeOrNullExternal = getUIDataTypeOrNullExternal(type);
            if (uiDataTypeOrNullExternal != null)
                return uiDataTypeOrNullExternal.Value;

            var enumerableElementType = GetEnumerableElementType(type);
            if (enumerableElementType != null)
                return GetUIDataTypeOrNull(enumerableElementType, getUIDataTypeOrNullExternal);

            return null;
        }

        static bool IsUnsignedInteger(Type type)
        {
            return new[] { typeof(byte), typeof(ushort), typeof(uint), typeof(ulong) }.Contains(type);
        }

        static bool IsInteger(Type type)
        {
            return new[] { typeof(sbyte), typeof(short), typeof(int), typeof(long) }.Contains(type);
        }

        static bool IsFloat(Type type)
        {
            return new[] { typeof(decimal), typeof(float), typeof(double) }.Contains(type);
        }

        static Type? GetEnumerableElementType(Type type)
        {
            if (type == typeof(string))
                return null;
            if (type.IsArray)
                return type.GetElementType();
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IEnumerable<>))
                return type.GetGenericArguments()[0];
            var enumerableInterface = type.GetInterfaces().SingleOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEnumerable<>));
            if (enumerableInterface != null)
                return enumerableInterface.GetGenericArguments()[0];
            return null;
        }
    }
}
