using System.IO;
using SolidWorks.Interop.swconst;

namespace SwAiAddin
{
    internal sealed partial class SwController
    {
        private string ResolveTemplate(string type, string templatePath)
        {
            if (!string.IsNullOrWhiteSpace(templatePath))
            {
                var explicitTemplate = templatePath.Trim();
                if (!File.Exists(explicitTemplate))
                {
                    throw new ApiException(
                        ErrorCodes.InvalidArgument,
                        "模板文件不存在。",
                        "template_path=" + explicitTemplate,
                        400);
                }

                return explicitTemplate;
            }

            var key = TemplatePreferenceKey(type);
            var template = _swApp.GetUserPreferenceStringValue(key);
            if (string.IsNullOrWhiteSpace(template))
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "没有找到默认模板，请先在 SolidWorks 中设置。",
                    "default template is empty for " + type,
                    500);
            }

            return template;
        }

        private static int TemplatePreferenceKey(string type)
        {
            if (type == "part")
            {
                return (int)swUserPreferenceStringValue_e.swDefaultTemplatePart;
            }

            if (type == "assembly")
            {
                return (int)swUserPreferenceStringValue_e.swDefaultTemplateAssembly;
            }

            if (type == "drawing")
            {
                return (int)swUserPreferenceStringValue_e.swDefaultTemplateDrawing;
            }

            throw new ApiException(
                ErrorCodes.InvalidArgument,
                "type 只支持 part、assembly、drawing。",
                "type=" + type,
                400);
        }

        private static int OpenOptions(OpenDocumentRequest request)
        {
            var options = request.silent
                ? (int)swOpenDocOptions_e.swOpenDocOptions_Silent
                : 0;
            if (request.read_only)
            {
                options |= (int)swOpenDocOptions_e.swOpenDocOptions_ReadOnly;
            }

            if (request.lightweight)
            {
                options |= (int)swOpenDocOptions_e.swOpenDocOptions_LoadLightweight;
            }

            return options;
        }
    }
}
