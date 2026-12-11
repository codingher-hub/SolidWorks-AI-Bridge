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
        public object NewAssembly()
        {
            var doc = CreateNewDocument("assembly", null, out _);
            return new Dictionary<string, object>
            {
                { "title", doc.GetTitle() },
                { "type", "assembly" }
            };
        }

        public object InsertComponent(InsertComponentRequest request)
        {
            ValidateInsertComponentRequest(request, out var path, out var isSubAssembly);
            var doc = RequireAssemblyDocument();
            var assemblyTitle = doc.GetTitle();
            LoadComponentDocument(path, isSubAssembly);
            var activeAssembly = ActivateAssembly(assemblyTitle);
            var component = AddComponent(activeAssembly, request, path);
            InvalidateAssemblyFaceCache();
            doc.ViewZoomtofit2();
            return new Dictionary<string, object>
            {
                { "component_name", component.Name2 },
                { "path", path },
                { "document_type", isSubAssembly ? "subassembly" : "part" },
                { "configuration", request.configuration ?? string.Empty },
                { "position_mm", new[] { request.x_mm, request.y_mm, request.z_mm } }
            };
        }

        private static void ValidateInsertComponentRequest(
            InsertComponentRequest request,
            out string path,
            out bool isSubAssembly)
        {
            path = (request.path ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path) || !File.Exists(path))
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "文件路径不存在，请提供已保存的 .sldprt 或 .sldasm 文件绝对路径。",
                    "path=" + request.path,
                    400);
            }

            var extension = Path.GetExtension(path);
            isSubAssembly = string.Equals(
                extension,
                ".sldasm",
                StringComparison.OrdinalIgnoreCase);
            if (!isSubAssembly &&
                !string.Equals(extension, ".sldprt", StringComparison.OrdinalIgnoreCase))
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "当前只支持插入 .sldprt 零件或 .sldasm 子装配。",
                    "extension=" + extension,
                    400);
            }

            ValidateFinite(request.x_mm, "x_mm");
            ValidateFinite(request.y_mm, "y_mm");
            ValidateFinite(request.z_mm, "z_mm");
        }

        private void LoadComponentDocument(string path, bool isSubAssembly)
        {
            var openErrors = 0;
            var openWarnings = 0;
            var componentDoc = _swApp.OpenDoc6(
                path,
                isSubAssembly
                    ? (int)swDocumentTypes_e.swDocASSEMBLY
                    : (int)swDocumentTypes_e.swDocPART,
                (int)swOpenDocOptions_e.swOpenDocOptions_Silent,
                string.Empty,
                ref openErrors,
                ref openWarnings);
            if (componentDoc == null)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "无法把文件加载到 SolidWorks 内存，请检查文件是否有效。",
                    "OpenDoc6 errors=" + openErrors + " warnings=" + openWarnings,
                    500);
            }
        }

        private IModelDoc2 ActivateAssembly(string assemblyTitle)
        {
            var activateErrors = 0;
            _swApp.ActivateDoc3(
                assemblyTitle,
                true,
                (int)swRebuildOnActivation_e.swDontRebuildActiveDoc,
                ref activateErrors);
            var activeAssembly = _swApp.ActiveDoc as IModelDoc2;
            if (activeAssembly == null ||
                activeAssembly.GetType() != (int)swDocumentTypes_e.swDocASSEMBLY)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "插入零件后无法切回装配体。",
                    "ActivateDoc3 errors=" + activateErrors,
                    500);
            }

            return activeAssembly;
        }

        private static IComponent2 AddComponent(
            IModelDoc2 activeAssembly,
            InsertComponentRequest request,
            string path)
        {
            var component = ((IAssemblyDoc)activeAssembly).AddComponent5(
                path,
                (int)swAddComponentConfigOptions_e.swAddComponentConfigOptions_CurrentSelectedConfig,
                string.Empty,
                false,
                request.configuration ?? string.Empty,
                request.x_mm * MmToM,
                request.y_mm * MmToM,
                request.z_mm * MmToM);
            if (component == null)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "插入零件失败，请检查文件是否有效。",
                    "AddComponent5 returned null.",
                    500);
            }

            return component;
        }

    }
}
