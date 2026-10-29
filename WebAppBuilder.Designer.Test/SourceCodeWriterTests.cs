using System.Text;
using FluentAssertions;
using WebAppBuilder.Designer.Core.SourceCode.ViewModels;

namespace WebAppBuilder.Designer.Test
{
    [TestFixture]
    public class SourceCodeWriterTests
    {
        [Test]
        public void GivenAViewModelWithDifferentTypeFields_WhenReadAndWrite_ThenCodeShouldBeEqualToOriginal()
        {
            var sourceCodeReader = new SourceCodeReader();

            var viewModelCode = SourceCodeHelpers.ReadViewModelFile("ViewModelWithSimpleFields.cs");
            var resources = SourceCodeHelpers.GetResources();
            var viewModel = sourceCodeReader.ReadViewModel(1, "ViewModelWithSimpleFields", viewModelCode, resources);

            var sourceCodeWriter = new SourceCodeWriter();

            byte[] viewModelFileContent;
            using (var ms = new MemoryStream())
            {
                using (var sw = new StreamWriter(ms))
                {
                    sourceCodeWriter.SaveViewModel(sw, "WebAppBuilder.Designer.Test.TestData", true, viewModel, resources.Values.First(), resources.Keys.First());
                }
                viewModelFileContent = ms.ToArray();
            }

            using (var ms = new MemoryStream(viewModelFileContent))
            using (var sr = new StreamReader(ms))
            {
                var savedViewModelCode = sr.ReadToEnd();
                savedViewModelCode.TrimEnd('\n', '\r').Should().Be(TransformToFileScopedNamespace(viewModelCode).TrimEnd('\n', '\r'));
            }
        }

        [Test]
        public void GivenAViewModelWithComplexFieldInFileScopedNamespace_WhenReadAndWrite_ThenCodeShouldBeEqualToOriginal()
        {
            var sourceCodeReader = new SourceCodeReader();

            var viewModelCode = SourceCodeHelpers.ReadViewModelFile("ViewModelWithComplexField.cs");
            var resources = SourceCodeHelpers.GetResources();
            var viewModel = sourceCodeReader.ReadViewModel(1, "ViewModelWithComplexField", viewModelCode, resources);

            var sourceCodeWriter = new SourceCodeWriter();

            byte[] viewModelFileContent;
            using (var ms = new MemoryStream())
            {
                using (var sw = new StreamWriter(ms))
                {
                    sourceCodeWriter.SaveViewModel(sw, "WebAppBuilder.Designer.Test.TestData", true, viewModel, resources.Values.First(), resources.Keys.First());
                }
                viewModelFileContent = ms.ToArray();
            }

            using (var ms = new MemoryStream(viewModelFileContent))
            using (var sr = new StreamReader(ms))
            {
                var savedViewModelCode = sr.ReadToEnd();
                savedViewModelCode.TrimEnd('\n', '\r').Should().Be(viewModelCode.TrimEnd('\n', '\r'));
            }
        }

        [Test]
        public void GivenAViewModelWithOperations_WhenReadAndWrite_ThenCodeShouldBeEqualToOriginal()
        {
            var sourceCodeReader = new SourceCodeReader();

            var viewModelCode = SourceCodeHelpers.ReadViewModelFile("ViewModelWithOperations.cs");
            var resources = SourceCodeHelpers.GetResources();
            var viewModel = sourceCodeReader.ReadViewModel(1, "ViewModelWithOperations", viewModelCode, resources);

            var sourceCodeWriter = new SourceCodeWriter();

            byte[] viewModelFileContent;
            using (var ms = new MemoryStream())
            {
                using (var sw = new StreamWriter(ms))
                {
                    sourceCodeWriter.SaveViewModel(sw, "WebAppBuilder.Designer.Test.TestData", true, viewModel, resources.Values.First(), resources.Keys.First());
                }
                viewModelFileContent = ms.ToArray();
            }

            using (var ms = new MemoryStream(viewModelFileContent))
            using (var sr = new StreamReader(ms))
            {
                var savedViewModelCode = sr.ReadToEnd();
                savedViewModelCode.TrimEnd('\n', '\r').Should().Be(TransformToFileScopedNamespace(viewModelCode).TrimEnd('\n', '\r'));
            }
        }

        private string TransformToFileScopedNamespace(string code)
        {
            var sbOriginalViewModelTransformedToFileScopedNamespace = new StringBuilder();
            var isAfterNamespaceDeclaration = false;
            foreach (var line in code.Split(Environment.NewLine))
            {
                if (line.StartsWith("namespace"))
                {
                    isAfterNamespaceDeclaration = true;
                    sbOriginalViewModelTransformedToFileScopedNamespace.Append(line);
                    sbOriginalViewModelTransformedToFileScopedNamespace.AppendLine(";");
                    sbOriginalViewModelTransformedToFileScopedNamespace.AppendLine();
                }
                else if (!isAfterNamespaceDeclaration)
                {
                    sbOriginalViewModelTransformedToFileScopedNamespace.AppendLine(line);
                }
                else if (line != "{" && line != "}")
                {
                    if (line.Length > 0)
                        sbOriginalViewModelTransformedToFileScopedNamespace.AppendLine(line.Length > 4 ? line.Substring(4) : line);
                    else
                        sbOriginalViewModelTransformedToFileScopedNamespace.AppendLine();
                }
            }
            return sbOriginalViewModelTransformedToFileScopedNamespace.ToString();
        }
    }
}
