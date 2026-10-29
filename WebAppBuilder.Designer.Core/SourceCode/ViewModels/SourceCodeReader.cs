using System.Xml;
using WebAppBuilder.ComponentModel;
using WebAppBuilder.ComponentModel.Annotations;
using WebAppBuilder.Designer.CSharp.Domain;
using WebAppBuilder.Designer.CSharp.Parsing;

namespace WebAppBuilder.Designer.Core.SourceCode.ViewModels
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
                Fields = viewModel?.Properties.Select(property => MapField(property, new HashSet<string>(StringComparer.Ordinal))).ToArray() ?? [],
                Operations = viewModel?.Operations?.Properties.Select(MapOperation).ToArray() ?? []
            };

            FieldDescriptor MapField(ViewModelPropertyDefinition property, HashSet<string> stack)
            {
                return new()
                {
                    Name = property.Name,
                    DefaultLabel = GetDefaultLabel(property.DisplayAttribute),
                    Type = MapType(property, stack),
                    Properties = new()
                    {
                        DateTimeType = property.Type is BuiltInTypeDefinition builtInType ? builtInType.FullName == typeof(DateTime).FullName ? DateTimeType.Local : builtInType.FullName == typeof(DateTimeOffset).FullName ? DateTimeType.TimeZoneDependent : null : null,
                        NumberType = property.Type is BuiltInTypeDefinition builtInType1 ? TryMapNumberType(builtInType1) : null,
                        Options = property.Type is EnumTypeDefinition enumTypeDefinition ? enumTypeDefinition.EnumDefinition.Members : null
                    }
                };
            }

            FieldType MapType(ViewModelPropertyDefinition property, HashSet<string> stack)
            {
                return property.Type switch
                {
                    BuiltInTypeDefinition builtInType => new FieldType { ControlType = builtInType.UIDataType.HasValue ? Map(builtInType.UIDataType.Value, property.Attributes) : null },
                    EnumTypeDefinition => new FieldType
                    {
                        ControlType = property.Attributes.OfType<SelectTypeAttribute>().SingleOrDefault() is { } selectTypeAttribute ? selectTypeAttribute.SelectType switch
                        {
                            SelectType.RadioButtons => ControlType.RadioButtons,
                            _ => ControlType.DropDownList
                        } : ControlType.DropDownList
                    },
                    ComplexTypeDefinition complexType => MapComplex(complexType, stack),
                    _ => new FieldType()
                };
            }

            FieldType MapComplex(ComplexTypeDefinition complexType, HashSet<string> stack)
            {
                var typeName = complexType.Name;
                if (stack.Contains(typeName)) return new FieldType();
                var nested = new HashSet<string>(stack, StringComparer.Ordinal) { typeName };
                return new FieldType
                {
                    ComplexType = new ComplexModelDescriptor
                    {
                        Name = complexType.Name,
                        Fields = complexType.Properties.Select(property => MapField(property, nested)).ToArray()
                    }
                };
            }

            NumberType? TryMapNumberType(BuiltInTypeDefinition builtInType)
            {
                if (builtInType.FullName == typeof(byte).FullName)
                    return NumberType.Byte;
                if (builtInType.FullName == typeof(ushort).FullName)
                    return NumberType.UShort;
                if (builtInType.FullName == typeof(uint).FullName)
                    return NumberType.UInt;
                if (builtInType.FullName == typeof(ulong).FullName)
                    return NumberType.ULong;

                if (builtInType.FullName == typeof(sbyte).FullName)
                    return NumberType.SByte;
                if (builtInType.FullName == typeof(short).FullName)
                    return NumberType.Short;
                if (builtInType.FullName == typeof(int).FullName)
                    return NumberType.Int;
                if (builtInType.FullName == typeof(long).FullName)
                    return NumberType.Long;

                if (builtInType.FullName == typeof(decimal).FullName)
                    return NumberType.Decimal;
                if (builtInType.FullName == typeof(float).FullName)
                    return NumberType.Float;
                if (builtInType.FullName == typeof(double).FullName)
                    return NumberType.Double;

                return builtInType.UIDataType switch
                {
                    UIDataType.Float => NumberType.Float,
                    UIDataType.Int => NumberType.Int,
                    UIDataType.UInt => NumberType.UInt,
                    _ => null
                };
            }

            ControlType? Map(UIDataType uiDataType, Attribute[] attributes) => uiDataType switch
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
                UIDataType.File => null,
                _ => throw new ArgumentOutOfRangeException(nameof(uiDataType))
            };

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
