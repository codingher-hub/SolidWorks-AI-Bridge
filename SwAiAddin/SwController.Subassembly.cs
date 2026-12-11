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
        public object CreateSubassembly(CreateSubassemblyRequest request)
        {
            var path = ValidateSubassemblyPath(request);
            var names = ValidateComponentNames(request.component_names);
            var doc = RequireAssemblyDocument();
            if (string.IsNullOrWhiteSpace(doc.GetPathName()))
            {
                throw new ApiException(
                    ErrorCodes.AssemblyNotSaved,
                    "请先保存父装配体，再生成子装配。",
                    "Parent assembly has no path.",
                    400);
            }

            var assembly = (IAssemblyDoc)doc;
            var components = FindComponents(assembly, names);
            if (components.Count != names.Count)
            {
                throw new ApiException(
                    ErrorCodes.FeatureNotFound,
                    "有零部件没有找到，请确认名称来自当前装配体。",
                    "requested=" + names.Count + " found=" + components.Count,
                    400);
            }

            SelectComponents(doc, components);
            var created = CreateAssemblyFromSelection(assembly, path);
            if (!created)
            {
                throw new ApiException(
                    ErrorCodes.FeatureCreateFailed,
                    "生成子装配失败，请确认父装配体已保存且零部件有效。",
                    "MakeAssemblyFromSelectedComponents returned false.",
                    500);
            }

            InvalidateAssemblyFaceCache();
            doc.ViewZoomtofit2();
            doc.ClearSelection2(true);
            var newComponent = FindComponents(assembly, null)
                .FirstOrDefault(component => string.Equals(
                    component.GetPathName(),
                    path,
                    StringComparison.OrdinalIgnoreCase));
            return BuildSubassemblyResult(path, created, names, newComponent);
        }

        private static string ValidateSubassemblyPath(CreateSubassemblyRequest request)
        {
            var path = (request.path ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(path) ||
                !Path.IsPathRooted(path) ||
                !string.Equals(Path.GetExtension(path), ".sldasm", StringComparison.OrdinalIgnoreCase))
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "path 必须是 .sldasm 子装配的绝对路径。",
                    "path=" + request.path,
                    400);
            }

            var directory = Path.GetDirectoryName(path);
            if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "子装配目标文件夹不存在。",
                    "directory=" + directory,
                    400);
            }

            if (File.Exists(path))
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "子装配目标文件已存在，请换一个文件名。",
                    "path=" + path,
                    400);
            }

            return path;
        }

        private bool CreateAssemblyFromSelection(IAssemblyDoc assembly, string path)
        {
            var preferenceIndex =
                (int)swUserPreferenceToggle_e.swSaveNewComponentsToExternalFile;
            var previous = _swApp.GetUserPreferenceToggle(preferenceIndex);
            try
            {
                _swApp.SetUserPreferenceToggle(preferenceIndex, true);
                return assembly.MakeAssemblyFromSelectedComponents(path);
            }
            finally
            {
                _swApp.SetUserPreferenceToggle(preferenceIndex, previous);
            }
        }

        private static Dictionary<string, object> BuildSubassemblyResult(
            string path,
            bool created,
            List<string> names,
            IComponent2 newComponent)
        {
            return new Dictionary<string, object>
            {
                { "path", path },
                { "created", created },
                { "file_exists", File.Exists(path) },
                { "component_names", names },
                { "subassembly_name", newComponent == null ? null : newComponent.Name2 }
            };
        }
    }
}
