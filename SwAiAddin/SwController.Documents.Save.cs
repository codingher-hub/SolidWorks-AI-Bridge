using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace SwAiAddin
{
    internal sealed partial class SwController
    {

        public object SaveDocument(SaveDocumentRequest request)
        {
            var path = ValidateSavePath(request.path);
            var doc = RequireActiveDocument();
            var errors = 0;
            var warnings = 0;
            var ok = doc.SaveAs4(
                path,
                0,
                (int)swSaveAsOptions_e.swSaveAsOptions_Silent,
                ref errors,
                ref warnings);
            if (!ok)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "保存文档失败，请检查路径和文件权限。",
                    "SaveAs4 errors=" + errors + " warnings=" + warnings,
                    500);
            }

            InvalidateFaceCache();
            InvalidateAssemblyFaceCache();
            return new Dictionary<string, object>
            {
                { "path", path },
                { "title", doc.GetTitle() },
                { "errors", errors },
                { "warnings", warnings }
            };
        }

        private static string ValidateSavePath(string requestedPath)
        {
            var path = (requestedPath ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path))
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "path 必须是非空的绝对路径。",
                    "path=" + requestedPath,
                    400);
            }

            var directory = Path.GetDirectoryName(path);
            if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "目标文件夹不存在。",
                    "directory=" + directory,
                    400);
            }

            return path;
        }

    }
}
