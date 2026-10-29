using System.Reflection;
using WebAppBuilder.Designer.Core.Extensions;
using WebAppBuilder.Designer.CSharp.Domain;

namespace WebAppBuilder.Designer.Core.SourceCode.Rules
{
    internal record RuleMember(string Name, RulesTypeReference Type, bool CanWrite);

    public class RulesModel
    {
        private readonly Dictionary<string, (PropertyDefinition[] Fields, bool CanConstruct)> _objects = new();
        private readonly Dictionary<string, string[]> _enums = new();
        private readonly ViewModelDescriptorForRules _viewModel;

        public RulesModel(ViewModelDescriptorForRules viewModel, ExternalDependencyDescriptor[] externalDependencies)
        {
            _viewModel = viewModel;
            ExternalDependencies = externalDependencies;
            Index(ModelType.Name!, viewModel.Fields, viewModel.CanConstruct);
            ObjectNames = _objects.Keys.ToArray();
            EnumNames = _enums.Keys.ToArray();
            RuntimeTypes = ReadRuntimeTypes();
            foreach (var type in RuntimeTypes)
                Index(type.Name, type.Fields, type.CanConstruct);
        }

        public ExternalDependencyDescriptor[] ExternalDependencies { get; }
        public ComplexModelDescriptorForRules[] RuntimeTypes { get; }
        public string[] ObjectNames { get; }
        public string[] EnumNames { get; }
        public string ModelNamespace => _viewModel.Namespace;
        public RulesTypeReference ModelType => new(RulesType.Complex, Name: _viewModel.ClassName ?? _viewModel.Name);
        public bool IsObject(RulesTypeReference type) => Find(type) != null;
        public bool CanConstruct(RulesTypeReference type) => Find(type)?.CanConstruct == true;
        public string[] EnumValues(RulesTypeReference type) => type.Is(RulesType.Enum) ? _enums.GetValueOrDefault(type.Name ?? string.Empty) ?? [] : [];
        public PropertyDefinition[] Fields(RulesTypeReference type) => Find(type)?.Fields ?? [];

        internal IEnumerable<RuleMember> Members(RulesTypeReference type)
        {
            if (type.Collection == CollectionType.List)
                return [new(nameof(List<object>.Count), new(RulesType.Int32), false)];
            if (type.Is(RulesType.String))
                return [new(nameof(string.Length), new(RulesType.Int32), false)];

            return Fields(type).Select(field => Reference(field) is { } reference ? new RuleMember(field.Name, reference, field.CanWrite) : null).WhereNotNull();
        }

        public RulesTypeReference? Reference(PropertyDefinition field)
        {
            var name = field.Type switch
            {
                BuiltInTypeDefinition builtInType => builtInType.FullName,
                EnumTypeDefinition enumType => enumType.EnumDefinition.Name,
                ComplexTypeDefinition complexType => complexType.Name,
                _ => null
            };
            if (name == null)
                return null;

            RulesTypeReference? element = RulesTypeCatalog.FindByFullName(name) is { } clrType ? new(clrType)
                : _enums.ContainsKey(name) ? new(RulesType.Enum, Name: name)
                : _objects.ContainsKey(name) ? new(RulesType.Complex, Name: name)
                : null;

            if (element == null || !field.IsCollection)
                return element == null ? null : element with { IsNullable = field.IsNullable };

            var collection = (field as FieldDescriptorForRules)?.CollectionType ?? CollectionType.List;
            return (element with { IsNullable = field.IsCollectionElementNullable }).In(collection) with { IsNullable = field.IsNullable };
        }

        private (PropertyDefinition[] Fields, bool CanConstruct)? Find(RulesTypeReference type)
        {
            if (type.Collection != null || type.Type == RulesType.Enum)
                return null;

            return _objects.TryGetValue(type.Type == RulesType.Complex ? type.Name ?? string.Empty : RulesTypeCatalog.FullName(type.Type), out var model) ? model : null;
        }

        private void Index(string name, PropertyDefinition[] fields, bool canConstruct = true)
        {
            if (!_objects.TryAdd(name, (fields, canConstruct))) return;
            foreach (var field in fields)
            {
                if (field.Type is EnumTypeDefinition enumType) _enums.TryAdd(enumType.EnumDefinition.Name, enumType.EnumDefinition.Members);
                if (field.Type is ComplexTypeDefinition complexType) Index(complexType.Name, complexType.Properties);
            }
        }

        private static ComplexModelDescriptorForRules[] ReadRuntimeTypes()
        {
            var nullability = new NullabilityInfoContext();
            var types = new Dictionary<Type, ComplexModelDescriptorForRules>();
            Add(RulesTypeCatalog.ClrType(RulesType.RulerList));
            Add(RulesTypeCatalog.ClrType(RulesType.RulerListItem));
            Add(RulesTypeCatalog.ClrType(RulesType.RulerListItemBase));
            return types.Values.ToArray();

            void Add(Type type)
            {
                if (types.ContainsKey(type) || type == typeof(object) || type == typeof(string) || type.IsValueType) return;
                var model = new ComplexModelDescriptorForRules { Name = type.FullName!, CanConstruct = !type.IsAbstract && !type.IsInterface };
                types.Add(type, model);
                model.Fields = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                    .Where(p => p.GetMethod?.IsPublic == true && p.GetIndexParameters().Length == 0)
                    .Select(p => ReadField(p)).ToArray();
            }

            FieldDescriptorForRules ReadField(PropertyInfo property)
            {
                var info = nullability.Create(property);
                var type = property.PropertyType;
                var element = type.IsArray ? type.GetElementType() : type.IsGenericType && type.GetGenericArguments().Length == 1 &&
                    typeof(System.Collections.IEnumerable).IsAssignableFrom(type) ? type.GetGenericArguments()[0] : null;
                var elementInfo = element == null ? info : type.IsArray ? info.ElementType : info.GenericTypeArguments[0];
                var valueType = element ?? type;
                var unwrapped = Nullable.GetUnderlyingType(valueType) ?? valueType;
                var elementName = unwrapped.FullName!;
                var elementNullable = Nullable.GetUnderlyingType(valueType) != null || elementInfo?.ReadState == NullabilityState.Nullable;
                var isCollection = element != null;
                Add(unwrapped);
                return new FieldDescriptorForRules
                {
                    Name = property.Name, CanWrite = property.SetMethod?.IsPublic == true,
                    Type = unwrapped.IsEnum ? new EnumTypeDefinition { Name = elementName, EnumDefinition = new() { Name = elementName, Members = Enum.GetNames(unwrapped) } }
                        : new BuiltInTypeDefinition { Name = elementName, UIDataType = null, Type = unwrapped },
                    IsNullable = Nullable.GetUnderlyingType(type) != null || info.ReadState == NullabilityState.Nullable,
                    IsCollection = isCollection, IsCollectionElementNullable = isCollection && elementNullable,
                    CollectionType = !isCollection ? null : type.IsArray || type.GetGenericTypeDefinition() != typeof(List<>) ? CollectionType.Generic : CollectionType.List
                };
            }
        }
    }
}
