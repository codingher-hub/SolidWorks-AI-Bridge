using System.Collections.Generic;
using SolidWorks.Interop.sldworks;

namespace SwAiAddin
{
    internal sealed partial class SwController
    {
        public object NewDocument(NewDocumentRequest request)
        {
            var type = (request.type ?? "part").Trim().ToLowerInvariant();
            var doc = CreateNewDocument(type, request.template_path, out _);
            return DescribeDocument(doc, doc);
        }

        public object OpenDocument(OpenDocumentRequest request)
        {
            var path = RequireDocumentPath(request.path);
            var existing = FindDocument(null, path);
            if (existing != null)
            {
                return request.activate
                    ? ActivateAndDescribe(existing)
                    : DescribeDocument(existing, _swApp.ActiveDoc as IModelDoc2);
            }

            var directory = System.IO.Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                _swApp.SetCurrentWorkingDirectory(directory);
            }

            var errors = 0;
            var warnings = 0;
            var doc = _swApp.OpenDoc6(
                path,
                DocumentTypeFromPath(path),
                OpenOptions(request),
                request.configuration ?? string.Empty,
                ref errors,
                ref warnings) as IModelDoc2;
            if (doc == null)
            {
                throw new ApiException(
                    ErrorCodes.DocumentNotFound,
                    "打开文档失败，请检查文件路径和格式。",
                    "OpenDoc6 errors=" + errors + " warnings=" + warnings,
                    400);
            }

            InvalidateFaceCache();
            InvalidateAssemblyFaceCache();
            if (request.activate)
            {
                return ActivateAndDescribe(doc);
            }

            return new Dictionary<string, object>
            {
                { "document", DescribeDocument(doc, _swApp.ActiveDoc as IModelDoc2) },
                { "errors", errors },
                { "warnings", warnings }
            };
        }

        public object ActivateDocument(ActivateDocumentRequest request)
        {
            var doc = FindDocument(request.name, request.path);
            if (doc == null)
            {
                throw new ApiException(
                    ErrorCodes.DocumentNotFound,
                    "没有找到要切换的文档，请先打开它。",
                    "name=" + request.name + " path=" + request.path,
                    400);
            }

            return ActivateAndDescribe(doc);
        }

        public object CloseDocument(CloseDocumentRequest request)
        {
            var doc = FindDocument(request.name, request.path);
            if (doc == null)
            {
                throw new ApiException(
                    ErrorCodes.DocumentNotFound,
                    "没有找到要关闭的文档。",
                    "name=" + request.name + " path=" + request.path,
                    400);
            }

            var title = doc.GetTitle();
            var path = doc.GetPathName();
            if (request.save)
            {
                SaveDocumentOrThrow(doc);
            }

            _swApp.CloseDoc(title);
            InvalidateFaceCache();
            InvalidateAssemblyFaceCache();
            return new Dictionary<string, object>
            {
                { "title", title },
                { "path", path },
                { "saved_before_close", request.save },
                { "closed", true }
            };
        }

        public object SaveActiveDocument()
        {
            var doc = RequireActiveDocument();
            SaveDocumentOrThrow(doc);
            InvalidateFaceCache();
            InvalidateAssemblyFaceCache();
            return DescribeDocument(doc, doc);
        }

        public object ListDocuments()
        {
            var active = _swApp.ActiveDoc as IModelDoc2;
            var documents = new List<Dictionary<string, object>>();
            var raw = _swApp.GetDocuments() as object[];
            if (raw != null)
            {
                foreach (var item in raw)
                {
                    var doc = item as IModelDoc2;
                    if (doc != null)
                    {
                        documents.Add(DescribeDocument(doc, active));
                    }
                }
            }

            return new Dictionary<string, object>
            {
                { "document_count", documents.Count },
                { "active_title", active == null ? null : active.GetTitle() },
                { "documents", documents }
            };
        }
    }
}
