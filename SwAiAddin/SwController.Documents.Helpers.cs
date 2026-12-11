using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace SwAiAddin
{
    internal sealed partial class SwController
    {
        private IModelDoc2 CreateNewDocument(string type, string templatePath, out string template)
        {
            template = ResolveTemplate(type, templatePath);
            IModelDoc2 doc;
            try
            {
                doc = _swApp.NewDocument(template, 0, 0.0, 0.0) as IModelDoc2;
            }
            catch (COMException ex)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "新建文档失败，请检查 SolidWorks 模板是否可用。",
                    ex.ToString(),
                    500);
            }

            if (doc == null)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "新建文档失败，请检查默认模板。",
                    "NewDocument returned null.",
                    500);
            }

            InvalidateFaceCache();
            InvalidateAssemblyFaceCache();
            return doc;
        }

        private object ActivateAndDescribe(IModelDoc2 doc)
        {
            var errors = 0;
            var activated = _swApp.ActivateDoc3(
                doc.GetTitle(),
                false,
                (int)swRebuildOnActivation_e.swDontRebuildActiveDoc,
                ref errors) as IModelDoc2;
            if (activated == null)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "切换文档失败。",
                    "ActivateDoc3 errors=" + errors,
                    500);
            }

            return new Dictionary<string, object>
            {
                { "errors", errors },
                { "document", DescribeDocument(activated, activated) }
            };
        }

        private void SaveDocumentOrThrow(IModelDoc2 doc)
        {
            if (string.IsNullOrWhiteSpace(doc.GetPathName()))
            {
                throw new ApiException(
                    ErrorCodes.DocumentNotSaved,
                    "文档还没有保存路径，请先另存为。",
                    "Document has no path.",
                    400);
            }

            var errors = 0;
            var warnings = 0;
            var saved = doc.Save3(
                (int)swSaveAsOptions_e.swSaveAsOptions_Silent,
                ref errors,
                ref warnings);
            if (!saved)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "保存文档失败。",
                    "Save3 errors=" + errors + " warnings=" + warnings,
                    500);
            }
        }

        private IModelDoc2 FindDocument(string name, string path)
        {
            var wantedPath = (path ?? string.Empty).Trim();
            var wantedName = (name ?? string.Empty).Trim();
            var raw = _swApp.GetDocuments() as object[];
            if (raw == null)
            {
                return null;
            }

            foreach (var item in raw)
            {
                var doc = item as IModelDoc2;
                if (doc == null)
                {
                    continue;
                }

                if (wantedPath.Length > 0 &&
                    string.Equals(doc.GetPathName(), wantedPath, StringComparison.OrdinalIgnoreCase))
                {
                    return doc;
                }

                if (wantedName.Length > 0 &&
                    (string.Equals(doc.GetTitle(), wantedName, StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(Path.GetFileName(doc.GetPathName()), wantedName,
                         StringComparison.OrdinalIgnoreCase)))
                {
                    return doc;
                }
            }

            return null;
        }

        private Dictionary<string, object> DescribeDocument(IModelDoc2 doc, IModelDoc2 active)
        {
            var path = doc.GetPathName() ?? string.Empty;
            var activeKey = active == null ? null : DocumentKey(active);
            return new Dictionary<string, object>
            {
                { "title", doc.GetTitle() },
                { "path", path },
                { "document_type", DocumentTypeName(doc.GetType()) },
                { "active", activeKey != null &&
                    string.Equals(DocumentKey(doc), activeKey, StringComparison.Ordinal) },
                { "modified", doc.GetSaveFlag() }
            };
        }

        private static string RequireDocumentPath(string path)
        {
            var normalized = (path ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(normalized) ||
                !Path.IsPathRooted(normalized) ||
                !File.Exists(normalized))
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "文档路径不存在，请提供绝对路径。",
                    "path=" + path,
                    400);
            }

            if (DocumentTypeFromPath(normalized) == (int)swDocumentTypes_e.swDocNONE)
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "只支持 .sldprt、.sldasm、.slddrw 文档。",
                    "path=" + normalized,
                    400);
            }

            return normalized;
        }

        private static int DocumentTypeFromPath(string path)
        {
            switch (Path.GetExtension(path ?? string.Empty).ToLowerInvariant())
            {
                case ".sldprt":
                    return (int)swDocumentTypes_e.swDocPART;
                case ".sldasm":
                    return (int)swDocumentTypes_e.swDocASSEMBLY;
                case ".slddrw":
                    return (int)swDocumentTypes_e.swDocDRAWING;
                default:
                    return (int)swDocumentTypes_e.swDocNONE;
            }
        }

    }
}
