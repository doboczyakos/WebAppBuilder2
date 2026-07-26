using System.Xml;

namespace WebAppBuilder.Designer.Test
{
    internal static class SourceCodeHelpers
    {
        internal static string ReadViewModelFile(string fileName)
        {
            using (var sr = new StreamReader(Path.Combine(Path.Combine(Directory.GetCurrentDirectory(), "TestData"), fileName)))
            {
                return sr.ReadToEnd();
            }
        }

        internal static Dictionary<string, XmlDocument> GetResources()
        {
            return new string[] { Path.Combine(Directory.GetCurrentDirectory(), "TestData\\Resource.resx") }.ToDictionary(resourceFileName =>
            {
                var resourceFile = new FileInfo(resourceFileName);
                return resourceFile.Name.Replace(resourceFile.Extension, string.Empty);
            },
            resourceFileName =>
            {
                var resourceXmlDocument = new XmlDocument();
                resourceXmlDocument.Load(resourceFileName);
                return resourceXmlDocument;
            });
        }
    }
}
