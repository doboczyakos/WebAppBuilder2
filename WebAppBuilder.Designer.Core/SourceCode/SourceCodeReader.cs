using System.Xml;
using WebAppBuilder.ComponentModel;
using WebAppBuilder.ComponentModel.Annotations;
using WebAppBuilder.Designer.CSharp.Domain;
using WebAppBuilder.Designer.CSharp.Parsing;

namespace WebAppBuilder.Designer.Core.SourceCode
{
    public interface ISourceCodeReader
    {
        ViewModelDescriptor ReadViewModel(int projectId, string name, string code, Dictionary<string, XmlDocument> resources);
    }

    public class SourceCodeReader : ISourceCodeReader
    {
        public ViewModelDescriptor ReadViewModel(int projectId, string name, string code, Dictionary<string, XmlDocument> resources)
        {
            var viewModel = new ViewModelParser().Parse(code);

            return new ViewModelDescriptor
            {
                ProjectId = projectId,
                Name = name,
                Title = GetDefaultLabel(viewModel?.DisplayAttribute),
                Fields = viewModel?.Properties.Select(MapField).ToArray() ?? [],
                Operations = viewModel?.Operations?.Properties.Select(MapOperation).ToArray() ?? []
            };

            FieldDescriptor MapField(ViewModelPropertyDefinition property)
            {
                return new()
                {
                    Name = property.Name,
                    DefaultLabel = GetDefaultLabel(property.DisplayAttribute),
                    Type = MapType(property.Type, property.Attributes),
                    Properties = new()
                    {
                        DateTimeType = property.Type is BuiltInTypeDefinition builtInType ? builtInType.Type == typeof(DateTime) ? DateTimeType.Local : builtInType.Type == typeof(DateTimeOffset) ? DateTimeType.TimeZoneDependent : null : null,
                        NumberType = property.Type is BuiltInTypeDefinition builtInType1 ? TryMapNumberType(builtInType1) : null,
                        Options = property.Type is EnumTypeDefinition enumTypeDefinition ? enumTypeDefinition.EnumDefinition.Members : null
                    }
                };

                FieldType MapType(TypeDefinition propertyType, Attribute[] attributes) => propertyType switch
                {
                    BuiltInTypeDefinition builtInType => new FieldType { ControlType = Map(builtInType.UIDataType, attributes) },
                    EnumTypeDefinition enumType => new FieldType
                    {
                        ControlType = attributes.OfType<SelectTypeAttribute>().SingleOrDefault() is { } selectTypeAttribute ? selectTypeAttribute.SelectType switch
                        {
                            SelectType.RadioButtons => ControlType.RadioButtons,
                            _ => ControlType.DropDownList
                        } : ControlType.DropDownList
                    },
                    ComplexTypeDefinition complexType => new FieldType { ComplexType = new() { Name = complexType.Name, Fields = complexType.Properties.Select(MapField).ToArray() } },
                    _ => throw new ArgumentOutOfRangeException(nameof(propertyType), propertyType.GetType().Name, null)
                };

                NumberType? TryMapNumberType(BuiltInTypeDefinition builtInType)
                {
                    if (builtInType.Type == typeof(byte))
                        return NumberType.Byte;
                    if (builtInType.Type == typeof(ushort))
                        return NumberType.UShort;
                    if (builtInType.Type == typeof(uint))
                        return NumberType.UInt;
                    if (builtInType.Type == typeof(ulong))
                        return NumberType.ULong;

                    if (builtInType.Type == typeof(sbyte))
                        return NumberType.SByte;
                    if (builtInType.Type == typeof(short))
                        return NumberType.Short;
                    if (builtInType.Type == typeof(int))
                        return NumberType.Int;
                    if (builtInType.Type == typeof(long))
                        return NumberType.Long;

                    if (builtInType.Type == typeof(decimal))
                        return NumberType.Decimal;
                    if (builtInType.Type == typeof(float))
                        return NumberType.Float;
                    if (builtInType.Type == typeof(double))
                        return NumberType.Double;

                    return builtInType.UIDataType switch
                    {
                        UIDataType.Float => NumberType.Float,
                        UIDataType.Int => NumberType.Int,
                        UIDataType.UInt => NumberType.UInt,
                        _ => null
                    };
                }

                ControlType Map(UIDataType uiDataType, Attribute[] attributes) => uiDataType switch
                {
                    UIDataType.Bool => ControlType.CheckBox,
                    UIDataType.Date => ControlType.Date,
                    UIDataType.DateTime => ControlType.DateTime,
                    UIDataType.Time => ControlType.Time,
                    UIDataType.Duration => ControlType.Duration,
                    UIDataType.Float => ControlType.NumericTextBox,
                    UIDataType.Int => ControlType.NumericTextBox,
                    UIDataType.String => attributes.OfType<TextTypeAttribute>().SingleOrDefault() is { } textTypeAttribute ? textTypeAttribute.TextType switch
                    {
                        TextType.MultiLine => ControlType.TextArea,
                        TextType.Password => ControlType.Password,
                        _ => ControlType.TextBox
                    } : ControlType.TextBox,
                    UIDataType.UInt => ControlType.NumericTextBox,
                    UIDataType.File => throw new NotImplementedException(),
                    _ => throw new ArgumentOutOfRangeException(nameof(uiDataType))
                };
            }

            FormOperationDescriptor MapOperation(ViewModelPropertyDefinition operation)
            {
                return new()
                {
                    Name = operation.Name,
                    Operation = operation.Type.Name switch
                    {
                        nameof(SaveFormOperation) => Operation.Save,
                        nameof(CancelFormOperation) => Operation.Cancel,
                        _ => Operation.Custom
                    },
                    DefaultLabel = GetDefaultLabel(operation.DisplayAttribute),
                    ConfirmationMessage = GetConfirmationMessage(operation.Attributes.OfType<ConfirmationMessageAttributeDescriptor>().SingleOrDefault())
                };
            }

            string? GetDefaultLabel(DisplayAttributeDefinition? displayAttributeDefinition)
            {
                if (displayAttributeDefinition?.ResourceTypeName?.StartsWith("typeof") ?? false)
                {
                    return GetResourceDefaultValue(displayAttributeDefinition.ResourceTypeName, displayAttributeDefinition.Name);
                }

                return null;
            }

            string? GetConfirmationMessage(ConfirmationMessageAttributeDescriptor? confirmationMessageAttribute)
            {
                if (confirmationMessageAttribute?.ResourceTypeName.StartsWith("typeof") ?? false)
                {
                    return GetResourceDefaultValue(confirmationMessageAttribute.ResourceTypeName, confirmationMessageAttribute.Message);
                }

                return null;
            }

            string? GetResourceDefaultValue(string resrouceTypeName, string? resourceName)
            {
                var resourceTypeName = resrouceTypeName["typeof".Length..].Trim().TrimStart('(').TrimEnd(')');
                if (resources.TryGetValue(resourceTypeName, out var resourcesXml))
                {
                    if (resourceName?.StartsWith("nameof") ?? false)
                    {
                        resourceName = resourceName["nameof".Length..].Trim().TrimStart('(').TrimEnd(')');
                        if (resourceName.StartsWith(resourceTypeName))
                            resourceName = resourceName[resourceTypeName.Length..].Trim().TrimStart('.');
                    }
                    if (!string.IsNullOrWhiteSpace(resourceName))
                    {
                        return resourcesXml.DocumentElement?.SelectSingleNode($"./data[@name='{resourceName}']/value")?.InnerText;
                    }
                }

                return null;
            }
        }
    }
}
