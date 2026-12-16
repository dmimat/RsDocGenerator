using System.IO;
using JetBrains.Application.DataContext;
using JetBrains.Application.UI.ActionsRevised.Menu;
using JetBrains.ReSharper.Feature.Services.Util;

namespace RsDocGenerator
{
    [Action("RsDocExportCodeAnnotations", "Export Code Annotations", Id = 8473438)]
    internal class RsDocExportCodeAnnotations : RsDocExportBase
    {
        public override string GenerateContent(IDataContext context, string outputFolder)
        {
            return StartContentGeneration(context, outputFolder);
        }

        public static string StartContentGeneration(IDataContext context, string outputFolder)
        {
            var documentation = CodeAnnotationsDocumentation.Read(ExternalAnnotationsImporter.GetAnnotationsSource());
            var topic = new HelpTopic("Reference__Code_Annotation_Attributes", "Code annotation attributes", outputFolder.AddGeneratedPath());
            new CodeAnnotationsTopic(documentation).AddTo(topic);
            Directory.CreateDirectory(outputFolder.AddGeneratedPath());
            topic.Save();
            return "Code annotations";
        }
    }
}
