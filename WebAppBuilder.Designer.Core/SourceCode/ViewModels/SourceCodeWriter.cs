using System.Text.RegularExpressions;
using System.Xml;

namespace WebAppBuilder.Designer.Core.SourceCode.ViewModels
{
    public interface ISourceCodeWriter
    {
        void SaveViewModel(StreamWriter viewModelWriter, string viewModelNamespace, bool hasImplicitUsings, ViewModelDescriptor viewModelDescriptor, XmlDocument resourcesXml, string resourceTypeName);
    }

    public class SourceCodeWriter : ISourceCodeWriter
    {
        public void SaveViewModel(StreamWriter viewModelWriter, string viewModelNamespace, bool hasImplicitUsings, ViewModelDescriptor viewModelDescriptor, XmlDocument resourcesXml, string resourceTypeName)
        {
            var viewModelName = viewModelDescriptor.Name.EndsWith("ViewModel") ? viewModelDescriptor.Name[0..(viewModelDescriptor.Name.Length - "ViewModel".Length)] : viewModelDescriptor.Name;

            if (!hasImplicitUsings)
                viewModelWriter.WriteLine("using System;");
            viewModelWriter.WriteLine("using WebAppBuilder.ComponentModel;");
            viewModelWriter.WriteLine("using WebAppBuilder.ComponentModel.Annotations;");
            viewModelWriter.WriteLine();
            viewModelWriter.WriteLine($"namespace {viewModelNamespace};");
            viewModelWriter.WriteLine();

            if (!string.IsNullOrWhiteSpace(viewModelDescriptor.Title))
            {
                var titleResourceName = $"{viewModelName}_Title";
                CreateOrUpdateResource(titleResourceName, viewModelDescriptor.Title);
                viewModelWriter.WriteLine($"[Display(ResourceType = typeof({resourceTypeName}), Name = nameof({resourceTypeName}.{titleResourceName}))]");
            }

            var enums = new Dictionary<string, string>();
            GetEnums(viewModelDescriptor.Fields, ref enums);

            viewModelWriter.WriteLine($"public class {viewModelDescriptor.Name} : ViewModel{(viewModelDescriptor.Operations.Any() ? $"<{viewModelName}Operations>" : "")}");
            viewModelWriter.WriteLine("{");
            WriteProperties(viewModelWriter, viewModelDescriptor.Fields, enums);
            viewModelWriter.WriteLine("}");

            WriteEnumsAndComplexTypes(viewModelWriter, viewModelDescriptor.Fields, enums);

            if (viewModelDescriptor.Operations.Any())
            {
                viewModelWriter.WriteLine();
                WriteOperations(viewModelWriter, $"{viewModelName}Operations", viewModelDescriptor.Operations);
            }

            void CreateOrUpdateResource(string name, string value)
            {
                var resourceValue = resourcesXml.DocumentElement?.SelectSingleNode($"./data[@name='{name}']/value");
                if (resourceValue == null)
                {
                    var dataElement = resourcesXml.CreateElement("data");
                    dataElement.SetAttribute("name", name);
                    dataElement.SetAttribute("xml:space", "preserve");
                    resourceValue = resourcesXml.CreateElement("value");
                    resourceValue.InnerText = value;
                    dataElement.AppendChild(resourceValue);

                    resourcesXml.DocumentElement!.AppendChild(dataElement);
                }
                else if (!string.Equals(resourceValue.InnerText, value, StringComparison.InvariantCulture))
                {
                    resourceValue.InnerText = value;
                }
            }

            void GetEnums(FieldDescriptor[] fields, ref Dictionary<string, string> enums)
            {
                foreach (var field in fields)
                {
                    if (field.Properties.Options?.Any() ?? false)
                    {
                        var optionsString = string.Join(",", field.Properties.Options);
                        if (!enums.ContainsKey(optionsString))
                            enums.Add(optionsString, field.Name);
                    }
                    else if (field.Type.ComplexType != null)
                    {
                        GetEnums(field.Type.ComplexType.Fields, ref enums);
                    }
                }
            }

            void WriteProperties(StreamWriter sw, FieldDescriptor[] fields, Dictionary<string, string> enums)
            {
                var isFirst = true;
                foreach (var field in fields)
                {
                    if (isFirst)
                        isFirst = false;
                    else
                        sw.WriteLine();
                    if (!string.IsNullOrWhiteSpace(field.DefaultLabel))
                    {
                        var fieldResourceName = $"{viewModelName}_{field.Name}";
                        CreateOrUpdateResource(fieldResourceName, field.DefaultLabel);
                        sw.WriteLine($"    [Display(ResourceType = typeof({resourceTypeName}), Name = nameof({resourceTypeName}.{fieldResourceName}))]");
                    }
                    else
                    {
                        sw.WriteLine("    [Display]");
                    }

                    if (field.Type.ControlType == ControlType.TextArea)
                        sw.WriteLine("    [TextType(TextType.MultiLine)]");
                    else if (field.Type.ControlType == ControlType.Password)
                        sw.WriteLine("    [TextType(TextType.Password)]");
                    else if (field.Type.ControlType == ControlType.RadioButtons)
                        sw.WriteLine("    [SelectType(SelectType.RadioButtons)]");

                    sw.WriteLine($"    public {GetCSharpTypeName(field, enums)} {field.Name} {{ get; set; }}{(field.Type.ComplexType != null ? " = new();" : "")}");
                }

                static string GetCSharpTypeName(FieldDescriptor field, Dictionary<string, string> enums)
                {
                    if (field.Type.ComplexType != null)
                        return field.Type.ComplexType.Name;

                    return field.Type.ControlType switch
                    {
                        ControlType.CheckBox => "bool?",
                        ControlType.TextArea => "string?",
                        ControlType.TextBox => "string?",
                        ControlType.Password => "string?",
                        ControlType.NumericTextBox => GetNumberType(),
                        ControlType.Date => "DateOnly?",
                        ControlType.DateTime => field.Properties.DateTimeType == DateTimeType.Local ? "DateTime?" : "DateTimeOffset?",
                        ControlType.Time => "TimeOnly?",
                        ControlType.Duration => "TimeSpan?",
                        ControlType.DropDownList => GetEnumTypeName(),
                        ControlType.RadioButtons => GetEnumTypeName(),
                        _ => throw new ArgumentOutOfRangeException(),
                    };

                    string GetNumberType() => field.Properties.NumberType switch
                    {
                        NumberType.Float => "float?",
                        NumberType.Double => "double?",
                        NumberType.Decimal => "decimal?",
                        NumberType.SByte => "sbyte?",
                        NumberType.Short => "short?",
                        NumberType.Int => "int?",
                        NumberType.Long => "long?",
                        NumberType.Byte => "byte?",
                        NumberType.UShort => "ushort?",
                        NumberType.UInt => "uint?",
                        NumberType.ULong => "ulong?",
                        _ => "int?"
                    };

                    string GetEnumTypeName() => $"{((field.Properties.Options?.Any() ?? false) ? enums[string.Join(",", field.Properties.Options)] : field.Name)}?";
                }
            }

            void WriteEnumsAndComplexTypes(StreamWriter sw, FieldDescriptor[] fields, Dictionary<string, string> enums, HashSet<string>? enumsWritten = null)
            {
                enumsWritten ??= new();

                foreach (var field in fields)
                {
                    if ((field.Properties.Options?.Any() ?? false) && enums[string.Join(",", field.Properties.Options)] is { } enumTypeName && !enumsWritten.Contains(enumTypeName))
                    {
                        enumsWritten.Add(enumTypeName);
                        sw.WriteLine();
                        sw.WriteLine($"public enum {enumTypeName}");
                        sw.WriteLine("{");

                        var isFirst = true;
                        for (var i = 0; i < field.Properties.Options.Length; i++)
                        {
                            if (isFirst)
                                isFirst = false;
                            else
                                sw.WriteLine();
                            var enumMemberResourceName = $"{enumTypeName}_{field.Properties.Options[i]}";
                            CreateOrUpdateResource(enumMemberResourceName, new string(CreateTextForEnum(field.Properties.Options[i]).ToArray()));
                            sw.WriteLine($"    [Display(ResourceType = typeof({resourceTypeName}), Name = nameof({resourceTypeName}.{enumMemberResourceName}))]");
                            sw.Write($"    {field.Properties.Options[i]}");
                            if (i < field.Properties.Options.Length - 1)
                                sw.WriteLine(",");
                            else
                                sw.WriteLine();

                            IEnumerable<char> CreateTextForEnum(string enumText)
                            {
                                yield return enumText[0];
                                foreach (var ch in enumText.Skip(1))
                                {
                                    if (ch.ToString() == ch.ToString().ToLowerInvariant())
                                    {
                                        yield return ch;
                                    }
                                    else
                                    {
                                        yield return ' ';
                                        yield return ch.ToString().ToLowerInvariant()[0];
                                    }
                                }
                            }
                        }
                        sw.WriteLine("}");
                    }
                    else if (field.Type.ComplexType != null)
                    {
                        sw.WriteLine();
                        sw.WriteLine($"public class {field.Type.ComplexType.Name}");
                        sw.WriteLine("{");
                        WriteProperties(sw, field.Type.ComplexType.Fields, enums);
                        sw.WriteLine("}");

                        WriteEnumsAndComplexTypes(sw, field.Type.ComplexType.Fields, enums);
                    }
                }
            }

            void WriteOperations(StreamWriter sw, string operationsClassName, FormOperationDescriptor[] operations)
            {
                sw.WriteLine($"public class {operationsClassName} : FormOperationContainer");
                sw.WriteLine("{");
                var isFirst = true;
                foreach (var operation in operations)
                {
                    if (isFirst)
                        isFirst = false;
                    else
                        sw.WriteLine();
                    var operationName = operation.Operation == Operation.Custom ? operation.Name! : operation.Operation.ToString();
                    if (!string.IsNullOrWhiteSpace(operation.DefaultLabel))
                    {
                        var operationResourceName = $"{operationsClassName}_{operationName}";
                        CreateOrUpdateResource(operationResourceName, operation.DefaultLabel);
                        sw.WriteLine($"    [Display(ResourceType = typeof({resourceTypeName}), Name = nameof({resourceTypeName}.{operationResourceName}))]");
                    }
                    if (!string.IsNullOrWhiteSpace(operation.ConfirmationMessage))
                    {
                        var confirmationResourceName = $"{operationsClassName}_{operationName}Confirmation";
                        CreateOrUpdateResource(confirmationResourceName, operation.ConfirmationMessage);
                        sw.WriteLine($"    [ConfirmationMessage(ResourceType = typeof({resourceTypeName}), Message = nameof({resourceTypeName}.{confirmationResourceName}))]");
                    }
                    sw.WriteLine($"    public {operationName}FormOperation? {operation.Name} {{ get; }}");
                }
                sw.WriteLine("}");

                foreach (var operation in operations.Where(o => o.Operation == Operation.Custom))
                {
                    sw.WriteLine();
                    sw.WriteLine($"public class {operation.Name}FormOperation : FormOperation {{ }}");
                }
            }
        }
    }
}
