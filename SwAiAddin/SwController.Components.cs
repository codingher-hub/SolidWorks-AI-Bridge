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
        private static List<string> ValidateComponentNames(
            List<string> componentNames,
            bool required = true)
        {
            if (componentNames == null || componentNames.Count == 0)
            {
                if (required)
                {
                    throw new ApiException(
                        ErrorCodes.InvalidArgument,
                        "component_names 不能为空。",
                        "component_names is empty.",
                        400);
                }

                return new List<string>();
            }

            if (componentNames.Count > 50)
            {
                throw new ApiException(
                    ErrorCodes.InvalidArgument,
                    "component_names 最多支持 50 个零部件。",
                    "count=" + componentNames.Count,
                    400);
            }

            return ValidateUniqueComponentNames(componentNames);
        }

        private static List<string> ValidateUniqueComponentNames(List<string> componentNames)
        {
            var result = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var name in componentNames)
            {
                var text = (name ?? string.Empty).Trim();
                if (string.IsNullOrWhiteSpace(text))
                {
                    throw new ApiException(
                        ErrorCodes.InvalidArgument,
                        "component_names 不能包含空名称。",
                        "component_names contains an empty value.",
                        400);
                }

                if (!seen.Add(text))
                {
                    throw new ApiException(
                        ErrorCodes.InvalidArgument,
                        "component_names 不能重复。",
                        "duplicate=" + text,
                        400);
                }

                result.Add(text);
            }

            return result;
        }

        private static List<IComponent2> FindComponents(
            IAssemblyDoc assembly,
            List<string> componentNames)
        {
            var result = new List<IComponent2>();
            var components = assembly.GetComponents(true) as object[];
            if (components == null)
            {
                return result;
            }

            var names = componentNames == null || componentNames.Count == 0
                ? null
                : new HashSet<string>(componentNames, StringComparer.OrdinalIgnoreCase);
            foreach (var componentObject in components)
            {
                var component = componentObject as IComponent2;
                if (component == null ||
                    component.GetSuppression2() ==
                        (int)swComponentSuppressionState_e.swComponentSuppressed)
                {
                    continue;
                }

                if (names == null || names.Contains(component.Name2))
                {
                    result.Add(component);
                }
            }

            return result;
        }

        private static List<string> GetComponentNames(List<IComponent2> components)
        {
            var result = new List<string>();
            foreach (var component in components)
            {
                result.Add(component.Name2);
            }

            return result;
        }

        private static void CollectComponentStatuses(
            IComponent2 component,
            string parentName,
            int depth,
            List<Dictionary<string, object>> statuses)
        {
            statuses.Add(new Dictionary<string, object>
            {
                { "component_name", component.Name2 },
                { "parent_component", parentName },
                { "depth", depth },
                { "suppression", component.GetSuppression2() },
                { "suppressed", component.GetSuppression2() ==
                    (int)swComponentSuppressionState_e.swComponentSuppressed },
                { "is_subassembly", string.Equals(
                    Path.GetExtension(component.GetPathName() ?? string.Empty),
                    ".sldasm",
                    StringComparison.OrdinalIgnoreCase) }
            });

            var children = component.GetChildren() as object[];
            if (children == null)
            {
                return;
            }

            foreach (var childObject in children)
            {
                var child = childObject as IComponent2;
                if (child != null)
                {
                    CollectComponentStatuses(child, component.Name2, depth + 1, statuses);
                }
            }
        }

        private static void CollectLeafComponents(
            IComponent2 component,
            List<IComponent2> leaves)
        {
            if (component == null ||
                component.GetSuppression2() ==
                    (int)swComponentSuppressionState_e.swComponentSuppressed)
            {
                return;
            }

            var path = component.GetPathName() ?? string.Empty;
            if (!string.Equals(
                Path.GetExtension(path),
                ".sldasm",
                StringComparison.OrdinalIgnoreCase))
            {
                leaves.Add(component);
                return;
            }

            var children = component.GetChildren() as object[];
            if (children == null)
            {
                return;
            }

            foreach (var childObject in children)
            {
                CollectLeafComponents(childObject as IComponent2, leaves);
            }
        }

        private static void SelectComponents(IModelDoc2 doc, List<IComponent2> components)
        {
            var selectionManager = doc.SelectionManager as ISelectionMgr;
            var selectData = selectionManager == null
                ? null
                : selectionManager.CreateSelectData();
            if (selectData == null)
            {
                throw new ApiException(
                    ErrorCodes.SelectionFailed,
                    "无法准备零部件选择数据。",
                    "CreateSelectData returned null.",
                    400);
            }

            doc.ClearSelection2(true);
            selectData.Mark = 1;
            foreach (var component in components)
            {
                if (!component.Select4(true, selectData, false))
                {
                    throw new ApiException(
                        ErrorCodes.SelectionFailed,
                        "选择零部件失败，请重新扫描装配体。",
                        "IComponent2.Select4 returned false for " + component.Name2,
                        400);
                }
            }
        }

    }
}
