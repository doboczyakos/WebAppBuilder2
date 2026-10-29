using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using WebAppBuilder.ComponentModel;
using WebAppBuilder.ComponentModel.Annotations;
using WebAppBuilder.Designer.CSharp.Domain;

namespace WebAppBuilder.Designer.CSharp.Parsing
{
    public class ViewModelParser
    {
        public string GetNamespace(string code)
        {
            return GetNamespaceDeclaration(CSharpSyntaxTree.ParseText(code)).Name.ToString();
        }

        public ViewModelDefinition? Parse(string code)
        {
            var tree = CSharpSyntaxTree.ParseText(code);
            var ns = GetNamespaceDeclaration(tree);
            var namespaceChildNodes = ns.ChildNodes();
            var classes = namespaceChildNodes.OfType<ClassDeclarationSyntax>().ToArray();

            var viewModelClass = classes.SingleOrDefault(c => c.BaseList?.Types
                .Any(baseType => baseType.Type is SimpleNameSyntax nameSyntax && nameSyntax.Identifier.Text == typeof(ViewModel).Name) ?? false);

            if (viewModelClass == null)
                return null;

            var enums = namespaceChildNodes.OfType<EnumDeclarationSyntax>().Select(e => new EnumDefinition { Name = e.Identifier.Text, Members = e.Members.Select(m => m.Identifier.Text).ToArray() }).ToDictionary(e => e.Name);
            var complexTypeClasses = classes.Where(c => !(c.BaseList?.Types.Any(
                baseType => baseType.Type is SimpleNameSyntax nameSyntax && (nameSyntax.Identifier.Text == typeof(ViewModel).Name || nameSyntax.Identifier.Text == typeof(FormOperationContainer).Name)) ?? false)).ToArray();
            var complexTypes = complexTypeClasses
                .Select(c => new ComplexTypeDefinition
                {
                    Name = c.Identifier.Text,
                    DisplayAttribute = GetDisplayAttribute(c.AttributeLists)
                })
                .ToDictionary(ct => ct.Name);
            var formOperationsClass = classes.SingleOrDefault(c => c.BaseList?.Types
                .Any(baseType => baseType.Type is SimpleNameSyntax nameSyntax && nameSyntax.Identifier.Text == typeof(FormOperationContainer).Name) ?? false);
            foreach (var complexTypeClass in complexTypeClasses)
            {
                complexTypes[complexTypeClass.Identifier.Text].SetProperties(CreatePropertyDefinitions(complexTypeClass.ChildNodes().OfType<PropertyDeclarationSyntax>()));
            }

            return new ViewModelDefinition
            {
                Name = viewModelClass.Identifier.Text,
                DisplayAttribute = GetDisplayAttribute(viewModelClass.AttributeLists),
                Operations = formOperationsClass != null ? new ComplexTypeDefinition { Name = formOperationsClass.Identifier.Text, Properties = CreatePropertyDefinitions(formOperationsClass.ChildNodes().OfType<PropertyDeclarationSyntax>()) } : null,
                Properties = CreatePropertyDefinitions(viewModelClass.ChildNodes().OfType<PropertyDeclarationSyntax>())
            };

            DisplayAttributeDefinition? GetDisplayAttribute(SyntaxList<AttributeListSyntax> attributeLists)
            {
                var displayAttribute = attributeLists.SelectMany(attrList => attrList.Attributes)
                    .SingleOrDefault(attr => attr.Name is SimpleNameSyntax simpleNameSyntax && simpleNameSyntax.Identifier.Text == nameof(DisplayAttribute).Replace(nameof(Attribute), string.Empty));
                return displayAttribute?.ArgumentList != null ? new DisplayAttributeDefinition { Name = GetArgument("Name")?.Expression.ToString(), ResourceTypeName = GetArgument("ResourceType")?.Expression.ToString() } : displayAttribute != null ? new() : null;

                AttributeArgumentSyntax? GetArgument(string argumentName) => displayAttribute.ArgumentList.Arguments.FirstOrDefault(arg => arg.NameEquals?.ChildNodes().OfType<IdentifierNameSyntax>().Single().Identifier.Text == argumentName);
            }

            ViewModelPropertyDefinition[] CreatePropertyDefinitions(IEnumerable<PropertyDeclarationSyntax> properties)
                => properties.Select(prop => new { Property = prop, DisplayAttribute = GetDisplayAttribute(prop.AttributeLists) })
                .Where(p => p.DisplayAttribute != null)
                .Select(p =>
                {
                    var shape = GetTypeShape(p.Property.Type);
                    return new ViewModelPropertyDefinition
                    {
                        Attributes = GetAttributes(p.Property.AttributeLists),
                        DisplayAttribute = p.DisplayAttribute!,
                        Name = p.Property.Identifier.Text,
                        Type = CreateType(shape.ElementType),
                        IsNullable = shape.IsNullable,
                        IsCollection = shape.IsCollection,
                        IsCollectionElementNullable = shape.IsElementNullable,
                        CanWrite = p.Property.AccessorList?.Accessors.Any(a => a.IsKind(SyntaxKind.SetAccessorDeclaration) || a.IsKind(SyntaxKind.InitAccessorDeclaration)) == true
                    };
                })
                .ToArray();

            Attribute[] GetAttributes(SyntaxList<AttributeListSyntax> attributeLists)
            {
                return attributeLists.SelectMany(attrList => attrList.Attributes).Select(TryMap).Where(attr => attr != null).Select(attr => attr!).ToArray();

                Attribute? TryMap(AttributeSyntax attributeSyntax)
                {
                    var attributeName = attributeSyntax.Name is SimpleNameSyntax simpleNameSyntax ? $"{simpleNameSyntax.Identifier.Text}{nameof(Attribute)}" : null;
                    if (attributeName == null || attributeName == nameof(DisplayAttribute))
                        return null;

                    if (attributeName == nameof(TextTypeAttribute) && TryGetParameter<TextType>() is { } textType)
                    {
                        return new TextTypeAttribute(textType);
                    }
                    if (attributeName == nameof(SelectTypeAttribute) && TryGetParameter<SelectType>() is { } selectType)
                    {
                        return new SelectTypeAttribute(selectType, TryGetParameter<Orientation>() ?? default);
                    }
                    if (attributeName == nameof(MultiSelectTypeAttribute) && TryGetParameter<MultiSelectType>() is { } multiSelectType)
                    {
                        return new MultiSelectTypeAttribute(multiSelectType, TryGetParameter<Orientation>() ?? default);
                    }
                    if (attributeName == nameof(ConfirmationMessageAttribute) && GetArgument("ResourceType") is { } resourceTypeArgument && GetArgument("Message") is { } messageArgument)
                    {
                        return new ConfirmationMessageAttributeDescriptor { ResourceTypeName = resourceTypeArgument.Expression.ToString(), Message = messageArgument.Expression.ToString() };
                    }

                    return null;

                    TEnum? TryGetParameter<TEnum>() where TEnum : struct, Enum => attributeSyntax.ArgumentList?.Arguments.Select(arg => arg.Expression).OfType<MemberAccessExpressionSyntax>()
                        .Select(memberAccessExpressionSyntax => Enum.TryParse<TEnum>(memberAccessExpressionSyntax.Name.Identifier.Text, out var enumMember) ? enumMember : (TEnum?)null)
                        .Where(e => e != null).SingleOrDefault();

                    AttributeArgumentSyntax? GetArgument(string argumentName) => attributeSyntax.ArgumentList?.Arguments.FirstOrDefault(arg => arg.NameEquals?.ChildNodes().OfType<IdentifierNameSyntax>().Single().Identifier.Text == argumentName);
                }
            }

            TypeDefinition CreateType(TypeSyntax typeSyntax)
            {
                var builtInType = IsNullable(typeSyntax, out var elementType)
                    ? Type.GetType(elementType.ToString()) ?? Type.GetType("System." + elementType.ToString()) ?? GetBuiltInType(elementType.ToString())
                    : Type.GetType(typeSyntax.ToString()) ?? Type.GetType("System." + typeSyntax.ToString()) ?? GetBuiltInType(typeSyntax.ToString());

                if (builtInType != null)
                    return new BuiltInTypeDefinition { Name = typeSyntax.ToString(), Type = builtInType, UIDataType = UIDataTypeHelper.GetUIDataTypeOrNull(builtInType, _ => null) };

                if (enums.TryGetValue(IsNullable(typeSyntax, out var enumElementType) ? TryGetNameFromQualifiedNameSyntax(enumElementType).ToString() : TryGetNameFromQualifiedNameSyntax(typeSyntax).ToString(), out var e))
                    return new EnumTypeDefinition { EnumDefinition = e, Name = typeSyntax.ToString() };

                if (complexTypes.TryGetValue(TryGetNameFromQualifiedNameSyntax(typeSyntax), out var complexType))
                    return complexType;

                if (TryGetNameFromQualifiedNameSyntax(IsNullable(typeSyntax, out var saveOperationType) ? saveOperationType : typeSyntax) == nameof(SaveFormOperation))
                    return new OperationTypeDefinition { Name = nameof(SaveFormOperation) };
                if (TryGetNameFromQualifiedNameSyntax(IsNullable(typeSyntax, out var cancelOperationType) ? cancelOperationType : typeSyntax) == nameof(CancelFormOperation))
                    return new OperationTypeDefinition { Name = nameof(CancelFormOperation) };

                throw new InvalidOperationException("Invalid type");
            }

            static TypeShape GetTypeShape(TypeSyntax source)
            {
                var isNullable = IsNullable(source, out var nullableSource);
                var type = isNullable ? nullableSource! : source;
                var generic = type switch
                {
                    GenericNameSyntax direct => direct,
                    QualifiedNameSyntax qualified => qualified.Right as GenericNameSyntax,
                    AliasQualifiedNameSyntax alias => alias.Name as GenericNameSyntax,
                    _ => null
                };
                if (generic != null && generic.Identifier.ValueText == nameof(List<object>) && generic.TypeArgumentList.Arguments.Count == 1)
                {
                    var element = generic.TypeArgumentList.Arguments[0];
                    var elementNullable = IsNullable(element, out var nullableElement);
                    return new(elementNullable ? nullableElement! : element, true, isNullable, elementNullable);
                }

                return new(type, false, isNullable, false);
            }

            static bool IsNullable(TypeSyntax typeSyntax, [NotNullWhen(true)] out TypeSyntax? elementType)
            {
                if (typeSyntax is NullableTypeSyntax nullableTypeSyntax)
                {
                    elementType = nullableTypeSyntax.ElementType;
                    return true;
                }

                if (typeSyntax is GenericNameSyntax genericNameSyntax && genericNameSyntax.Identifier.Text.Contains("Nullable"))
                {
                    elementType = genericNameSyntax.TypeArgumentList.Arguments.Single();
                    return true;
                }

                if (typeSyntax is QualifiedNameSyntax qualifiedNameSyntax && qualifiedNameSyntax.ChildNodes().OfType<GenericNameSyntax>().SingleOrDefault() is var qualifiedGenericNameSyntax && qualifiedGenericNameSyntax != null)
                    return IsNullable(qualifiedGenericNameSyntax, out elementType);

                elementType = null;
                return false;
            }

            static string TryGetNameFromQualifiedNameSyntax(TypeSyntax typeSyntax) => typeSyntax switch
            {
                QualifiedNameSyntax qualifiedNameSyntax => qualifiedNameSyntax.Right.Identifier.Text,
                AliasQualifiedNameSyntax aliasQualifiedNameSyntax => aliasQualifiedNameSyntax.Name.Identifier.Text,
                IdentifierNameSyntax identifierNameSyntax => identifierNameSyntax.Identifier.Text,
                GenericNameSyntax genericNameSyntax => genericNameSyntax.Identifier.Text,
                PredefinedTypeSyntax predefinedTypeSyntax => predefinedTypeSyntax.Keyword.Text,
                _ => typeSyntax.ToString()
            };

            static Type? GetBuiltInType(string typeName) => typeName switch
            {
                "bool" => typeof(bool),
                "string" => typeof(string),
                "byte" => typeof(byte),
                "ushort" => typeof(ushort),
                "uint" => typeof(uint),
                "ulong" => typeof(ulong),
                "sbyte" => typeof(sbyte),
                "short" => typeof(short),
                "int" => typeof(int),
                "long" => typeof(long),
                "decimal" => typeof(decimal),
                "float" => typeof(float),
                "double" => typeof(double),
                "char" => typeof(char),
                _ => null
            };
        }

        private static BaseNamespaceDeclarationSyntax GetNamespaceDeclaration(SyntaxTree tree)
        {
            return tree.GetRoot().ChildNodes().OfType<BaseNamespaceDeclarationSyntax>().Single();
        }

        private readonly record struct TypeShape(TypeSyntax ElementType, bool IsCollection, bool IsNullable, bool IsElementNullable);
    }
}
